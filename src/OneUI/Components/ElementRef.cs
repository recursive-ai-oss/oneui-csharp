namespace OneUI.Components;

/// <summary>
/// A handle to one element of a component's template, bound by the <c>ref</c> attribute in markup
/// (<c>&lt;input ref="{Search}" /&gt;</c> with <c>ElementRef Search { get; } = new();</c>). It lets code ask the document to do
/// something to the element that state cannot express, such as moving keyboard focus there.
/// </summary>
/// <remarks>
/// A reference is unbound while its element does not exist: before the component is mounted and after it is removed. Use it from
/// <see cref="Component.OnMounted"/> or later, on the UI thread. An element inside a keyed list row binds the same reference once per
/// row; the one bound last is the current element, and removing an earlier row leaves it alone.
/// </remarks>
public sealed class ElementRef
{
    private UiContext? _context;
    private int _node;

    /// <summary>Creates an unbound reference.</summary>
    public ElementRef()
    {
    }

    /// <summary>The element's node id in the change sets, or 0 while the reference is unbound.</summary>
    public int Node => _node;

    /// <summary>Whether an element is bound.</summary>
    public bool IsBound => _node != 0;

    /// <summary>
    /// Asks the document to move keyboard focus to the element, as the DOM's <c>focus()</c> does: the request is part of the next
    /// commit, and does nothing if the element is not a focusable area (a control, a link with <c>href</c>, or an element with
    /// <c>tabindex</c>), is disabled or is hidden. Call on the UI thread.
    /// </summary>
    /// <exception cref="InvalidOperationException">The reference is not bound to an element.</exception>
    public void Focus()
    {
        if (_context is null || _node == 0)
        {
            throw new InvalidOperationException("The element reference is not bound; use it after the component is mounted (OnMounted) and while its element exists.");
        }

        _context.Focus(_node);
    }

    /// <summary>The element's border box in viewport coordinates; see <see cref="UiContext.GetBoundingClientRect(int)"/>. Commits pending changes first.</summary>
    /// <returns>The box, or <see langword="null"/> when the element has none (<c>display: none</c> or detached).</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the backend answers no queries.</exception>
    public DomRect? GetBoundingClientRect() => Bound().GetBoundingClientRect(_node);

    /// <summary>The element's scroll position and extent; see <see cref="UiContext.GetScrollMetrics(int)"/>.</summary>
    /// <returns>The metrics, or <see langword="null"/> when the element has no box.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the backend answers no queries.</exception>
    public ScrollMetrics? GetScrollMetrics() => Bound().GetScrollMetrics(_node);

    /// <summary>The elements inside this one that Tab reaches, in order; see <see cref="UiContext.GetTabbableNodes(int)"/>.</summary>
    /// <returns>The node ids.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the backend answers no queries.</exception>
    public IReadOnlyList<int> GetTabbableNodes() => Bound().GetTabbableNodes(_node);

    /// <summary>Moves focus to the first element inside this one that Tab reaches; see <see cref="UiContext.FocusFirstTabbable(int)"/>.</summary>
    /// <returns>Whether there was one.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the backend answers no queries.</exception>
    public bool FocusFirstTabbable() => Bound().FocusFirstTabbable(_node);

    /// <summary>Whether a node is this element or inside it; see <see cref="UiContext.Contains(int, int)"/>.</summary>
    /// <param name="node">The node id.</param>
    /// <returns>True when it is.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the backend answers no queries.</exception>
    public bool Contains(int node) => Bound().Contains(_node, node);

    /// <summary>Whether the element or an ancestor is <c>inert</c>; see <see cref="UiContext.IsInert(int)"/>.</summary>
    /// <returns>True when inert.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the backend answers no queries.</exception>
    public bool IsInert() => Bound().IsInert(_node);

    private UiContext Bound() =>
        _context is null || _node == 0
            ? throw new InvalidOperationException("The element reference is not bound; use it after the component is mounted (OnMounted) and while its element exists.")
            : _context;

    internal void Bind(UiContext context, int node)
    {
        _context = context;
        _node = node;
    }

    internal void Unbind(int node)
    {
        if (_node == node)
        {
            _node = 0;
            _context = null;
        }
    }
}
