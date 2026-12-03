using System.Linq;
using OneUI.Components;

namespace OneUI.HotReload;

/// <summary>
/// Whether this app was built for template hot reload. It is a runtime feature switch (<c>OneUI.HotReload.Enabled</c>) that the app's
/// build sets from the <c>OneUIHotReload</c> MSBuild property: with it false the trimmer and NativeAOT remove the hot-reload code, and
/// the markup compiler writes none of its tables into the app.
/// </summary>
internal static class HotSwitch
{
    [System.Diagnostics.CodeAnalysis.FeatureSwitchDefinition("OneUI.HotReload.Enabled")]
    internal static bool IsEnabled { get; } = AppContext.TryGetSwitch("OneUI.HotReload.Enabled", out bool on) && on;
}

/// <summary>
/// A running copy of the document as the context has described it: which node is where, and the attributes, classes, styles and
/// properties each carries. Kept only in development builds, so a rebuilt template can reuse the nodes it already has.
/// </summary>
internal sealed class HotState
{
    internal sealed class Node
    {
        public int Id;
        public string Tag = "";
        public string? Ns;
        public bool IsText;
        public string Text = "";
        public int Parent;
        public List<int> Kids = [];
        public Dictionary<string, string> Attrs = [];
        public HashSet<string> Classes = [];
        public Dictionary<string, string> Styles = [];
        public Dictionary<string, string> Props = [];

        // Set while a rebuild is reusing the node: what the new template touched, so the rest can be cleared at the end.
        public bool Adopted;
        public HashSet<string> TouchedAttrs = [];
        public HashSet<string> TouchedClasses = [];
        public HashSet<string> TouchedStyles = [];
    }

    private readonly Dictionary<int, Node> _nodes = [];
    private readonly Dictionary<int, SourceLocation> _sources = [];

    public HotState()
    {
        _nodes[ChangeSetProtocol.RootNode] = new Node { Id = ChangeSetProtocol.RootNode, Tag = "#root" };
    }

    public ReuseSession? Session { get; set; }

    public Dictionary<int, SourceLocation> Sources => _sources;

    public Node? Find(int id) => _nodes.TryGetValue(id, out Node? n) ? n : null;

    public int NextSibling(int parent, int child)
    {
        Node? p = Find(parent);
        if (p is null)
        {
            return 0;
        }

        int i = p.Kids.IndexOf(child);
        return i >= 0 && i + 1 < p.Kids.Count ? p.Kids[i + 1] : 0;
    }

    public static HashSet<string> Tokens(string classAttr) =>
        [.. classAttr.Split([' ', '\t', '\n', '\r', '\f'], StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>Remembers what the user typed: it is the control's value now, so a rebuild that reuses the control does not mistake it for a stale one.</summary>
    public void NoteInput(int node, InputEvent e)
    {
        if (Find(node) is not { } n)
        {
            return;
        }

        if (e.Type == "change" && n.Attrs.GetValueOrDefault("type") is "checkbox" or "radio")
        {
            n.Props["checked"] = e.Checked ? "true" : "false";
        }
        else
        {
            n.Props["value"] = e.Value;
        }
    }

    public void Create(int id, string tag, string? ns, bool isText, string text)
    {
        _nodes[id] = new Node { Id = id, Tag = tag, Ns = ns, IsText = isText, Text = text };
    }

    /// <summary>Whether a change on a node the rebuild reused is already true of it (and so need not be sent). Marks what it touches.</summary>
    public bool IsRedundant(in Change c)
    {
        if (Session is null || Find(c.Node) is not { Adopted: true } n)
        {
            return false;
        }

        switch (c.Kind)
        {
            case ChangeKind.SetAttribute:
                n.TouchedAttrs.Add(c.Name!);
                if (c.Name == "class")
                {
                    HashSet<string> wanted = Tokens(c.Value!);
                    n.TouchedClasses.UnionWith(wanted);
                    return n.Attrs.TryGetValue("class", out string? cur) && cur == c.Value && n.Classes.SetEquals(wanted);
                }

                return n.Attrs.TryGetValue(c.Name!, out string? old) && old == c.Value;
            case ChangeKind.RemoveAttribute:
                n.TouchedAttrs.Add(c.Name!);
                return !n.Attrs.ContainsKey(c.Name!);
            case ChangeKind.AddClass:
                n.TouchedClasses.Add(c.Name!);
                return n.Classes.Contains(c.Name!);
            case ChangeKind.RemoveClass:
                n.TouchedClasses.Add(c.Name!);
                return !n.Classes.Contains(c.Name!);
            case ChangeKind.SetStyle:
                n.TouchedStyles.Add(c.Name!);
                return n.Styles.TryGetValue(c.Name!, out string? sv) && sv == c.Value;
            case ChangeKind.RemoveStyle:
                n.TouchedStyles.Add(c.Name!);
                return !n.Styles.ContainsKey(c.Name!);
            case ChangeKind.SetProperty:
                return n.Props.TryGetValue(c.Name!, out string? pv) && pv == c.Value;
            case ChangeKind.SetText:
                return n.Text == c.Value;
            default:
                return false;
        }
    }

    /// <summary>Updates the copy for a change that is being sent.</summary>
    public void Observe(in Change c)
    {
        switch (c.Kind)
        {
            case ChangeKind.Insert:
            case ChangeKind.Move:
                {
                    Node? parent = Find(c.Node);
                    Node? child = Find(c.Other);
                    if (parent is null || child is null)
                    {
                        return;
                    }

                    Detach(child);
                    int at = c.Before != 0 ? parent.Kids.IndexOf(c.Before) : -1;
                    if (at < 0)
                    {
                        parent.Kids.Add(child.Id);
                    }
                    else
                    {
                        parent.Kids.Insert(at, child.Id);
                    }

                    child.Parent = parent.Id;
                    break;
                }

            case ChangeKind.Remove:
                if (Find(c.Node) is { } gone)
                {
                    Detach(gone);
                    Forget(gone);
                }

                break;
            case ChangeKind.SetAttribute:
                if (Find(c.Node) is { } a)
                {
                    a.Attrs[c.Name!] = c.Value!;
                    if (c.Name == "class")
                    {
                        a.Classes = Tokens(c.Value!);
                    }
                }

                break;
            case ChangeKind.RemoveAttribute:
                if (Find(c.Node) is { } ra)
                {
                    ra.Attrs.Remove(c.Name!);
                    if (c.Name == "class")
                    {
                        ra.Classes.Clear();
                    }
                }

                break;
            case ChangeKind.AddClass:
                Find(c.Node)?.Classes.Add(c.Name!);
                break;
            case ChangeKind.RemoveClass:
                Find(c.Node)?.Classes.Remove(c.Name!);
                break;
            case ChangeKind.SetStyle:
                if (Find(c.Node) is { } s)
                {
                    s.Styles[c.Name!] = c.Value!;
                }

                break;
            case ChangeKind.RemoveStyle:
                Find(c.Node)?.Styles.Remove(c.Name!);
                break;
            case ChangeKind.SetProperty:
                if (Find(c.Node) is { } p)
                {
                    p.Props[c.Name!] = c.Value!;
                }

                break;
            case ChangeKind.SetText:
                if (Find(c.Node) is { } t)
                {
                    t.Text = c.Value!;
                }

                break;
        }
    }

    private void Detach(Node n)
    {
        if (n.Parent != 0 && Find(n.Parent) is { } old)
        {
            old.Kids.Remove(n.Id);
        }

        n.Parent = 0;
    }

    private void Forget(Node n)
    {
        foreach (int k in n.Kids)
        {
            if (Find(k) is { } kid)
            {
                Forget(kid);
            }
        }

        _nodes.Remove(n.Id);
        _sources.Remove(n.Id);
    }
}

/// <summary>
/// One in-place rebuild of a component's nodes. The new template creates its nodes in document order; each creation takes over an
/// unused node of the same kind from the old tree when there is one, so that focus, typed text and scroll positions stay. What is
/// left over is removed at the end, and the changes that position nodes are sent once, in the order that needs the fewest moves.
/// </summary>
internal sealed class ReuseSession
{
    private readonly UiContext _context;
    private readonly HotState _hot;
    private readonly List<int> _pool = [];
    private readonly HashSet<int> _adopted = [];
    private readonly List<int> _open = [];
    private readonly int _rootParent;
    private readonly int _endAnchor;
    private readonly List<int> _order = [];
    private readonly Dictionary<int, List<(int Child, int Before)>> _ops = [];
    private int _cursor;

    public ReuseSession(UiContext context, HotState hot, int rootParent, IEnumerable<int> oldTop, int endAnchor)
    {
        _context = context;
        _hot = hot;
        _rootParent = rootParent;
        _endAnchor = endAnchor;
        foreach (int top in oldTop)
        {
            Collect(top);
        }
    }

    private void Collect(int id)
    {
        if (_hot.Find(id) is not { } n)
        {
            return;
        }

        _pool.Add(id);
        foreach (int k in n.Kids)
        {
            Collect(k);
        }
    }

    /// <summary>Takes over an old node for a node the build is creating; 0 when none fits and the caller should create one.</summary>
    public int TryAdopt(bool isText, string tag, string? ns, string text)
    {
        bool parentReused = _open.Count == 0 || _adopted.Contains(_open[^1]);
        int found = 0;
        if (parentReused)
        {
            for (int pass = 0; pass < 2 && found == 0; pass++)
            {
                int from = pass == 0 ? _cursor : 0;
                int to = pass == 0 ? _pool.Count : Math.Min(_cursor, _pool.Count);
                for (int i = from; i < to; i++)
                {
                    int id = _pool[i];
                    if (_adopted.Contains(id) || _hot.Find(id) is not { } n || n.IsText != isText || (!isText && (n.Tag != tag || n.Ns != ns)))
                    {
                        continue;
                    }

                    found = id;
                    _cursor = i + 1;
                    break;
                }
            }
        }

        if (found == 0)
        {
            return 0;
        }

        HotState.Node node = _hot.Find(found)!;
        node.Adopted = true;
        node.TouchedAttrs.Clear();
        node.TouchedClasses.Clear();
        node.TouchedStyles.Clear();
        _adopted.Add(found);
        _open.Add(found);
        if (isText && node.Text != text)
        {
            _context.RecordForSession(new Change(ChangeKind.SetText, found, Value: text));
        }

        return found;
    }

    /// <summary>Notes a node the build created itself, so its children know their parent was not reused.</summary>
    public void Opened(int id) => _open.Add(id);

    /// <summary>Takes an insert of a node into a reused (or the top-level) parent; its position is settled at the end.</summary>
    public bool TryDefer(int parent, int child, int before)
    {
        _open.Remove(child);
        if (!_adopted.Contains(parent) && parent != _rootParent)
        {
            return false;
        }

        if (!_ops.TryGetValue(parent, out List<(int, int)>? list))
        {
            _ops[parent] = list = [];
            _order.Add(parent);
        }

        list.Add((child, before));
        return true;
    }

    /// <summary>Clears what the new template did not touch on reused nodes, removes unused old nodes and sends the positions.</summary>
    public void Finish()
    {
        foreach (int id in _adopted)
        {
            HotState.Node n = _hot.Find(id)!;
            foreach (string name in n.Attrs.Keys.Where(k => k != "class" && !n.TouchedAttrs.Contains(k)).ToArray())
            {
                _context.RecordForSession(new Change(ChangeKind.RemoveAttribute, id, Name: name));
            }

            foreach (string cls in n.Classes.Where(k => !n.TouchedClasses.Contains(k)).ToArray())
            {
                _context.RecordForSession(new Change(ChangeKind.RemoveClass, id, Name: cls));
            }

            foreach (string prop in n.Styles.Keys.Where(k => !n.TouchedStyles.Contains(k)).ToArray())
            {
                _context.RecordForSession(new Change(ChangeKind.RemoveStyle, id, Name: prop));
            }
        }

        var desired = new Dictionary<int, List<int>>();
        var endAnchors = new Dictionary<int, int>();
        foreach (int parent in _order)
        {
            var list = new List<int>();
            int end = 0;
            foreach ((int child, int before) in _ops[parent])
            {
                int at = before == 0 ? -1 : list.IndexOf(before);
                if (before != 0 && at < 0)
                {
                    end = before;
                }

                if (at < 0)
                {
                    list.Add(child);
                }
                else
                {
                    list.Insert(at, child);
                }
            }

            desired[parent] = list;
            endAnchors[parent] = parent == _rootParent ? (end != 0 ? end : _endAnchor) : end;
        }

        // Nodes that change parent move first, so removing the unused old nodes cannot take a reused node with it.
        foreach (int parent in _order)
        {
            foreach (int child in desired[parent])
            {
                if (_hot.Find(child) is { } c && c.Parent != 0 && c.Parent != parent)
                {
                    _context.RecordForSession(new Change(ChangeKind.Move, parent, child, 0));
                }
            }
        }

        foreach (int id in _pool)
        {
            if (_adopted.Contains(id) || _hot.Find(id) is not { } n)
            {
                continue;
            }

            bool parentGone = n.Parent != 0 && _pool.Contains(n.Parent) && !_adopted.Contains(n.Parent);
            if (!parentGone)
            {
                _context.RecordForSession(new Change(ChangeKind.Remove, id));
            }
        }

        foreach (int parent in _order)
        {
            List<int> list = desired[parent];
            for (int i = list.Count - 1; i >= 0; i--)
            {
                int child = list[i];
                int anchor = i == list.Count - 1 ? endAnchors[parent] : list[i + 1];
                HotState.Node? c = _hot.Find(child);
                if (c is null)
                {
                    continue;
                }

                if (c.Parent == 0)
                {
                    _context.RecordForSession(new Change(ChangeKind.Insert, parent, child, anchor));
                }
                else if (_hot.NextSibling(parent, child) != anchor)
                {
                    _context.RecordForSession(new Change(ChangeKind.Move, parent, child, anchor));
                }
            }
        }

        foreach (int id in _adopted)
        {
            if (_hot.Find(id) is { } n)
            {
                n.Adopted = false;
            }
        }
    }
}
