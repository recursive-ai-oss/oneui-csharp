using System.Linq;
using System.Text;

namespace OneUI.Components.Reference;

/// <summary>A node of the <see cref="ReferenceDocument"/>: an element or a text node, with the state the change-set protocol can set.</summary>
public sealed class DomNode
{
    private readonly List<DomNode> _children = [];
    private readonly Dictionary<string, string> _attributes = [];
    private readonly Dictionary<string, string> _style = [];
    private readonly Dictionary<string, string> _properties = [];
    private readonly HashSet<string> _listens = [];

    internal DomNode(int id, string? tag, string? text, string? ns = null)
    {
        Id = id;
        Tag = tag;
        Text = text;
        Namespace = tag is null ? null : ns ?? ChangeSetProtocol.HtmlNamespace;
    }

    /// <summary>The element's namespace URI (<see cref="ChangeSetProtocol.HtmlNamespace"/> unless created with <see cref="ChangeKind.CreateElementNS"/>), or <see langword="null"/> for a text node.</summary>
    public string? Namespace { get; }

    /// <summary>Whether this is an element in the SVG namespace.</summary>
    public bool IsSvg => Namespace == ChangeSetProtocol.SvgNamespace;

    /// <summary>The node id from the change set.</summary>
    public int Id { get; }

    /// <summary>The lower-case tag name, or <see langword="null"/> for a text node.</summary>
    public string? Tag { get; }

    /// <summary>Whether the element is a showing popover (<c>:popover-open</c>).</summary>
    public bool IsPopoverOpen { get; internal set; }

    /// <summary>Whether the element is a dialog opened as a modal and still open (<c>:modal</c>).</summary>
    public bool IsModal => IsModalDialog && GetAttribute("open") is not null;

    internal bool IsModalDialog { get; set; }

    // Whether the value property was last set by typing rather than by the component: minlength constrains only that.
    internal bool UserEdited { get; set; }

    /// <summary>The data of a text node, or <see langword="null"/> for an element.</summary>
    public string? Text { get; internal set; }

    /// <summary>Whether the node is an element.</summary>
    public bool IsElement => Tag is not null;

    /// <summary>The parent, or <see langword="null"/> for a detached node and the root.</summary>
    public DomNode? Parent { get; internal set; }

    /// <summary>The children in order.</summary>
    public IReadOnlyList<DomNode> Children => _children;

    /// <summary>The element's classes in order.</summary>
    public List<string> Classes { get; } = [];

    /// <summary>The inline style declarations by property name.</summary>
    public IReadOnlyDictionary<string, string> Style => _style;

    /// <summary>The attributes other than <c>class</c>, by name.</summary>
    public IReadOnlyDictionary<string, string> Attributes => _attributes;

    /// <summary>The DOM properties set through the protocol (<c>value</c>, <c>checked</c>).</summary>
    public IReadOnlyDictionary<string, string> Properties => _properties;

    /// <summary>Whether a listener for the event type is registered on this node.</summary>
    /// <param name="type">The DOM event type.</param>
    /// <returns>True when a listener was added and not removed.</returns>
    public bool Listens(string type) => _listens.Contains(type);

    /// <summary>The value of an attribute, with <c>class</c> read from the class list; <see langword="null"/> when absent.</summary>
    /// <param name="name">The attribute name.</param>
    /// <returns>The value or null.</returns>
    public string? GetAttribute(string name) =>
        name == "class" ? (Classes.Count == 0 ? null : string.Join(' ', Classes)) : _attributes.GetValueOrDefault(name);

    /// <summary>The value of a DOM property set through the protocol, or <see langword="null"/>.</summary>
    /// <param name="name">The property name.</param>
    /// <returns>The value or null.</returns>
    public string? GetProperty(string name) => _properties.GetValueOrDefault(name);

    /// <summary>The concatenated text of this node and its descendants.</summary>
    public string TextContent
    {
        get
        {
            if (Text is not null)
            {
                return Text;
            }

            var sb = new StringBuilder();
            foreach (DomNode c in _children)
            {
                sb.Append(c.TextContent);
            }

            return sb.ToString();
        }
    }

    internal IEnumerable<DomNode> ElementChildren() => _children.Where(c => c.IsElement);

    internal void SetAttr(string name, string value)
    {
        if (name == "class")
        {
            Classes.Clear();
            Classes.AddRange(value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
        else
        {
            _attributes[name] = value;
        }
    }

    internal void RemoveAttr(string name)
    {
        if (name == "class")
        {
            Classes.Clear();
        }
        else
        {
            _attributes.Remove(name);
        }
    }

    internal void SetStyleValue(string name, string? value)
    {
        if (value is null)
        {
            _style.Remove(name);
        }
        else
        {
            _style[name] = value;
        }
    }

    internal void SetProp(string name, string value) => _properties[name] = value;

    internal void SetListener(string type, bool on)
    {
        if (on)
        {
            _listens.Add(type);
        }
        else
        {
            _listens.Remove(type);
        }
    }

    internal List<DomNode> ChildList => _children;

    internal void Serialize(StringBuilder sb, int depth, bool indent)
    {
        if (indent)
        {
            sb.Append(' ', depth * 2);
        }

        if (Tag is null)
        {
            sb.Append(Text);
        }
        else
        {
            sb.Append('<').Append(Tag);
            if (Classes.Count > 0)
            {
                sb.Append(" class=\"").Append(string.Join(' ', Classes)).Append('"');
            }

            foreach (KeyValuePair<string, string> a in _attributes.OrderBy(a => a.Key, StringComparer.Ordinal))
            {
                sb.Append(' ').Append(a.Key);
                if (a.Value.Length > 0)
                {
                    sb.Append("=\"").Append(a.Value).Append('"');
                }
            }

            if (_style.Count > 0)
            {
                sb.Append(" style=\"").Append(string.Join("; ", _style.Select(s => s.Key + ": " + s.Value))).Append('"');
            }

            foreach (KeyValuePair<string, string> p in _properties.OrderBy(a => a.Key, StringComparer.Ordinal))
            {
                sb.Append(" .").Append(p.Key).Append("=\"").Append(p.Value).Append('"');
            }

            sb.Append('>');
            foreach (DomNode c in _children)
            {
                if (indent)
                {
                    sb.Append('\n');
                }

                c.Serialize(sb, depth + 1, indent);
            }

            if (indent && _children.Count > 0)
            {
                sb.Append('\n').Append(' ', depth * 2);
            }

            sb.Append("</").Append(Tag).Append('>');
        }
    }
}

/// <summary>
/// An in-memory document that applies change sets. It is the backend that tests and the harness use before a native one is
/// attached: it validates every change, keeps the commits it received, answers selector queries and dispatches DOM events
/// (with bubbling and the checkbox default action) back into the <see cref="UiContext"/>.
/// </summary>
/// <remarks>Not thread-safe; use it on the thread that drives the context.</remarks>
public sealed partial class ReferenceDocument : IChangeSink, IDocumentQueries, OneUI.Canvas.ICanvasHost, OneUI.Media.IMediaHost
{
    private readonly Dictionary<int, DomNode> _nodes = [];
    private readonly List<ChangeSet> _commits = [];
    private readonly List<(string Key, string Css)> _sheets = [];

    /// <summary>Creates a document with the root container (id <see cref="ChangeSetProtocol.RootNode"/>).</summary>
    public ReferenceDocument()
    {
        Root = new DomNode(ChangeSetProtocol.RootNode, "root", null);
        _nodes[Root.Id] = Root;
    }

    /// <summary>The container that top-level components are inserted into.</summary>
    public DomNode Root { get; }

    /// <summary>The context whose handlers receive the events this document dispatches. Set it after creating the context.</summary>
    public UiContext? Context { get; set; }

    /// <summary>Every commit received, oldest first.</summary>
    public IReadOnlyList<ChangeSet> Commits => _commits;

    /// <summary>The style sheets added through the protocol, by key.</summary>
    public IReadOnlyList<(string Key, string Css)> StyleSheets => _sheets;

    /// <summary>Forgets the commits received so far, so a test can assert on the next one alone.</summary>
    public void ClearCommits() => _commits.Clear();

    /// <inheritdoc />
    public void Apply(ChangeSet changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        if (changes.Version < 1 || changes.Version > ChangeSetProtocol.Version)
        {
            throw new ChangeSetException($"Unsupported change-set version {changes.Version}.");
        }

        _commits.Add(changes);
        foreach (Change c in changes.Changes)
        {
            Apply(c);
        }

        DrainFocusEvents();
    }

    /// <summary>Finds the first element, in document order, that matches a selector.</summary>
    /// <param name="selector">The selector; see <see cref="SelectorSyntaxException"/> for what is not supported.</param>
    /// <returns>The element, or <see langword="null"/>.</returns>
    /// <exception cref="SelectorSyntaxException">The selector is malformed or uses an unsupported feature.</exception>
    public DomNode? Query(string selector)
    {
        IReadOnlyList<DomNode> all = QueryAll(selector);
        return all.Count > 0 ? all[0] : null;
    }

    /// <summary>Finds every element that matches a selector, in document order.</summary>
    /// <param name="selector">The selector.</param>
    /// <returns>The matches.</returns>
    /// <exception cref="SelectorSyntaxException">The selector is malformed or uses an unsupported feature.</exception>
    public IReadOnlyList<DomNode> QueryAll(string selector)
    {
        SelectorMatcher m = SelectorMatcher.Parse(selector);
        var result = new List<DomNode>();
        Walk(Root, n =>
        {
            if (!ReferenceEquals(n, Root) && m.Matches(n))
            {
                result.Add(n);
            }
        });
        return result;
    }

    /// <summary>Finds an element or throws with the selector in the message.</summary>
    /// <param name="selector">The selector.</param>
    /// <returns>The first match.</returns>
    /// <exception cref="InvalidOperationException">Nothing matches.</exception>
    public DomNode Require(string selector) => Query(selector) ?? throw new InvalidOperationException($"No element matches '{selector}'.");

    /// <summary>The text content of the first match.</summary>
    /// <param name="selector">The selector.</param>
    /// <returns>The text.</returns>
    /// <exception cref="InvalidOperationException">Nothing matches.</exception>
    public string Text(string selector) => Require(selector).TextContent;

    /// <summary>Serializes the document under the root as HTML-like text for assertions and diagnostics: classes, attributes, inline style and <c>.property</c> values.</summary>
    /// <param name="indent">Whether to put each node on its own indented line.</param>
    /// <returns>The text.</returns>
    public string ToHtml(bool indent = false)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < Root.Children.Count; i++)
        {
            if (indent && i > 0)
            {
                sb.Append('\n');
            }

            Root.Children[i].Serialize(sb, 0, indent);
        }

        return sb.ToString();
    }

    /// <summary>Finds a node by id; null for an unknown or removed id.</summary>
    /// <param name="id">The node id.</param>
    /// <returns>The node or null.</returns>
    public DomNode? Node(int id) => _nodes.GetValueOrDefault(id);

    /// <summary>Dispatches any event at the first match, bubbling when the event type bubbles.</summary>
    /// <param name="selector">The selector.</param>
    /// <param name="create">Builds the event given the target node id.</param>
    /// <returns>The event, so the caller can read <see cref="DomEvent.DefaultPrevented"/>.</returns>
    public DomEvent Dispatch(string selector, Func<int, DomEvent> create)
    {
        DomNode n = Require(selector);
        DomEvent e = create(n.Id);
        Run(() => Dispatch(n, e));
        return e;
    }

    private void Run(Action a)
    {
        UiContext ctx = Context ?? throw new InvalidOperationException("Set ReferenceDocument.Context to the UiContext before dispatching events.");
        // No batch around the whole action: each listener's changes reach the document before the next one runs and before the
        // default action, as in a browser.
        a();
        DrainFocusEvents();
    }

    private void Dispatch(DomNode target, DomEvent e)
    {
        UiContext ctx = Context!;
        bool bubbles = DomEvents.Bubbles(e.Type);
        if (!bubbles && target.Tag is not ("audio" or "video"))
        {
            // The media event names mean that only at a media element; a custom element's event of the same name bubbles.
            bubbles = DomEvents.IsMediaOnly(e.Type);
        }

        // The path is fixed before the first listener runs, whatever the listeners then move or remove.
        var path = new List<DomNode> { target };
        for (DomNode? n = target.Parent; bubbles && n is not null; n = n.Parent)
        {
            path.Add(n);
        }

        foreach (DomNode n in path)
        {
            if (e.PropagationStopped)
            {
                break;
            }

            if (n.Listens(e.Type))
            {
                ctx.Dispatch(n.Id, e);
                ctx.CommitAfterListener();
            }
        }
    }

    private static void Walk(DomNode n, Action<DomNode> visit)
    {
        visit(n);
        foreach (DomNode c in n.Children)
        {
            Walk(c, visit);
        }
    }

    private DomNode Get(int id, string what) =>
        _nodes.TryGetValue(id, out DomNode? n) ? n : throw new ChangeSetException($"{what}: node {id} does not exist.");

    private DomNode Element(int id, string what)
    {
        DomNode n = Get(id, what);
        return n.IsElement ? n : throw new ChangeSetException($"{what}: node {id} is not an element.");
    }

    private void Create(int id, string? tag, string? text, string? ns = null)
    {
        if (id <= 0 || !_nodes.TryAdd(id, new DomNode(id, tag, text, ns)))
        {
            throw new ChangeSetException($"Create: node id {id} is invalid or already used.");
        }
    }

    private static void Detach(DomNode n)
    {
        n.Parent?.ChildList.Remove(n);
        n.Parent = null;
    }

    private void Place(int parentId, int childId, int beforeId, bool move)
    {
        DomNode parent = Element(parentId, "Insert");
        DomNode child = Get(childId, "Insert");
        if (ReferenceEquals(child, Root))
        {
            throw new ChangeSetException("Insert: the root cannot be moved.");
        }

        if (!move && child.Parent is not null)
        {
            throw new ChangeSetException($"Insert: node {childId} is already in the tree; use Move.");
        }

        if (move && child.Parent is null)
        {
            throw new ChangeSetException($"Move: node {childId} is not in the tree.");
        }

        for (DomNode? a = parent; a is not null; a = a.Parent)
        {
            if (ReferenceEquals(a, child))
            {
                throw new ChangeSetException($"Insert: node {childId} cannot become a descendant of itself.");
            }
        }

        if (beforeId != 0)
        {
            DomNode before = Get(beforeId, "Insert");
            if (!ReferenceEquals(before.Parent, parent))
            {
                throw new ChangeSetException($"Insert: node {beforeId} is not a child of {parentId}.");
            }

            if (ReferenceEquals(before, child))
            {
                return;
            }
        }

        Detach(child);
        int index = beforeId != 0 ? parent.ChildList.IndexOf(Get(beforeId, "Insert")) : parent.ChildList.Count;

        parent.ChildList.Insert(index, child);
        child.Parent = parent;
    }

    private void Forget(DomNode n)
    {
        _nodes.Remove(n.Id);
        if (ReferenceEquals(n, FullscreenElement))
        {
            FullscreenElement = null;
        }

        if (ReferenceEquals(n, ActiveElement))
        {
            // As in the DOM, removing the focused element leaves the document with no focused element.
            ActiveElement = null;
        }

        foreach (DomNode c in n.Children)
        {
            Forget(c);
        }
    }

    private void Apply(Change c)
    {
        switch (c.Kind)
        {
            case ChangeKind.CreateElement:
                Create(c.Node, c.Name ?? throw new ChangeSetException("CreateElement without a tag."), null);
                break;
            case ChangeKind.CreateElementNS:
                Create(c.Node, c.Name ?? throw new ChangeSetException("CreateElementNS without a name."), null, c.Value ?? throw new ChangeSetException("CreateElementNS without a namespace."));
                break;
            case ChangeKind.Focus:
                FocusRequested(Element(c.Node, "Focus"));
                break;
            case ChangeKind.ScrollIntoView:
                ScrollIntoViewRequested(Element(c.Node, "ScrollIntoView"), c.Name, c.Value);
                break;
            case ChangeKind.ScrollTo:
                ScrollRequested(Element(c.Node, "ScrollTo"), c.Name, c.Value, by: false);
                break;
            case ChangeKind.ScrollBy:
                ScrollRequested(Element(c.Node, "ScrollBy"), c.Name, c.Value, by: true);
                break;
            case ChangeKind.ShowModal:
                ShowDialogRequested(Element(c.Node, "ShowModal"), modal: true);
                break;
            case ChangeKind.ShowDialog:
                ShowDialogRequested(Element(c.Node, "ShowDialog"), modal: false);
                break;
            case ChangeKind.CloseDialog:
                CloseDialogRequested(Element(c.Node, "CloseDialog"), c.Value);
                break;
            case ChangeKind.ShowPopover:
                SetPopover(Element(c.Node, "ShowPopover"), true);
                break;
            case ChangeKind.HidePopover:
                SetPopover(Element(c.Node, "HidePopover"), false);
                break;
            case ChangeKind.TogglePopover:
                DomNode tp = Element(c.Node, "TogglePopover");
                SetPopover(tp, c.Value is null ? !tp.IsPopoverOpen : c.Value == "true");
                break;
            case ChangeKind.RequestFullscreen:
                FullscreenRequested(Element(c.Node, "RequestFullscreen"));
                break;
            case ChangeKind.ExitFullscreen:
                ExitFullscreenRequested();
                break;
            case ChangeKind.CreateText:
                Create(c.Node, null, c.Value ?? "");
                break;
            case ChangeKind.Insert:
                Place(c.Node, c.Other, c.Before, move: false);
                break;
            case ChangeKind.Move:
                Place(c.Node, c.Other, c.Before, move: true);
                break;
            case ChangeKind.Remove:
                DomNode r = Get(c.Node, "Remove");
                if (ReferenceEquals(r, Root))
                {
                    throw new ChangeSetException("Remove: the root cannot be removed.");
                }

                Detach(r);
                Forget(r);
                break;
            case ChangeKind.SetAttribute:
                Element(c.Node, "SetAttribute").SetAttr(c.Name ?? "", c.Value ?? "");
                break;
            case ChangeKind.RemoveAttribute:
                Element(c.Node, "RemoveAttribute").RemoveAttr(c.Name ?? "");
                break;
            case ChangeKind.SetText:
                DomNode t = Get(c.Node, "SetText");
                if (t.IsElement)
                {
                    throw new ChangeSetException($"SetText: node {c.Node} is an element.");
                }

                t.Text = c.Value ?? "";
                break;
            case ChangeKind.AddClass:
                DomNode ac = Element(c.Node, "AddClass");
                if (!ac.Classes.Contains(c.Name ?? ""))
                {
                    ac.Classes.Add(c.Name ?? "");
                }

                break;
            case ChangeKind.RemoveClass:
                Element(c.Node, "RemoveClass").Classes.Remove(c.Name ?? "");
                break;
            case ChangeKind.SetStyle:
                Element(c.Node, "SetStyle").SetStyleValue(c.Name ?? "", c.Value ?? "");
                break;
            case ChangeKind.RemoveStyle:
                Element(c.Node, "RemoveStyle").SetStyleValue(c.Name ?? "", null);
                break;
            case ChangeKind.SetProperty:
                DomNode sp = Element(c.Node, "SetProperty");
                sp.SetProp(c.Name ?? "", c.Value ?? "");
                if (c.Name == "value")
                {
                    sp.UserEdited = false;
                }

                break;
            case ChangeKind.AddListener when c.Node is ChangeSetProtocol.WindowNode:
                _windowListens.Add(c.Name ?? "");
                break;
            case ChangeKind.AddListener when c.Node is ChangeSetProtocol.DocumentNode:
                _documentListens.Add(c.Name ?? "");
                break;
            case ChangeKind.RemoveListener when c.Node is ChangeSetProtocol.WindowNode:
                _windowListens.Remove(c.Name ?? "");
                break;
            case ChangeKind.RemoveListener when c.Node is ChangeSetProtocol.DocumentNode:
                _documentListens.Remove(c.Name ?? "");
                break;
            case ChangeKind.AddListener:
                Element(c.Node, "AddListener").SetListener(c.Name ?? "", true);
                break;
            case ChangeKind.RemoveListener:
                Element(c.Node, "RemoveListener").SetListener(c.Name ?? "", false);
                break;
            case ChangeKind.AddStyleSheet:
                _sheets.Add((c.Name ?? "", c.Value ?? ""));
                break;
            default:
                throw new ChangeSetException($"Unknown change kind {c.Kind}.");
        }
    }
}
