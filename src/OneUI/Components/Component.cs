namespace OneUI.Components;

/// <summary>Marks a partial property of a component as state: the markup compiler implements it so that setting a different value updates exactly the nodes that read it.</summary>
/// <remarks>Declare it as <c>[State] public partial int Count { get; set; }</c> in a <c>partial class</c> that has a template. A component can have at most 63 state and parameter properties.</remarks>
[AttributeUsage(AttributeTargets.Property)]
public sealed class StateAttribute : Attribute
{
}

/// <summary>
/// Written by the markup compiler into an assembly that declares markup components: the slot names of one component's template, so a
/// project that references the assembly can check <c>&lt;template slot="..."&gt;</c> against them at build time. Not for hand-written use.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class ComponentSlotsAttribute : Attribute
{
    /// <summary>Creates the attribute.</summary>
    /// <param name="componentType">The component's full type name, such as <c>Kit.Button</c>.</param>
    /// <param name="slots">The slot names its template declares (<c>"default"</c> for the unnamed one).</param>
    public ComponentSlotsAttribute(string componentType, params string[] slots)
    {
        ComponentType = componentType;
        Slots = slots;
    }

    /// <summary>The component's full type name.</summary>
    public string ComponentType { get; }

    /// <summary>The slot names its template declares.</summary>
    public string[] Slots { get; }
}

/// <summary>Marks a partial property of a component as a parameter a parent sets from its template (<c>&lt;Child Title="{x}"&gt;</c>). It is state like <see cref="StateAttribute"/>.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ParamAttribute : Attribute
{
    /// <summary>When true, a parent that does not set the parameter is a build error.</summary>
    public bool Required { get; set; }
}

/// <summary>
/// A unit of UI with its own state. The markup compiler derives this for every class that has a template; a component written by
/// hand derives from it and overrides <see cref="Build"/>.
/// </summary>
/// <remarks>
/// Lifecycle: <see cref="Build"/> creates the nodes; after the commit that contains them, <see cref="OnMounted"/> runs, children
/// before their parent. <see cref="OnDisposed"/> runs when the component is removed (a conditional turned off, a row removed, the
/// context unmounted it), parent before children, before its nodes are removed. All members must be called on the UI thread.
/// </remarks>
public abstract class Component
{
    private readonly List<Component> _children = [];
    private UiContext? _context;
    private Scope? _scope;
    private Component? _parent;
    private Dictionary<string, SlotContent>? _slots;
    private ulong _dirty;
    private bool _mounted;
    private List<UiTimer>? _timers;

    /// <summary>The name used in state paths and diagnostics; the class name unless a generated override says otherwise.</summary>
    public virtual string ComponentName => GetType().Name;

    /// <summary>Whether the component is mounted.</summary>
    public bool IsMounted => _mounted;

    /// <summary>The context the component is mounted in.</summary>
    /// <exception cref="InvalidOperationException">The component is not mounted.</exception>
    public UiContext Context => _context ?? throw new InvalidOperationException("The component is not mounted.");

    /// <summary>The components this component's template declared, in order.</summary>
    public IReadOnlyList<Component> Children => _children;

    /// <summary>Creates this component's nodes into <paramref name="parent"/>. Generated for markup components.</summary>
    /// <param name="scope">The component's scope.</param>
    /// <param name="parent">The node id to insert into.</param>
    /// <param name="before">The sibling to insert before, or 0.</param>
    protected abstract void Build(Scope scope, int parent, int before);

    /// <summary>Runs after the commit that created the component's nodes. Children run before their parent.</summary>
    protected virtual void OnMounted()
    {
    }

    /// <summary>Runs when the component is being removed, before its nodes go. Parents run before their children.</summary>
    protected virtual void OnDisposed()
    {
    }

    /// <summary>
    /// Runs a callback once after a delay, on the UI thread, as one batch, and cancels it when the component is removed. Call it while
    /// the component is mounted (from <see cref="OnMounted"/>, an event handler or another timer).
    /// </summary>
    /// <param name="delay">The delay; zero or more.</param>
    /// <param name="callback">The work.</param>
    /// <returns>A handle; disposing it cancels the timer early.</returns>
    /// <exception cref="InvalidOperationException">The component is not mounted, or the host set no <see cref="UiContext.Scheduler"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="delay"/> is negative or infinite.</exception>
    protected IDisposable SetTimeout(TimeSpan delay, Action callback) => Track(Context.CreateTimer(delay, callback, repeat: false));

    /// <summary>
    /// Runs a callback every <paramref name="interval"/>, on the UI thread, as one batch each time, until the component is removed or the
    /// handle is disposed.
    /// </summary>
    /// <param name="interval">The period; greater than zero.</param>
    /// <param name="callback">The work.</param>
    /// <returns>A handle; disposing it stops the timer.</returns>
    /// <exception cref="InvalidOperationException">The component is not mounted, or the host set no <see cref="UiContext.Scheduler"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not greater than zero.</exception>
    protected IDisposable SetInterval(TimeSpan interval, Action callback)
    {
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(interval), "An interval must be greater than zero.");
        }

        return Track(Context.CreateTimer(interval, callback, repeat: true));
    }

    private UiTimer Track(UiTimer timer)
    {
        _timers ??= [];
        _timers.RemoveAll(t => !t.IsActive);
        _timers.Add(timer);
        return timer;
    }

    /// <summary>Sets a state field and, if the value changed, marks the state index dirty so the bindings that read it run before the next commit.</summary>
    /// <typeparam name="T">The field type.</typeparam>
    /// <param name="field">The backing field.</param>
    /// <param name="value">The new value.</param>
    /// <param name="index">The state index, 0 to 62.</param>
    protected void SetState<T>(ref T field, T value, int index)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        NotifyChanged(index);
    }

    /// <summary>Marks a state index dirty without assigning it, for state that is mutated in place (a list that was added to).</summary>
    /// <param name="index">The state index, 0 to 62.</param>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside 0 to 62.</exception>
    protected void NotifyChanged(int index)
    {
        if ((uint)index > 62)
        {
            throw new ArgumentOutOfRangeException(nameof(index), "State indices are 0 to 62.");
        }

        _dirty |= 1UL << index;
        if (_mounted)
        {
            _context!.MarkDirty(this);
        }
    }

    /// <summary>Reads a state property by name, for the harness. Generated for markup components.</summary>
    /// <param name="name">The property name.</param>
    /// <param name="value">The value, boxed.</param>
    /// <returns>Whether the component has that state.</returns>
    public virtual bool TryGetState(string name, out object? value)
    {
        value = null;
        return false;
    }

    /// <summary>The names of the component's state properties. Generated for markup components.</summary>
    public virtual IReadOnlyList<string> StateNames => [];

    /// <summary>Sets the content a parent passes for a slot, before the component is mounted. Generated parents call this.</summary>
    /// <param name="name">The slot name; <c>"default"</c> for the unnamed one.</param>
    /// <param name="content">The content.</param>
    public void SetSlot(string name, SlotContent content)
    {
        _slots ??= [];
        _slots[name] = content;
    }

    internal SlotContent? GetSlot(string name) => _slots is not null && _slots.TryGetValue(name, out SlotContent? c) ? c : null;

    internal void AddChild(Component child) => _children.Add(child);

    internal void MountInto(UiContext ctx, Scope? parentScope, int parent, int before)
    {
        if (_mounted)
        {
            throw new InvalidOperationException("The component is already mounted.");
        }

        _context = ctx;
        _mounted = true;
        _dirty = 0;
        if (parentScope is null)
        {
            _scope = new Scope(ctx, this, null, parent);
        }
        else
        {
            _scope = parentScope.AddChild(parent, before, this);
            _parent = parentScope.Owner;
        }

        _scope.Mounted = this;
        Build(_scope, parent, before);
        ctx.AfterCommit(() =>
        {
            if (_mounted)
            {
                OnMounted();
            }
        });
    }

    internal void DisposeMounted(bool remove) => _scope?.Dispose(remove);

    internal void BeginDispose()
    {
        if (!_mounted)
        {
            return;
        }

        _mounted = false;
        OnDisposed();
        if (_timers is not null)
        {
            foreach (UiTimer t in _timers)
            {
                t.Dispose();
            }

            _timers = null;
        }

        _parent?._children.Remove(this);
    }

    internal void RunDirty()
    {
        ulong mask = _dirty;
        _dirty = 0;
        if (mask != 0 && _mounted)
        {
            _scope!.Run(this, mask);
        }
    }
}
