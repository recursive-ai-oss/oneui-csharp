using System.Linq;

namespace OneUI.Components.Reference;

// Answers to IDocumentQueries. The reference document has no layout engine, so boxes are whatever a test says they are: SetBox gives
// an element a rectangle, BoxResolver computes one on demand (for a test that moves things around), and an element with neither has
// no box. That keeps placement tests exact, and independent of any engine's text metrics.
public sealed partial class ReferenceDocument
{
    private readonly Dictionary<int, DomRect> _boxes = [];
    private readonly Dictionary<int, ScrollMetrics> _scrolls = [];

    /// <summary>The viewport size <see cref="GetViewportSize"/> reports; 1024 by 768 until a test sets it. Assign it to model a window resize.</summary>
    public DomSize Viewport { get; set; } = new(1024, 768);

    /// <summary>
    /// Computes the box of an element that has no <see cref="SetBox(string, DomRect)"/> box, called each time it is asked. Null (the default) means such
    /// elements have no box. Use it when a test changes the document and expects boxes to follow.
    /// </summary>
    public Func<DomNode, DomRect?>? BoxResolver { get; set; }

    /// <summary>Gives the first match for a selector a border box, in viewport coordinates, that <see cref="GetBoundingClientRect"/> returns until it is set again or the element is removed.</summary>
    /// <param name="selector">The selector.</param>
    /// <param name="box">The box.</param>
    /// <exception cref="InvalidOperationException">Nothing matches.</exception>
    public void SetBox(string selector, DomRect box) => _boxes[Require(selector).Id] = box;

    /// <summary>Gives the first match for a selector scroll metrics, returned by <see cref="GetScrollMetrics"/>.</summary>
    /// <param name="selector">The selector.</param>
    /// <param name="metrics">The metrics.</param>
    /// <exception cref="InvalidOperationException">Nothing matches.</exception>
    public void SetScrollMetrics(string selector, ScrollMetrics metrics) => _scrolls[Require(selector).Id] = metrics;

    /// <inheritdoc />
    public DomSize GetViewportSize() => Viewport;

    /// <inheritdoc />
    public DomRect? GetBoundingClientRect(int node)
    {
        DomNode? n = Node(node);
        if (n is null || !n.IsElement || !IsAttached(n) || !IsDisplayed(n))
        {
            return null;
        }

        return _boxes.TryGetValue(node, out DomRect box) ? box : BoxResolver?.Invoke(n);
    }

    /// <inheritdoc />
    public ScrollMetrics? GetScrollMetrics(int node)
    {
        if (GetBoundingClientRect(node) is not { } box)
        {
            return null;
        }

        return _scrolls.TryGetValue(node, out ScrollMetrics m) ? m : new ScrollMetrics(0, 0, box.Width, box.Height, box.Width, box.Height);
    }

    /// <inheritdoc />
    public IReadOnlyList<int> GetTabbableNodes(int root) =>
        Node(root) is { IsElement: true } r && IsAttached(r) ? [.. TabOrder(r).Select(x => x.Id)] : [];

    /// <inheritdoc />
    public int GetActiveElement() => ActiveElement?.Id ?? 0;

    /// <inheritdoc />
    public bool Contains(int ancestor, int node)
    {
        if (Node(ancestor) is not { } a)
        {
            return false;
        }

        for (DomNode? n = Node(node); n is not null; n = n.Parent)
        {
            if (ReferenceEquals(n, a))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public bool IsInert(int node)
    {
        for (DomNode? n = Node(node); n is not null; n = n.Parent)
        {
            if (n.IsElement && n.GetAttribute("inert") is not null)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDisplayed(DomNode n)
    {
        for (DomNode? a = n; a is not null; a = a.Parent)
        {
            if (a.IsElement && (a.GetAttribute("hidden") is not null || a.Style.GetValueOrDefault("display") == "none"))
            {
                return false;
            }
        }

        return true;
    }
}
