namespace OneUI.Components;

/// <summary>A rectangle in CSS pixels, the shape of the DOM's <c>DOMRect</c> (CSSOM View).</summary>
/// <param name="X">The left edge, relative to the viewport's top-left corner.</param>
/// <param name="Y">The top edge, relative to the viewport's top-left corner.</param>
/// <param name="Width">The width; not negative.</param>
/// <param name="Height">The height; not negative.</param>
public readonly record struct DomRect(double X, double Y, double Width, double Height)
{
    /// <summary>The left edge (<c>left</c>).</summary>
    public double Left => X;

    /// <summary>The top edge (<c>top</c>).</summary>
    public double Top => Y;

    /// <summary>The right edge (<c>right</c>).</summary>
    public double Right => X + Width;

    /// <summary>The bottom edge (<c>bottom</c>).</summary>
    public double Bottom => Y + Height;
}

/// <summary>A size in CSS pixels.</summary>
/// <param name="Width">The width; not negative.</param>
/// <param name="Height">The height; not negative.</param>
public readonly record struct DomSize(double Width, double Height);

/// <summary>
/// The scroll state of an element, with the DOM's names (CSSOM View): <c>scrollLeft</c>, <c>scrollTop</c>, <c>scrollWidth</c>,
/// <c>scrollHeight</c>, <c>clientWidth</c> and <c>clientHeight</c>, all in CSS pixels.
/// </summary>
/// <param name="ScrollLeft">How far the content is scrolled horizontally; not negative.</param>
/// <param name="ScrollTop">How far the content is scrolled vertically; not negative.</param>
/// <param name="ScrollWidth">The width of the scrollable content.</param>
/// <param name="ScrollHeight">The height of the scrollable content.</param>
/// <param name="ClientWidth">The width of the visible padding box, without scrollbars.</param>
/// <param name="ClientHeight">The height of the visible padding box, without scrollbars.</param>
public readonly record struct ScrollMetrics(double ScrollLeft, double ScrollTop, double ScrollWidth, double ScrollHeight, double ClientWidth, double ClientHeight);

/// <summary>
/// The synchronous questions a component can ask the document it is rendered into: where an element is, how big the viewport is, how
/// it is scrolled, and where focus can go. A sink (<see cref="IChangeSink"/>) that can answer implements this too; the
/// <see cref="UiContext"/> then exposes the answers (<see cref="UiContext.GetBoundingClientRect(int)"/> and the other members), after
/// committing every change recorded so far, so an answer always reflects the document the component has described.
/// </summary>
/// <remarks>
/// <para>
/// The change-set protocol is unchanged: queries do not travel through it. They are called on the UI thread, never during
/// <see cref="IChangeSink.Apply"/>, and a backend must answer from the document as of the last commit, laying out first if its
/// layout is stale (the DOM's forced synchronous layout). A node id that is unknown, removed or not an element gets the "none" answer
/// of each member and never an exception.
/// </para>
/// <para>Coordinates and sizes are CSS pixels; a backend that draws at a device scale converts.</para>
/// </remarks>
public interface IDocumentQueries
{
    /// <summary>The size of the viewport the root container is laid out in (<c>innerWidth</c> and <c>innerHeight</c>).</summary>
    /// <returns>The size.</returns>
    DomSize GetViewportSize();

    /// <summary>The border box of an element in viewport coordinates, as <c>getBoundingClientRect()</c> returns it: scrolled ancestors and transforms are applied.</summary>
    /// <param name="node">The element id.</param>
    /// <returns>The box, or <see langword="null"/> when the element has no box: it does not exist, is not attached, or is <c>display: none</c> (or has such an ancestor).</returns>
    DomRect? GetBoundingClientRect(int node);

    /// <summary>The scroll position and extent of an element.</summary>
    /// <param name="node">The element id.</param>
    /// <returns>The metrics, or <see langword="null"/> when the element has no box.</returns>
    ScrollMetrics? GetScrollMetrics(int node);

    /// <summary>
    /// The elements inside <paramref name="root"/> (not <paramref name="root"/> itself) that Tab reaches, in sequential focus navigation order
    /// (HTML Standard): positive <c>tabindex</c> values ascending, then <c>tabindex="0"</c> and natively focusable elements in tree order.
    /// Elements with a negative <c>tabindex</c>, disabled controls, <c>hidden</c> or <c>display: none</c> elements and anything inside an
    /// <c>inert</c> subtree are left out.
    /// </summary>
    /// <param name="root">The subtree's root element id.</param>
    /// <returns>The ids in order; empty when <paramref name="root"/> is unknown.</returns>
    IReadOnlyList<int> GetTabbableNodes(int root);

    /// <summary>The element that has keyboard focus (<c>document.activeElement</c>).</summary>
    /// <returns>The element id, or 0 when none has.</returns>
    int GetActiveElement();

    /// <summary>Whether <paramref name="node"/> is <paramref name="ancestor"/> or inside it (<c>Node.contains</c>).</summary>
    /// <param name="ancestor">The element id.</param>
    /// <param name="node">The node id.</param>
    /// <returns>True when it is; false when either is unknown.</returns>
    bool Contains(int ancestor, int node);

    /// <summary>Whether an element is inert: it or an ancestor has the <c>inert</c> attribute, so it cannot be focused or clicked (HTML Standard, inert subtrees).</summary>
    /// <param name="node">The element id.</param>
    /// <returns>True when inert; false when not, or unknown.</returns>
    bool IsInert(int node);

    /// <summary>
    /// The dialog, popover and fullscreen state of an element, which the producer reads before it records a command so it can throw the
    /// exceptions the HTML Standard lists instead of leaving them to the backend. The default answers <see langword="null"/> (unknown): the
    /// commands are then recorded unchecked and reading the state from an <see cref="ElementRef"/> throws.
    /// </summary>
    /// <param name="node">The element id.</param>
    /// <returns>The state, or <see langword="null"/> when the node does not exist or the backend does not track it.</returns>
    ElementState? GetElementState(int node) => null;
}

/// <summary>What a backend knows about an element's dialog, popover and fullscreen state (HTML Standard: the <c>dialog</c> element, the Popover API, Fullscreen API).</summary>
/// <param name="Connected">Whether the element is in the document.</param>
/// <param name="IsDialog">Whether the element is a <c>dialog</c>.</param>
/// <param name="DialogOpen">For a <c>dialog</c>, whether it has the <c>open</c> attribute.</param>
/// <param name="Modal">Whether the element was opened with <c>showModal()</c> and is still open (matches <c>:modal</c>).</param>
/// <param name="Popover">The value of the <c>popover</c> attribute: <c>"auto"</c>, <c>"manual"</c> or <c>"hint"</c>; <see langword="null"/> when the element is no popover.</param>
/// <param name="PopoverOpen">Whether the popover is showing (matches <c>:popover-open</c>).</param>
/// <param name="ReturnValue">For a <c>dialog</c>, its <c>returnValue</c>.</param>
/// <param name="Fullscreen">Whether the element is the document's fullscreen element.</param>
public readonly record struct ElementState(bool Connected, bool IsDialog = false, bool DialogOpen = false, bool Modal = false, string? Popover = null, bool PopoverOpen = false, string ReturnValue = "", bool Fullscreen = false);
