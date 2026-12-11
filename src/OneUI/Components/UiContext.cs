using OneUI.HotReload;

namespace OneUI.Components;

/// <summary>
/// The producer side of the change-set protocol and the owner of a component tree: it allocates node ids, collects the mutations
/// that components make, hands them to an <see cref="IChangeSink"/> as one <see cref="ChangeSet"/> per batch, and routes DOM events
/// from the sink back to the handlers that markup or code registered.
/// </summary>
/// <remarks>
/// <para>
/// A state change outside a batch commits immediately; inside <see cref="Batch(Action)"/> (and while an event is dispatched) every
/// change is collected and committed once when the outermost batch ends. All members must be called on the thread that owns the
/// sink (the UI thread); the context does no locking.
/// </para>
/// <para>
/// The node methods (<see cref="CreateElement"/>, <see cref="Insert"/>, ...) are the public low-level API the markup compiler emits;
/// a component written by hand calls them too. They only record a change; ids are never reused.
/// </para>
/// </remarks>
public sealed partial class UiContext
{
    private readonly IChangeSink _sink;
    private readonly List<Change> _pending = [];
    private readonly Dictionary<(int Node, string Type), List<Action<DomEvent>>> _listeners = [];
    private readonly Dictionary<(int Node, string Type), List<Action<DomEvent>>> _removedListeners = [];
    private readonly HashSet<string> _sheets = [];
    private readonly List<Component> _dirty = [];
    private readonly List<Action> _afterCommit = [];
    private readonly List<Component> _roots = [];
    private int _nextId = ChangeSetProtocol.RootNode + 1;
    private int _depth;
    private bool _flushing;
    private bool _busy;
    private long _sequence;
    private readonly HotState? _hot = HotSwitch.IsEnabled ? new HotState() : null;

    /// <summary>Creates a context that commits to a sink.</summary>
    /// <param name="sink">The document that applies the commits.</param>
    public UiContext(IChangeSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        _sink = sink;
    }

    /// <summary>Called with a message when a backend sends an event the context cannot deliver (wrong payload class, no listener); the event is dropped. Null ignores them.</summary>
    public Action<string>? Diagnostics { get; set; }

    /// <summary>The components mounted at the top level, in mount order.</summary>
    public IReadOnlyList<Component> Roots => _roots;

    /// <summary>Whether a batch is open or a commit is being applied.</summary>
    public bool InBatch => _depth > 0 || _flushing;

    /// <summary>
    /// Mounts a component into the sink's root container (<see cref="ChangeSetProtocol.RootNode"/>) and commits the nodes it creates.
    /// Its <see cref="Component.OnMounted"/> runs after that commit.
    /// </summary>
    /// <typeparam name="T">The component type.</typeparam>
    /// <param name="component">A component that is not mounted anywhere.</param>
    /// <returns>The same component.</returns>
    /// <exception cref="InvalidOperationException">The component is already mounted.</exception>
    public T Mount<T>(T component)
        where T : Component
    {
        ArgumentNullException.ThrowIfNull(component);
        Batch(() =>
        {
            component.MountInto(this, null, ChangeSetProtocol.RootNode, 0);
            _roots.Add(component);
        });
        return component;
    }

    /// <summary>Unmounts a top-level component: <see cref="Component.OnDisposed"/> runs, its listeners go, its nodes are removed and the change is committed.</summary>
    /// <param name="component">A component returned by <see cref="Mount{T}(T)"/>.</param>
    public void Unmount(Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        Batch(() =>
        {
            if (_roots.Remove(component))
            {
                component.DisposeMounted(true);
            }
        });
    }

    /// <summary>Runs an action as one batch: every state change inside it is committed together when the outermost batch ends.</summary>
    /// <param name="action">The work.</param>
    public void Batch(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        BeginBatch();
        try
        {
            action();
        }
        finally
        {
            EndBatch();
        }
    }

    /// <summary>Opens a batch. Every call must be paired with <see cref="EndBatch"/>; prefer <see cref="Batch(Action)"/>.</summary>
    public void BeginBatch() => _depth++;

    /// <summary>Closes a batch; when it was the outermost, recomputes dirty bindings and commits.</summary>
    /// <exception cref="InvalidOperationException">No batch is open.</exception>
    public void EndBatch()
    {
        if (_depth == 0)
        {
            throw new InvalidOperationException("EndBatch without BeginBatch.");
        }

        _depth--;
        if (_depth == 0)
        {
            Flush();
        }
    }

    /// <summary>
    /// Delivers a DOM event to the handlers registered on one node for the event's type, as one batch. A backend whose document
    /// bubbles events itself calls this for each node on the path that has a listener (reported through the sink as
    /// <see cref="ChangeKind.AddListener"/>).
    /// </summary>
    /// <param name="node">The node whose listeners run.</param>
    /// <param name="e">The event; its payload class must match <see cref="DomEvents.PayloadOf"/> for its type.</param>
    /// <returns>Whether any handler ran.</returns>
    public bool Dispatch(int node, DomEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        e = DomEvents.Upgrade(e);
        if ((!_listeners.TryGetValue((node, e.Type), out List<Action<DomEvent>>? list) || list.Count == 0)
            && (!_removedListeners.TryGetValue((node, e.Type), out list) || list.Count == 0))
        {
            Diagnostics?.Invoke($"No listener for '{e.Type}' on node {node}; event dropped.");
            return false;
        }

        e.CurrentTarget = node;
        if (e.Source is { } original)
        {
            original.CurrentTarget = node;
        }

        if (e is InputEvent typed)
        {
            _hot?.NoteInput(node, typed);
        }

        Action<DomEvent>[] handlers = [.. list];
        Batch(() =>
        {
            foreach (Action<DomEvent> h in handlers)
            {
                h(e);
            }
        });
        return true;
    }

    /// <summary>Allocates a node id, records <see cref="ChangeKind.CreateElement"/> and returns the id.</summary>
    /// <param name="tag">The lower-case tag name.</param>
    /// <returns>The new, detached element's id.</returns>
    public int CreateElement(string tag)
    {
        if (_hot?.Session is { } reuse && reuse.TryAdopt(false, tag, null, "") is var taken and not 0)
        {
            return taken;
        }

        int id = _nextId++;
        Record(new Change(ChangeKind.CreateElement, id, Name: tag));
        _hot?.Session?.Opened(id);
        return id;
    }

    /// <summary>Allocates a node id, records <see cref="ChangeKind.CreateElementNS"/> and returns the id.</summary>
    /// <param name="ns">The namespace URI, for example <see cref="ChangeSetProtocol.SvgNamespace"/>.</param>
    /// <param name="localName">The element's local name, case kept.</param>
    /// <returns>The new, detached element's id.</returns>
    public int CreateElementNS(string ns, string localName)
    {
        if (_hot?.Session is { } reuse && reuse.TryAdopt(false, localName, ns, "") is var taken and not 0)
        {
            return taken;
        }

        int id = _nextId++;
        Record(new Change(ChangeKind.CreateElementNS, id, Name: localName, Value: ns));
        _hot?.Session?.Opened(id);
        return id;
    }

    /// <summary>Records <see cref="ChangeKind.Focus"/>: asks the document to move keyboard focus to an element, as the DOM's <c>focus()</c> does. Does nothing when the element is not focusable.</summary>
    /// <param name="node">The element id. Call on the UI thread.</param>
    public void Focus(int node) => Record(new Change(ChangeKind.Focus, node));

    /// <summary>Records <see cref="ChangeKind.ScrollIntoView"/>: scrolls the containers above an element until it is in view, as the DOM's <c>scrollIntoView()</c> does.</summary>
    /// <param name="node">The element id. Call on the UI thread.</param>
    /// <param name="block">Where the element ends up on the vertical axis (the DOM's default is <see cref="ScrollAlignment.Start"/>).</param>
    /// <param name="inline">Where the element ends up on the horizontal axis (the DOM's default is <see cref="ScrollAlignment.Nearest"/>).</param>
    /// <param name="behavior">How the scroll is animated; <see cref="ScrollBehavior.Smooth"/> may be applied instantly by a backend that does not animate.</param>
    public void ScrollIntoView(int node, ScrollAlignment block = ScrollAlignment.Start, ScrollAlignment inline = ScrollAlignment.Nearest, ScrollBehavior behavior = ScrollBehavior.Auto) =>
        Record(new Change(ChangeKind.ScrollIntoView, node, Other: (int)behavior, Name: ScrollText.Alignment(block), Value: ScrollText.Alignment(inline)));

    /// <summary>Records <see cref="ChangeKind.ScrollTo"/>: scrolls a container to a position, as the DOM's <c>scrollTo()</c> or assigning <c>scrollLeft</c>/<c>scrollTop</c> does.</summary>
    /// <param name="node">The scroll container's id. Call on the UI thread.</param>
    /// <param name="left">The horizontal position in CSS pixels, or <see langword="null"/> to leave it.</param>
    /// <param name="top">The vertical position in CSS pixels, or <see langword="null"/> to leave it.</param>
    /// <param name="behavior">How the scroll is animated.</param>
    public void ScrollTo(int node, double? left, double? top, ScrollBehavior behavior = ScrollBehavior.Auto) =>
        Record(new Change(ChangeKind.ScrollTo, node, Other: (int)behavior, Name: ScrollText.Number(left), Value: ScrollText.Number(top)));

    /// <summary>Records <see cref="ChangeKind.ScrollBy"/>: scrolls a container by an offset, as the DOM's <c>scrollBy()</c> does.</summary>
    /// <param name="node">The scroll container's id. Call on the UI thread.</param>
    /// <param name="dx">The horizontal offset in CSS pixels.</param>
    /// <param name="dy">The vertical offset in CSS pixels.</param>
    /// <param name="behavior">How the scroll is animated.</param>
    public void ScrollBy(int node, double dx, double dy, ScrollBehavior behavior = ScrollBehavior.Auto) =>
        Record(new Change(ChangeKind.ScrollBy, node, Other: (int)behavior, Name: ScrollText.Number(dx), Value: ScrollText.Number(dy)));

    /// <summary>Allocates a node id, records <see cref="ChangeKind.CreateText"/> and returns the id.</summary>
    /// <param name="text">The text data.</param>
    /// <returns>The new, detached text node's id.</returns>
    public int CreateText(string text)
    {
        if (_hot?.Session is { } reuse && reuse.TryAdopt(true, "", null, text) is var taken and not 0)
        {
            return taken;
        }

        int id = _nextId++;
        Record(new Change(ChangeKind.CreateText, id, Value: text));
        _hot?.Session?.Opened(id);
        return id;
    }

    /// <summary>Records an insert of a detached node.</summary>
    /// <param name="parent">The parent id.</param>
    /// <param name="child">The detached child id.</param>
    /// <param name="before">The sibling to insert before, or 0 to append.</param>
    public void Insert(int parent, int child, int before = 0) => Record(new Change(ChangeKind.Insert, parent, child, before));

    /// <summary>Records a move of a node that is in the tree.</summary>
    /// <param name="parent">The new parent id.</param>
    /// <param name="child">The node to move.</param>
    /// <param name="before">The sibling to place it before, or 0 to append.</param>
    public void Move(int parent, int child, int before = 0) => Record(new Change(ChangeKind.Move, parent, child, before));

    /// <summary>Records the removal of a node and its subtree.</summary>
    /// <param name="node">The subtree root.</param>
    public void Remove(int node) => Record(new Change(ChangeKind.Remove, node));

    /// <summary>Records an attribute change.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The value.</param>
    public void SetAttribute(int node, string name, string value) => Record(new Change(ChangeKind.SetAttribute, node, Name: name, Value: value));

    /// <summary>Records an attribute removal.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="name">The attribute name.</param>
    public void RemoveAttribute(int node, string name) => Record(new Change(ChangeKind.RemoveAttribute, node, Name: name));

    /// <summary>Records a text change.</summary>
    /// <param name="node">The text node id.</param>
    /// <param name="text">The new data.</param>
    public void SetText(int node, string text) => Record(new Change(ChangeKind.SetText, node, Value: text));

    /// <summary>Records adding or removing one class.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="cls">The class name.</param>
    /// <param name="on">Whether the element has the class afterwards.</param>
    public void SetClass(int node, string cls, bool on) => Record(new Change(on ? ChangeKind.AddClass : ChangeKind.RemoveClass, node, Name: cls));

    /// <summary>Records an inline style declaration change.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="property">The CSS property name.</param>
    /// <param name="value">The value, or <see langword="null"/> to remove the declaration.</param>
    public void SetStyle(int node, string property, string? value) =>
        Record(value is null ? new Change(ChangeKind.RemoveStyle, node, Name: property) : new Change(ChangeKind.SetStyle, node, Name: property, Value: value));

    /// <summary>Records a DOM property change (<c>value</c>, <c>checked</c> of form controls, and the properties of a custom element).</summary>
    /// <param name="node">The element id.</param>
    /// <param name="name">The property name.</param>
    /// <param name="value">The value as text (numbers in invariant culture, booleans as <c>"true"</c> or <c>"false"</c>), or <see langword="null"/> to set the property to <c>null</c>.</param>
    public void SetProperty(int node, string name, string? value) => Record(new Change(ChangeKind.SetProperty, node, Name: name, Value: value));

    /// <summary>Records a DOM property change that carries the value's type (protocol version 4).</summary>
    /// <param name="node">The element id.</param>
    /// <param name="name">The property name.</param>
    /// <param name="value">The value as text (numbers in invariant culture, booleans as <c>"true"</c> or <c>"false"</c>), or <see langword="null"/> for null.</param>
    /// <param name="kind">The type of the value. <see cref="PropertyKind.Number"/> parses <paramref name="value"/> as an invariant-culture double (an unparsable text is sent as 0); <see cref="PropertyKind.Boolean"/> is true only for <c>"true"</c>; a <see langword="null"/> value is always sent as <see cref="PropertyKind.Null"/>.</param>
    public void SetProperty(int node, string name, string? value, PropertyKind kind)
    {
        double number = 0;
        if (value is null)
        {
            kind = PropertyKind.Null;
        }
        else if (kind == PropertyKind.Boolean)
        {
            number = value == "true" ? 1 : 0;
            value = number == 1 ? "true" : "false";
        }
        else if (kind == PropertyKind.Number && !double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out number))
        {
            number = 0;
        }
        else if (kind is PropertyKind.None or PropertyKind.Null)
        {
            kind = PropertyKind.Text;
        }

        Record(new Change(ChangeKind.SetProperty, node, Name: name, Value: value) { ValueKind = kind, Number = number });
    }

    /// <summary>Adds a style sheet once per key; later calls with the same key do nothing.</summary>
    /// <param name="key">An identity for the sheet, such as a component's scope id.</param>
    /// <param name="css">The CSS text.</param>
    public void AddStyleSheet(string key, string css)
    {
        if (_sheets.Add(key))
        {
            Record(new Change(ChangeKind.AddStyleSheet, 0, Name: key, Value: css));
        }
    }

    /// <summary>
    /// Registers a handler for an event type on a node. The first handler for a node and type records
    /// <see cref="ChangeKind.AddListener"/>; handlers run in registration order.
    /// </summary>
    /// <param name="node">The node id.</param>
    /// <param name="type">The DOM event type.</param>
    /// <param name="handler">The handler; it runs inside a batch.</param>
    public void AddListener(int node, string type, Action<DomEvent> handler)
    {
        if (!_listeners.TryGetValue((node, type), out List<Action<DomEvent>>? list))
        {
            _listeners[(node, type)] = list = [];
            Record(new Change(ChangeKind.AddListener, node, Name: type));
        }

        list.Add(handler);
    }

    /// <summary>
    /// Drops the <c>blur</c> and <c>focusout</c> handlers kept for nodes removed since the last call. Removing the focused element makes the
    /// document fire those two events at it once the removal is applied, so a backend calls this after it has delivered them, and before
    /// the next commit is applied. Call on the UI thread.
    /// </summary>
    public void ReleaseRemovedListeners() => _removedListeners.Clear();

    /// <summary>Unregisters a handler added with <see cref="AddListener"/>; the last one for a node and type records <see cref="ChangeKind.RemoveListener"/>.</summary>
    /// <param name="node">The node id.</param>
    /// <param name="type">The DOM event type.</param>
    /// <param name="handler">The same delegate instance that was added.</param>
    /// <param name="nodeRemoved">True when the node is being removed in the same commit, so no change is recorded.</param>
    public void RemoveListener(int node, string type, Action<DomEvent> handler, bool nodeRemoved = false)
    {
        if (nodeRemoved && type is "blur" or "focusout" && _listeners.TryGetValue((node, type), out List<Action<DomEvent>>? held) && held.Contains(handler))
        {
            // Taking the focused element out of the document fires blur and focusout at it (UI Events), after this commit is applied.
            // Its handlers stay reachable until the host says that is done.
            if (!_removedListeners.TryGetValue((node, type), out List<Action<DomEvent>>? kept))
            {
                _removedListeners[(node, type)] = kept = [];
            }

            kept.Add(handler);
        }

        if (_listeners.TryGetValue((node, type), out List<Action<DomEvent>>? list) && list.Remove(handler) && list.Count == 0)
        {
            _listeners.Remove((node, type));
            if (!nodeRemoved)
            {
                Record(new Change(ChangeKind.RemoveListener, node, Name: type));
            }
        }
    }

    /// <summary>Runs an action after the commit that is in progress or next, outside of any batch work; used for lifecycle callbacks.</summary>
    /// <param name="action">The callback.</param>
    public void AfterCommit(Action action)
    {
        _afterCommit.Add(action);
        if (!InBatch)
        {
            Flush();
        }
    }

    /// <summary>Reads a component's state by path: component type names separated by <c>/</c> (an index in brackets picks among same-named siblings), then the state name, e.g. <c>App/TodoItem[1]/Title</c>.</summary>
    /// <param name="path">The path; the first segment names a top-level component.</param>
    /// <param name="value">The state value, boxed.</param>
    /// <returns>Whether the path resolved.</returns>
    public bool TryGetState(string path, out object? value)
    {
        value = null;
        string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            return false;
        }

        IReadOnlyList<Component> level = _roots;
        Component? current = null;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            string seg = parts[i];
            int index = 0;
            int br = seg.IndexOf('[', StringComparison.Ordinal);
            if (br >= 0)
            {
                if (!seg.EndsWith(']') || !int.TryParse(seg.AsSpan(br + 1, seg.Length - br - 2), out index) || index < 0)
                {
                    return false;
                }

                seg = seg[..br];
            }

            current = null;
            foreach (Component c in level)
            {
                if (c.ComponentName == seg && index-- == 0)
                {
                    current = c;
                    break;
                }
            }

            if (current is null)
            {
                return false;
            }

            level = current.Children;
        }

        return current!.TryGetState(parts[^1], out value);
    }

    internal void MarkDirty(Component c)
    {
        if (!_dirty.Contains(c))
        {
            _dirty.Add(c);
        }

        if (!InBatch)
        {
            Flush();
        }
    }

    /// <summary>
    /// The host's source of script-element proxies (see <see cref="IElementProxyHost"/>), or <see langword="null"/> when it has none.
    /// Set it before the first component is mounted; a template that reads a proxy (an <c>on:</c> event of a custom element with a typed proxy,
    /// or <c>ref</c> to one) throws <see cref="InvalidOperationException"/> at mount time without it. Set and read on the UI thread.
    /// </summary>
    public IElementProxyHost? ElementProxies { get; set; }

    internal object GetProxy(int node, string tag) =>
        (ElementProxies ?? throw new InvalidOperationException("The template uses a typed script element ('<" + tag + ">') but the host provides no element proxies; set UiContext.ElementProxies before mounting."))
            .GetProxy(node, tag) ?? throw new InvalidOperationException("The host returned no proxy for '<" + tag + ">'.");

    private void Record(Change c)
    {
        if (_hot is { } hot)
        {
            if (hot.Session is { } reuse && ((c.Kind == ChangeKind.Insert && reuse.TryDefer(c.Node, c.Other, c.Before)) || hot.IsRedundant(c)))
            {
                return;
            }

            if (c.Kind is ChangeKind.CreateElement or ChangeKind.CreateElementNS or ChangeKind.CreateText)
            {
                hot.Create(c.Node, c.Name ?? "", c.Kind == ChangeKind.CreateElementNS ? c.Value : null, c.Kind == ChangeKind.CreateText, c.Kind == ChangeKind.CreateText ? c.Value ?? "" : "");
            }
            else
            {
                hot.Observe(c);
            }
        }

        if (c.Kind is ChangeKind.CreateElement or ChangeKind.SetAttribute or ChangeKind.RemoveAttribute or ChangeKind.Remove)
        {
            ObserveCanvas(c);
        }

        _pending.Add(c);
        if (!InBatch)
        {
            Flush();
        }
    }

    private void Flush()
    {
        if (_flushing)
        {
            return;
        }

        _flushing = true;
        try
        {
            for (int round = 0; ; round++)
            {
                if (round > 1000)
                {
                    throw new InvalidOperationException("State keeps changing during updates (more than 1000 rounds); a binding or handler sets state that re-triggers itself.");
                }

                bool any = RunDirtyAll();
                any |= ApplyPending();
                any |= SubmitCanvases();

                if (_afterCommit.Count > 0)
                {
                    Action[] callbacks = [.. _afterCommit];
                    _afterCommit.Clear();
                    foreach (Action a in callbacks)
                    {
                        a();
                    }

                    any = true;
                }

                if (!any)
                {
                    break;
                }
            }
        }
        finally
        {
            _flushing = false;
        }
    }
}
