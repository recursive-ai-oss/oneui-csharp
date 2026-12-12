using System.ComponentModel;
using OneUI.GeneratorSupport;

namespace OneUI.Components;

/// <summary>Builds the nodes of one block (a component's template, a conditional branch, a list row or slot content) into <paramref name="parent"/>, before the sibling <paramref name="before"/> (0 appends).</summary>
/// <param name="scope">The block's scope; create nodes through it so they are removed and unsubscribed with the block.</param>
/// <param name="parent">The node id to insert the block's top-level nodes into.</param>
/// <param name="before">The sibling to insert before, or 0.</param>
public delegate void BlockBuilder(Scope scope, int parent, int before);

/// <summary>Builds one row of a keyed list.</summary>
/// <typeparam name="T">The item type.</typeparam>
/// <param name="row">The row; read <see cref="Row{T}.Item"/> and <see cref="Row{T}.Index"/> inside bindings, never copy them.</param>
/// <param name="parent">The node id to insert the row's top-level nodes into.</param>
/// <param name="before">The sibling to insert before, or 0.</param>
public delegate void RowBuilder<T>(Row<T> row, int parent, int before);

/// <summary>One row of a keyed list: the current item and index, and the scope that owns the row's nodes.</summary>
/// <typeparam name="T">The item type.</typeparam>
public sealed class Row<T> : IRowIndex
{
    internal Row(Scope scope, T item, int index)
    {
        Scope = scope;
        Item = item;
        Pos = index;
    }

    internal int Pos;
    internal bool UsesIndex;
    internal bool Queued;

    /// <summary>The scope that owns the row's nodes and bindings.</summary>
    public Scope Scope { get; }

    /// <summary>The row's current item. When a list update brings a different item with the same key, the row keeps its nodes and the bindings that read this are re-evaluated.</summary>
    public T Item { get; internal set; }

    /// <summary>The row's current position in the list.</summary>
    public int Index
    {
        get
        {
            // A list update re-runs a row's bindings for a shifted position only when something has read it.
            UsesIndex = true;
            return Pos;
        }

        internal set => Pos = value;
    }
}

/// <summary>
/// The lifetime of a block of nodes: it creates nodes, attaches the bindings and listeners that belong to them, and on disposal
/// removes the nodes and everything it registered. The markup compiler emits calls on this type; a component written by hand uses
/// the same calls from <see cref="Component.Build"/>.
/// </summary>
/// <remarks>
/// A <em>binding</em> is a function that reads state and writes one mutation. It carries a <c>deps</c> mask: bit <c>i</c> is state
/// index <c>i</c> of the owning component, and <see cref="ItemDeps"/> marks reads of a list row's item or index. When state changes,
/// only bindings whose mask intersects the change run, and each writes a mutation only if its value differs from the last one it wrote.
/// All members must be called on the UI thread.
/// </remarks>
public sealed partial class Scope
{
    /// <summary>Dependency bit for values that come from a list row (its item or index). Component state indices are 0 to 62.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public const ulong ItemDeps = 1UL << 63;

    /// <summary>Dependency mask that matches every change; for bindings that call methods whose inputs are unknown.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public const ulong AllDeps = ulong.MaxValue;

    private readonly List<Subscription> _subs = [];
    private readonly List<Scope> _children = [];
    private readonly List<Entry> _entries = [];
    private readonly List<(int Node, string Type, Action<DomEvent> Handler)> _listeners = [];
    private readonly Scope? _parent;
    private ulong _subDeps;
    private ulong _belowDeps;
    private bool _disposed;
    private bool _top;

    internal Scope(UiContext ctx, Component owner, Scope? parent, int parentNode)
    {
        Context = ctx;
        Owner = owner;
        _parent = parent;
        ParentNode = parentNode;
    }

    /// <summary>The context that records this scope's changes.</summary>
    public UiContext Context { get; }

    /// <summary>The component whose state this scope's bindings read.</summary>
    public Component Owner { get; }

    /// <summary>The node id this scope's top-level nodes are inserted into.</summary>
    public int ParentNode { get; }

    /// <summary>Whether the scope was disposed.</summary>
    public bool IsDisposed => _disposed;

    internal Component? Mounted { get; set; }

    /// <summary>Creates a detached element.</summary>
    /// <param name="tag">The tag name.</param>
    /// <param name="scopeAttribute">The scoped-style attribute name to set on the element, or <see langword="null"/>.</param>
    /// <returns>The node id.</returns>
    public int Element(string tag, string? scopeAttribute = null)
    {
        int id = Context.CreateElement(tag);
        if (tag == "canvas")
        {
            // The canvas's drawing state lives as long as the scope that created the element, not only until a Remove names it.
            OnDispose(() => Context.ForgetCanvas(id));
        }

        if (scopeAttribute is not null)
        {
            Context.SetAttribute(id, scopeAttribute, "");
        }

        return id;
    }

    /// <summary>Creates a detached element in the SVG namespace.</summary>
    /// <param name="tag">The local name, case kept (<c>path</c>, <c>linearGradient</c>).</param>
    /// <param name="scopeAttribute">The scoped-style attribute name to set on the element, or <see langword="null"/>.</param>
    /// <returns>The node id.</returns>
    public int SvgElement(string tag, string? scopeAttribute = null)
    {
        int id = Context.CreateElementNS(ChangeSetProtocol.SvgNamespace, tag);
        if (scopeAttribute is not null)
        {
            Context.SetAttribute(id, scopeAttribute, "");
        }

        return id;
    }

    /// <summary>Binds an <see cref="ElementRef"/> to an element this scope created; the binding ends when the scope is disposed.</summary>
    /// <param name="reference">The reference; the last element bound wins when a list row binds it again.</param>
    /// <param name="node">The element id.</param>
    public void Ref(ElementRef reference, int node)
    {
        if (reference is null)
        {
            throw new InvalidOperationException("A ref target is null; initialise it in the component: ElementRef Search { get; } = new();");
        }

        reference.Bind(Context, node);
        OnDispose(() => reference.Unbind(node));
    }

    /// <summary>Binds an <see cref="ElementRef{TProxy}"/> to a custom element this scope created, as <see cref="Ref(ElementRef, int)"/> does.</summary>
    /// <typeparam name="TProxy">The proxy type of the element's tag.</typeparam>
    /// <param name="reference">The reference.</param>
    /// <param name="node">The element id.</param>
    /// <param name="tag">The element's tag name.</param>
    public void Ref<TProxy>(ElementRef<TProxy> reference, int node, string tag)
        where TProxy : class
    {
        if (reference is null)
        {
            throw new InvalidOperationException("A ref target is null; initialise it in the component: ElementRef<" + typeof(TProxy).Name + "> Player { get; } = new();");
        }

        reference.Bind(Context, node, tag);
        OnDispose(() => reference.Unbind(node));
    }

    /// <summary>
    /// Runs <paramref name="use"/> with the proxy of a custom element this scope created, once the commit that created the element has been
    /// applied by the sink (the host maps the node id to its element only then). Skipped when the scope is disposed first.
    /// </summary>
    /// <typeparam name="TProxy">The proxy type of the element's tag.</typeparam>
    /// <param name="node">The element id.</param>
    /// <param name="tag">The element's tag name.</param>
    /// <param name="use">Receives the proxy; subscribe to its events here and register the unsubscription with <see cref="OnDispose"/>.</param>
    /// <exception cref="InvalidOperationException">When it runs: the host provides no proxies, or returned none for the tag.</exception>
    /// <exception cref="InvalidCastException">When it runs: the host returned an object that is not a <typeparamref name="TProxy"/>.</exception>
    public void WithProxy<TProxy>(int node, string tag, Action<TProxy> use)
        where TProxy : class
    {
        ArgumentNullException.ThrowIfNull(use);
        Context.AfterCommit(() =>
        {
            if (!_disposed)
            {
                use((TProxy)Context.GetProxy(node, tag));
            }
        });
    }

    /// <summary>Creates a detached text node with fixed data.</summary>
    /// <param name="text">The data.</param>
    /// <returns>The node id.</returns>
    public int Text(string text) => Context.CreateText(text);

    /// <summary>Creates a detached text node that follows a value.</summary>
    /// <param name="deps">The state the value reads.</param>
    /// <param name="value">Computes the text.</param>
    /// <returns>The node id.</returns>
    public int Text(ulong deps, Func<string> value)
    {
        string last = value();
        int node = Context.CreateText(last);
        Subscribe(deps, () =>
        {
            string v = value();
            if (!string.Equals(v, last, StringComparison.Ordinal))
            {
                last = v;
                Context.SetText(node, v);
            }
        });
        return node;
    }

    /// <summary>Inserts a node this scope created. A node inserted into <see cref="ParentNode"/> is a top-level node of the scope and goes away with it.</summary>
    /// <param name="parent">The parent id.</param>
    /// <param name="child">The child id.</param>
    /// <param name="before">The sibling to insert before, or 0.</param>
    public void Insert(int parent, int child, int before = 0)
    {
        Context.Insert(parent, child, before);
        if (parent == ParentNode)
        {
            _entries.Add(new Entry(child, null));
        }
    }

    /// <summary>Sets a fixed attribute.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The value.</param>
    public void Attr(int node, string name, string value) => Context.SetAttribute(node, name, value);

    /// <summary>Sets an attribute that follows a value; <see langword="null"/> removes it.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="deps">The state the value reads.</param>
    /// <param name="value">Computes the value.</param>
    public void Attr(int node, string name, ulong deps, Func<string?> value)
    {
        string? last = value();
        if (last is not null)
        {
            Context.SetAttribute(node, name, last);
        }

        Subscribe(deps, () =>
        {
            string? v = value();
            if (!string.Equals(v, last, StringComparison.Ordinal))
            {
                last = v;
                if (v is null)
                {
                    Context.RemoveAttribute(node, name);
                }
                else
                {
                    Context.SetAttribute(node, name, v);
                }
            }
        });
    }

    /// <summary>Sets a DOM property of a custom element that follows a value, as a <see cref="ChangeKind.SetProperty"/> change.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="name">The property name.</param>
    /// <param name="deps">The state the value reads.</param>
    /// <param name="value">Computes the value as text, or <see langword="null"/> for the property to be <c>null</c>; nothing is recorded for a first value of <see langword="null"/>.</param>
    public void Prop(int node, string name, ulong deps, Func<string?> value) => Prop(node, name, PropertyKind.Text, deps, value);

    /// <summary>Sets a DOM property of a custom element that follows a value, with the value's type (protocol version 4).</summary>
    /// <param name="node">The element id.</param>
    /// <param name="name">The property name.</param>
    /// <param name="kind">The type the text stands for; see <see cref="UiContext.SetProperty(int, string, string?, PropertyKind)"/>.</param>
    /// <param name="deps">The state the value reads.</param>
    /// <param name="value">Computes the value as text, or <see langword="null"/> for null; nothing is recorded for a first value of <see langword="null"/>.</param>
    public void Prop(int node, string name, PropertyKind kind, ulong deps, Func<string?> value)
    {
        string? last = value();
        if (last is not null)
        {
            Context.SetProperty(node, name, last, kind);
        }

        Subscribe(deps, () =>
        {
            string? v = value();
            if (!string.Equals(v, last, StringComparison.Ordinal))
            {
                last = v;
                Context.SetProperty(node, name, v, kind);
            }
        });
    }

    /// <summary>Sets a boolean attribute (present with an empty value, or absent) that follows a value.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="deps">The state the value reads.</param>
    /// <param name="value">Computes whether the attribute is present.</param>
    public void BoolAttr(int node, string name, ulong deps, Func<bool> value) =>
        Attr(node, name, deps, () => value() ? "" : null);

    /// <summary>Toggles a class on an element as a condition changes.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="cls">The class name.</param>
    /// <param name="deps">The state the condition reads.</param>
    /// <param name="on">Computes whether the class is present.</param>
    public void ClassIf(int node, string cls, ulong deps, Func<bool> on)
    {
        bool last = on();
        if (last)
        {
            Context.SetClass(node, cls, true);
        }

        Subscribe(deps, () =>
        {
            bool v = on();
            if (v != last)
            {
                last = v;
                Context.SetClass(node, cls, v);
            }
        });
    }

    /// <summary>Adds the classes in a fixed, space-separated list; classes the element already has stay.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="classes">The class names.</param>
    public void ClassTokens(int node, string classes)
    {
        foreach (string t in SplitClasses(classes))
        {
            Context.SetClass(node, t, true);
        }
    }

    /// <summary>
    /// Keeps a space-separated list of classes that follows a value, adding and removing only the classes that changed, so classes
    /// that other bindings or a parent component added to the same element stay.
    /// </summary>
    /// <param name="node">The element id.</param>
    /// <param name="deps">The state the value reads.</param>
    /// <param name="value">Computes the list, or <see langword="null"/> for none.</param>
    public void ClassList(int node, ulong deps, Func<string?> value)
    {
        string[] last = SplitClasses(value());
        foreach (string t in last)
        {
            Context.SetClass(node, t, true);
        }

        Subscribe(deps, () =>
        {
            string[] next = SplitClasses(value());
            foreach (string t in last)
            {
                if (Array.IndexOf(next, t) < 0)
                {
                    Context.SetClass(node, t, false);
                }
            }

            foreach (string t in next)
            {
                if (Array.IndexOf(last, t) < 0)
                {
                    Context.SetClass(node, t, true);
                }
            }

            last = next;
        });
    }

    private static string[] SplitClasses(string? list) =>
        string.IsNullOrWhiteSpace(list) ? [] : list.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Sets a fixed inline style declaration a parent component passes to a child's element; the declaration then wins over the child's own binding of the same property.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="property">The CSS property.</param>
    /// <param name="value">The value.</param>
    public void StyleFixed(int node, string property, string value)
    {
        Context.SetStyle(node, property, value);
        MarkForwardedStyle(node, property);
    }

    private void MarkForwardedStyle(int node, string property)
    {
        if (_forwarding)
        {
            Context.MarkForwardedStyle(node, property);
            _cleanups.Add(() => Context.UnmarkForwardedStyle(node, property));
        }
    }

    /// <summary>
    /// Applies what the parent component passed with <c>SetForward</c> to the element a template marked with <c>forward-attrs</c>.
    /// Does nothing when the parent passed nothing. Call it after the element's own attributes are set.
    /// </summary>
    /// <param name="node">The element id.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void Forward(int node)
    {
        SlotContent? content = Owner.Forwarded;
        if (content is null)
        {
            return;
        }

        // The element is not a top-level node of this scope, so the new scope owns no nodes: it only carries the parent's bindings and listeners.
        Scope s = AddChild(node, 0, content.Owner);
        s._forwarding = true;
        content.Build(s, node, 0);
    }

    private bool _forwarding;

    /// <summary>Sets an inline style declaration that follows a value; <see langword="null"/> removes it.</summary>
    /// <param name="node">The element id.</param>
    /// <param name="property">The CSS property.</param>
    /// <param name="deps">The state the value reads.</param>
    /// <param name="value">Computes the value.</param>
    public void Style(int node, string property, ulong deps, Func<string?> value)
    {
        string? last = value();
        if (last is not null)
        {
            Context.SetStyle(node, property, last);
        }

        MarkForwardedStyle(node, property);

        Subscribe(deps, () =>
        {
            string? v = value();
            if (!string.Equals(v, last, StringComparison.Ordinal))
            {
                last = v;
                if (_forwarding || !Context.IsForwardedStyle(node, property))
                {
                    Context.SetStyle(node, property, v);
                }
            }
        });
    }

    /// <summary>Listens for an event type on a node. A payload of a different class than <typeparamref name="TEvent"/> is dropped with a diagnostic.</summary>
    /// <typeparam name="TEvent">The payload class for the type; see <see cref="DomEvents.PayloadOf"/>.</typeparam>
    /// <param name="node">The node id.</param>
    /// <param name="type">The DOM event type.</param>
    /// <param name="handler">The handler.</param>
    public void Listen<TEvent>(int node, string type, Action<TEvent> handler)
        where TEvent : DomEvent
    {
        Action<DomEvent> wrapped = e =>
        {
            if (e is TEvent t)
            {
                handler(t);
            }
            else
            {
                Context.Diagnostics?.Invoke($"'{type}' event on node {node} carries {e.GetType().Name}, expected {typeof(TEvent).Name}; dropped.");
            }
        };
        _listeners.Add((node, type, wrapped));
        Context.AddListener(node, type, wrapped);
    }

    /// <summary>Two-way binds a form control's <c>value</c> property: state to control, and the control's <c>input</c> events to state.</summary>
    /// <param name="node">The control's id.</param>
    /// <param name="deps">The state <paramref name="get"/> reads.</param>
    /// <param name="get">Reads the state.</param>
    /// <param name="set">Writes the state.</param>
    public void BindValue(int node, ulong deps, Func<string> get, Action<string> set)
    {
        string last = get();
        Context.SetProperty(node, "value", last);
        Subscribe(deps, () =>
        {
            string v = get();
            if (!string.Equals(v, last, StringComparison.Ordinal))
            {
                last = v;
                Context.SetProperty(node, "value", v);
            }
        });
        Listen<InputEvent>(node, "input", e =>
        {
            // Remember what the control already shows so the state change does not write it back (that would reset the caret).
            last = e.Value;
            set(e.Value);
        });
    }

    /// <summary>Two-way binds a checkbox's or radio button's <c>checked</c> property: state to control, and the control's <c>change</c> events to state.</summary>
    /// <param name="node">The control's id.</param>
    /// <param name="deps">The state <paramref name="get"/> reads.</param>
    /// <param name="get">Reads the state.</param>
    /// <param name="set">Writes the state.</param>
    public void BindChecked(int node, ulong deps, Func<bool> get, Action<bool> set)
    {
        bool last = get();
        Context.SetProperty(node, "checked", last ? "true" : "false");
        Subscribe(deps, () =>
        {
            bool v = get();
            if (v != last)
            {
                last = v;
                Context.SetProperty(node, "checked", v ? "true" : "false");
            }
        });
        Listen<InputEvent>(node, "change", e =>
        {
            last = e.Checked;
            set(e.Checked);
        });
    }

    /// <summary>Runs an action now and again whenever state it depends on changes; used to pass parameters to child components.</summary>
    /// <param name="deps">The state the action reads.</param>
    /// <param name="action">The action; it should only assign when the value differs (state setters already do).</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void Param(ulong deps, Action action)
    {
        action();
        Subscribe(deps, action);
    }

    /// <summary>Registers a function to run when the scope is disposed, after listeners are removed and before its nodes are.</summary>
    /// <param name="cleanup">The function.</param>
    public void OnDispose(Action cleanup) => _cleanups.Add(cleanup);

    private readonly List<Action> _cleanups = [];

    /// <summary>Mounts a child component into this scope.</summary>
    /// <param name="child">A component that is not mounted.</param>
    /// <param name="parent">The parent node id.</param>
    /// <param name="before">The sibling to insert before, or 0.</param>
    public void Child(Component child, int parent, int before)
    {
        ArgumentNullException.ThrowIfNull(child);
        child.MountInto(Context, this, parent, before);
        Owner.AddChild(child);
    }

    /// <summary>Renders the content a parent passed for a slot, or <paramref name="fallback"/> when it passed none.</summary>
    /// <param name="name">The slot name; <c>"default"</c> for the unnamed one.</param>
    /// <param name="parent">The parent node id.</param>
    /// <param name="before">The sibling to insert before, or 0.</param>
    /// <param name="fallback">Builds the default content, or <see langword="null"/> for none.</param>
    public void Slot(string name, int parent, int before, BlockBuilder? fallback = null)
    {
        SlotContent? content = Owner.GetSlot(name);
        if (content is not null)
        {
            Scope s = AddChild(parent, before, content.Owner);
            content.Build(s, parent, before);
        }
        else if (fallback is not null)
        {
            Scope s = AddChild(parent, before, Owner);
            fallback(s, parent, before);
        }
    }

    /// <summary>Builds a conditional: shows the branch that <paramref name="select"/> picks and swaps it when the pick changes.</summary>
    /// <param name="parent">The parent node id.</param>
    /// <param name="before">The anchor to insert before, or 0 when the block is the last child of its parent.</param>
    /// <param name="deps">The state <paramref name="select"/> reads.</param>
    /// <param name="select">Returns the branch index, or -1 for none.</param>
    /// <param name="branches">The branches.</param>
    public void If(int parent, int before, ulong deps, Func<int> select, params BlockBuilder[] branches)
    {
        Scope? current = null;
        int currentIndex = -1;
        Subscribe(deps, Update, runNow: true);

        void Update()
        {
            int i = select();
            if (i == currentIndex)
            {
                return;
            }

            if (current is not null)
            {
                current.Dispose(true);
                current = null;
            }

            currentIndex = i;
            if (i >= 0)
            {
                current = AddChild(parent, before, Owner);
                branches[i](current, parent, before);
            }
        }
    }

    /// <summary>
    /// Builds a keyed list. When the sequence changes, only what differs is touched: rows are matched from both ends first, so an
    /// append, a prepend, an insert or a removal in the middle creates, removes or moves only the rows involved and emits no change
    /// for the others. A stretch that was reordered is matched by key and only rows outside its longest run that is already in order
    /// are moved. A change costs a key comparison per row plus work proportional to the rows that changed; no binding of an unchanged
    /// row runs. A row's bindings that read <see cref="Row{T}.Index"/> run again when its position shifts.
    /// </summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <typeparam name="TKey">The key type; keys must be unique within the list.</typeparam>
    /// <param name="parent">The parent node id.</param>
    /// <param name="before">The anchor to insert before, or 0 when the list is the last child of its parent.</param>
    /// <param name="deps">The state <paramref name="items"/> reads.</param>
    /// <param name="items">Returns the current sequence.</param>
    /// <param name="key">Returns an item's key.</param>
    /// <param name="build">Builds one row.</param>
    /// <exception cref="InvalidOperationException">Two items have the same key.</exception>
    public void Each<T, TKey>(int parent, int before, ulong deps, Func<IEnumerable<T>> items, Func<T, TKey> key, RowBuilder<T> build)
        where TKey : notnull
    {
        Scope list = AddChild(parent, before, Owner);
        var rows = new List<Row<T>>();
        var keys = new List<TKey>();
        var byKey = new Dictionary<TKey, Row<T>>();
        var keyEq = EqualityComparer<TKey>.Default;
        var itemEq = EqualityComparer<T>.Default;
        List<Row<T>>? pending = null;
        list.Subscribe(deps, Update, runNow: true);

        void Queue(Row<T> row)
        {
            if (!row.Queued)
            {
                row.Queued = true;
                (pending ??= []).Add(row);
            }
        }

        void Update()
        {
            IEnumerable<T> source = items();
            IList<T> next = source as IList<T> ?? new List<T>(source);
            int n = next.Count;
            int m = rows.Count;

            // Rows that keep their place at the start and at the end.
            int s = 0;
            int lim = Math.Min(m, n);
            while (s < lim && keyEq.Equals(key(next[s]), keys[s]))
            {
                if (!itemEq.Equals(rows[s].Item, next[s]))
                {
                    rows[s].Item = next[s];
                    Queue(rows[s]);
                }

                s++;
            }

            int e1 = m;
            int e2 = n;
            while (e1 > s && e2 > s && keyEq.Equals(key(next[e2 - 1]), keys[e1 - 1]))
            {
                Row<T> kept = rows[e1 - 1];
                if (!itemEq.Equals(kept.Item, next[e2 - 1]))
                {
                    kept.Item = next[e2 - 1];
                    Queue(kept);
                }

                e1--;
                e2--;
            }

            int oldCount = e1 - s;
            int newCount = e2 - s;
            if (oldCount > 0 || newCount > 0)
            {
                Splice(s, e1, e2, next);
            }

            // Positions: only rows after the first change can have moved. Bindings run only for rows that read the index.
            int end = n == m ? e2 : n;
            for (int i = s; i < end; i++)
            {
                Row<T> r = rows[i];
                if (r.Pos != i)
                {
                    r.Pos = i;
                    if (r.UsesIndex)
                    {
                        Queue(r);
                    }
                }
            }

            if (pending is not null)
            {
                List<Row<T>> run = pending;
                pending = null;
                foreach (Row<T> r in run)
                {
                    r.Queued = false;
                    r.Scope.Run(Owner, ItemDeps);
                }
            }
        }

        // Replaces the old rows [s, e1) by the new items [s, e2), creating, removing and moving only what differs.
        void Splice(int s, int e1, int e2, IList<T> next)
        {
            int oldCount = e1 - s;
            int newCount = e2 - s;
            var newKeys = new TKey[newCount];
            var wanted = new Dictionary<TKey, int>(newCount);
            for (int j = 0; j < newCount; j++)
            {
                newKeys[j] = key(next[s + j]);
                if (!wanted.TryAdd(newKeys[j], j))
                {
                    throw new InvalidOperationException($"Duplicate key '{newKeys[j]}' in a keyed list; keys must be unique.");
                }
            }

            // Where each new row's old row sits within the old stretch; -1 marks a new row. A key found outside the stretch is a duplicate.
            var seq = new int[newCount];
            var keepOld = oldCount == 0 ? null : new bool[oldCount];
            int reused = 0;
            for (int j = 0; j < newCount; j++)
            {
                if (byKey.TryGetValue(newKeys[j], out Row<T>? old))
                {
                    int p = old.Pos - s;
                    if (p < 0 || p >= oldCount)
                    {
                        throw new InvalidOperationException($"Duplicate key '{newKeys[j]}' in a keyed list; keys must be unique.");
                    }

                    seq[j] = p;
                    keepOld![p] = true;
                    reused++;
                }
                else
                {
                    seq[j] = -1;
                }
            }

            // Where the stretch ends in the document: the first node of the row after it.
            int anchor = before;
            for (int i = e1; i < rows.Count; i++)
            {
                int first = rows[i].Scope.FirstNode();
                if (first != 0)
                {
                    anchor = first;
                    break;
                }
            }

            for (int p = 0; p < oldCount; p++)
            {
                if (!keepOld![p])
                {
                    Row<T> gone = rows[s + p];
                    byKey.Remove(keys[s + p]);
                    gone.Scope.Dispose(true, detach: false);
                }
            }

            bool[]? stays = reused > 1 ? LongestIncreasing(seq) : null;
            var placed = new Row<T>[newCount];
            var nodes = new List<int>();

            // A development-build rebuild matches new nodes to old ones in document order, so a stretch that is all new is built first to last.
            bool forward = reused == 0 && Context.IsReusingNodes;
            for (int step = 0; step < newCount; step++)
            {
                int j = forward ? step : newCount - 1 - step;
                Row<T> row;
                if (seq[j] >= 0)
                {
                    row = rows[s + seq[j]];
                    if (stays is not null && !stays[j])
                    {
                        nodes.Clear();
                        row.Scope.CollectNodes(nodes);
                        foreach (int node in nodes)
                        {
                            Context.Move(parent, node, anchor);
                        }
                    }

                    if (!itemEq.Equals(row.Item, next[s + j]))
                    {
                        row.Item = next[s + j];
                        Queue(row);
                    }
                }
                else
                {
                    Scope rs = list.NewRowScope(parent);
                    row = new Row<T>(rs, next[s + j], s + j);
                    byKey[newKeys[j]] = row;
                    build(row, parent, anchor);
                }

                placed[j] = row;
                int firstNode = row.Scope.FirstNode();
                if (firstNode != 0 && !forward)
                {
                    anchor = firstNode;
                }
            }

            var placedKeys = newKeys;
            var placedScopes = new Scope[newCount];
            var placedEntries = new Entry[newCount];
            for (int j = 0; j < newCount; j++)
            {
                placedScopes[j] = placed[j].Scope;
                placedEntries[j] = new Entry(0, placed[j].Scope);
            }

            Replace(rows, s, oldCount, placed);
            Replace(keys, s, oldCount, placedKeys);
            Replace(list._children, s, oldCount, placedScopes);
            Replace(list._entries, s, oldCount, placedEntries);
        }
    }

    // Swaps list[start, start + removed) for the replacement, moving the tail once.
    private static void Replace<TItem>(List<TItem> list, int start, int removed, TItem[] replacement)
    {
        int common = Math.Min(removed, replacement.Length);
        for (int i = 0; i < common; i++)
        {
            list[start + i] = replacement[i];
        }

        if (removed > common)
        {
            list.RemoveRange(start + common, removed - common);
        }
        else if (replacement.Length > common)
        {
            list.InsertRange(start + common, new ArraySegment<TItem>(replacement, common, replacement.Length - common));
        }
    }

    // A scope for one list row: owned by this list scope, but kept in the list's order by the list itself.
    private Scope NewRowScope(int parent)
    {
        var child = new Scope(Context, Owner, this, parent) { _top = parent == ParentNode };
        return child;
    }

    internal void Subscribe(ulong deps, Action run, bool runNow = false)
    {
        if (runNow)
        {
            run();
        }

        if (deps != 0)
        {
            _subs.Add(new Subscription(deps, run));
            _subDeps |= deps;
            for (Scope? p = _parent; p is not null && (p._belowDeps & deps) != deps; p = p._parent)
            {
                p._belowDeps |= deps;
            }
        }
    }

    internal void Run(Component owner, ulong mask)
    {
        if (_disposed)
        {
            return;
        }

        if (ReferenceEquals(Owner, owner) && (_subDeps & mask) != 0)
        {
            int n = _subs.Count;
            for (int i = 0; i < n && !_disposed; i++)
            {
                Subscription s = _subs[i];
                if ((s.Deps & mask) != 0)
                {
                    s.Run();
                }
            }
        }

        // Nothing below subscribed to these bits: skip the walk, so a list of rows that only read their item costs nothing here.
        if ((_belowDeps & mask) == 0)
        {
            return;
        }

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].Run(owner, mask);
        }
    }

    internal Scope AddChild(int parent, int before, Component owner, bool manualEntry = false)
    {
        var child = new Scope(Context, owner, this, parent);
        _children.Add(child);
        child._top = parent == ParentNode;
        if (!manualEntry && child._top)
        {
            int at = before == 0 ? -1 : _entries.FindIndex(e => e.Node == before);
            if (at < 0)
            {
                _entries.Add(new Entry(0, child));
            }
            else
            {
                _entries.Insert(at, new Entry(0, child));
            }
        }

        return child;
    }

    internal void Dispose(bool remove, bool detach = true, bool recordListenerRemoval = false)
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Mounted?.BeginDispose();
        foreach (Scope c in _children)
        {
            c.Dispose(remove && c._top, detach: false, recordListenerRemoval);
        }

        _children.Clear();
        foreach ((int node, string type, Action<DomEvent> handler) in _listeners)
        {
            // A window or document listener outlives every node, so its removal is always recorded.
            Context.RemoveListener(node, type, handler, nodeRemoved: !recordListenerRemoval && node >= 0);
        }

        _listeners.Clear();
        foreach (Action a in _cleanups)
        {
            a();
        }

        _subs.Clear();
        if (remove)
        {
            foreach (Entry e in _entries)
            {
                if (e.Child is null)
                {
                    Context.Remove(e.Node);
                }
            }
        }

        _entries.Clear();
        if (detach && _parent is not null)
        {
            _parent._children.Remove(this);
            _parent._entries.RemoveAll(e => ReferenceEquals(e.Child, this));
        }
    }

    internal void CollectNodes(List<int> into)
    {
        foreach (Entry e in _entries)
        {
            if (e.Child is null)
            {
                into.Add(e.Node);
            }
            else
            {
                e.Child.CollectNodes(into);
            }
        }
    }

    internal int FirstNode()
    {
        foreach (Entry e in _entries)
        {
            int n = e.Child is null ? e.Node : e.Child.FirstNode();
            if (n != 0)
            {
                return n;
            }
        }

        return 0;
    }

    // Marks which positions of a sequence form a longest strictly increasing run, ignoring entries below zero.
    private static bool[] LongestIncreasing(int[] seq)
    {
        var stays = new bool[seq.Length];
        var tails = new List<int>();
        var prev = new int[seq.Length];
        for (int i = 0; i < seq.Length; i++)
        {
            prev[i] = -1;
            if (seq[i] < 0)
            {
                continue;
            }

            int lo = 0;
            int hi = tails.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (seq[tails[mid]] < seq[i])
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid;
                }
            }

            if (lo > 0)
            {
                prev[i] = tails[lo - 1];
            }

            if (lo == tails.Count)
            {
                tails.Add(i);
            }
            else
            {
                tails[lo] = i;
            }
        }

        for (int k = tails.Count == 0 ? -1 : tails[^1]; k >= 0; k = prev[k])
        {
            stays[k] = true;
        }

        return stays;
    }

    private readonly record struct Entry(int Node, Scope? Child);

    private sealed class Subscription(ulong deps, Action run)
    {
        public ulong Deps { get; } = deps;

        public Action Run { get; } = run;
    }
}
