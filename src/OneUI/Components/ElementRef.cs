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

    /// <summary>Scrolls the containers above this element until it is in view; see <see cref="UiContext.ScrollIntoView(int, ScrollAlignment, ScrollAlignment, ScrollBehavior)"/>. The request is part of the next commit.</summary>
    /// <param name="block">Where the element ends up vertically.</param>
    /// <param name="inline">Where the element ends up horizontally.</param>
    /// <param name="behavior">How the scroll is animated.</param>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    public void ScrollIntoView(ScrollAlignment block = ScrollAlignment.Start, ScrollAlignment inline = ScrollAlignment.Nearest, ScrollBehavior behavior = ScrollBehavior.Auto) =>
        Bound().ScrollIntoView(_node, block, inline, behavior);

    /// <summary>Scrolls this element, a scroll container, to a position; see <see cref="UiContext.ScrollTo(int, double?, double?, ScrollBehavior)"/>.</summary>
    /// <param name="left">The horizontal position in CSS pixels, or <see langword="null"/> to leave it.</param>
    /// <param name="top">The vertical position in CSS pixels, or <see langword="null"/> to leave it.</param>
    /// <param name="behavior">How the scroll is animated.</param>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    public void ScrollTo(double? left, double? top, ScrollBehavior behavior = ScrollBehavior.Auto) => Bound().ScrollTo(_node, left, top, behavior);

    /// <summary>Scrolls this element, a scroll container, by an offset; see <see cref="UiContext.ScrollBy(int, double, double, ScrollBehavior)"/>.</summary>
    /// <param name="dx">The horizontal offset in CSS pixels.</param>
    /// <param name="dy">The vertical offset in CSS pixels.</param>
    /// <param name="behavior">How the scroll is animated.</param>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    public void ScrollBy(double dx, double dy, ScrollBehavior behavior = ScrollBehavior.Auto) => Bound().ScrollBy(_node, dx, dy, behavior);

    /// <summary>
    /// The DOM's <c>scrollTop</c>: how far this element is scrolled vertically (read commits pending changes and reads the backend, 0 when the element has no box).
    /// Assigning scrolls to that position, keeping the horizontal one.
    /// </summary>
    /// <exception cref="InvalidOperationException">The reference is not bound, or (on read) the backend answers no queries.</exception>
    public double ScrollTop
    {
        get => GetScrollMetrics()?.ScrollTop ?? 0;
        set => ScrollTo(null, value);
    }

    /// <summary>The DOM's <c>scrollLeft</c>; as <see cref="ScrollTop"/> for the horizontal axis.</summary>
    /// <exception cref="InvalidOperationException">The reference is not bound, or (on read) the backend answers no queries.</exception>
    public double ScrollLeft
    {
        get => GetScrollMetrics()?.ScrollLeft ?? 0;
        set => ScrollTo(value, null);
    }

    /// <summary>
    /// The 2D drawing context of the element, which must be a <c>canvas</c> (<c>getContext("2d")</c>). Every call returns the same object while
    /// the element exists. Drawing is committed with the batch it happens in, so a template can bind <c>width</c> and <c>height</c> and draw from
    /// <see cref="Component.OnMounted"/> or an event handler.
    /// </summary>
    /// <returns>The context.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the element is not a <c>canvas</c>.</exception>
    public OneUI.Canvas.CanvasContext2D GetContext2D() => Bound().GetCanvas2D(_node);

    /// <summary>
    /// <see cref="GetContext2D()"/> with the settings of <c>getContext("2d", settings)</c>: <c>alpha</c>, <c>colorSpace</c>, <c>willReadFrequently</c> and
    /// <c>desynchronized</c>. The first call fixes them; later calls return the same context and ignore theirs.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The context.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the element is not a <c>canvas</c>.</exception>
    public OneUI.Canvas.CanvasContext2D GetContext2D(OneUI.Canvas.CanvasContextSettings settings) => Bound().GetCanvas2D(_node, settings);

    /// <summary>The canvas's bitmap as a <c>data:</c> URL (<c>toDataURL</c>); see <see cref="OneUI.Canvas.CanvasContext2D.ToDataUrlAsync"/>.</summary>
    /// <param name="type">The MIME type, <c>image/png</c> by default.</param>
    /// <param name="quality">From 0 to 1 for <c>image/jpeg</c> and <c>image/webp</c>.</param>
    /// <returns>The URL.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the element is not a <c>canvas</c>.</exception>
    /// <exception cref="OneUI.Canvas.CanvasUnavailableException">The backend cannot encode canvases.</exception>
    public System.Threading.Tasks.Task<string> ToDataUrlAsync(string type = "image/png", double? quality = null) => GetContext2D().ToDataUrlAsync(type, quality);

    /// <summary>The canvas's bitmap as an encoded image (<c>toBlob</c>); see <see cref="OneUI.Canvas.CanvasContext2D.ToBlobAsync"/>.</summary>
    /// <param name="type">The MIME type, <c>image/png</c> by default.</param>
    /// <param name="quality">From 0 to 1 for <c>image/jpeg</c> and <c>image/webp</c>.</param>
    /// <returns>The image, or <see langword="null"/> for a bitmap with no pixels.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the element is not a <c>canvas</c>.</exception>
    /// <exception cref="OneUI.Canvas.CanvasUnavailableException">The backend cannot encode canvases.</exception>
    public System.Threading.Tasks.Task<OneUI.Canvas.CanvasBlob?> ToBlobAsync(string type = "image/png", double? quality = null) => GetContext2D().ToBlobAsync(type, quality);

    /// <summary>
    /// The media controls of the element, which must be an <c>audio</c> or <c>video</c> element: play, pause, seek, volume, rate, loop and fullscreen,
    /// with the state read back. The events (<c>on:timeupdate</c>, <c>on:ended</c>, ...) are declared in the template.
    /// </summary>
    /// <returns>The controls; the same state of the element on every call.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    public OneUI.Media.MediaElement Media => new(Bound(), _node);

    /// <summary>Opens the dialog as a modal, as <c>dialog.showModal()</c> does; see <see cref="UiContext.ShowModal(int)"/>. Part of the next commit. Does nothing when it is already open as a modal.</summary>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    /// <exception cref="DomException">The element is no dialog, is open but not modal, is not in the document, or is a showing popover.</exception>
    public void ShowModal() => Bound().ShowModal(_node);

    /// <summary>Opens the dialog without making it modal, as <c>dialog.show()</c> does; see <see cref="UiContext.ShowDialog(int)"/>.</summary>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    /// <exception cref="DomException">The element is no dialog, is open as a modal, or is a showing popover.</exception>
    public void Show() => Bound().ShowDialog(_node);

    /// <summary>Closes the dialog, as <c>dialog.close(returnValue)</c> does, raising <c>close</c>; see <see cref="UiContext.CloseDialog(int, string?)"/>. Does nothing when it is not open.</summary>
    /// <param name="returnValue">The new <see cref="ReturnValue"/>, or <see langword="null"/> to leave it.</param>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    /// <exception cref="DomException">The element is no dialog.</exception>
    public void Close(string? returnValue = null) => Bound().CloseDialog(_node, returnValue);

    /// <summary>
    /// The dialog's <c>returnValue</c>: what the last <see cref="Close(string?)"/> or form submission with <c>method="dialog"</c> set, empty at first.
    /// Reading commits pending changes; assigning is part of the next commit.
    /// </summary>
    /// <exception cref="InvalidOperationException">The reference is not bound, or (on read) the backend does not report element state.</exception>
    public string ReturnValue
    {
        get => (Bound().GetElementState(_node) ?? throw new InvalidOperationException("The element does not exist in the backend.")).ReturnValue;
        set => Bound().SetProperty(_node, "returnValue", value);
    }

    /// <summary>Whether the dialog is open (has the <c>open</c> attribute). Reading commits pending changes.</summary>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the backend does not report element state.</exception>
    public bool IsDialogOpen => (Bound().GetElementState(_node) ?? throw new InvalidOperationException("The element does not exist in the backend.")).DialogOpen;

    /// <summary>Whether the popover is showing (<c>:popover-open</c>). Reading commits pending changes.</summary>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the backend does not report element state.</exception>
    public bool IsPopoverOpen => (Bound().GetElementState(_node) ?? throw new InvalidOperationException("The element does not exist in the backend.")).PopoverOpen;

    /// <summary>Shows the popover, as <c>element.showPopover()</c> does; see <see cref="UiContext.ShowPopover(int)"/>. Does nothing when it is showing.</summary>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    /// <exception cref="DomException">The element has no <c>popover</c> attribute, is not in the document, or is an open dialog.</exception>
    public void ShowPopover() => Bound().ShowPopover(_node);

    /// <summary>Hides the popover, as <c>element.hidePopover()</c> does. Does nothing when it is not showing.</summary>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    /// <exception cref="DomException">The element has no <c>popover</c> attribute.</exception>
    public void HidePopover() => Bound().HidePopover(_node);

    /// <summary>Flips the popover, or forces it open or closed, as <c>element.togglePopover(force)</c> does; see <see cref="UiContext.TogglePopover(int, bool?)"/>.</summary>
    /// <param name="force"><see langword="true"/> to only show, <see langword="false"/> to only hide, <see langword="null"/> to flip.</param>
    /// <returns>Whether the popover is showing afterwards.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound, or the backend does not report element state.</exception>
    /// <exception cref="DomException">The element has no <c>popover</c> attribute, or has to be shown but is not in the document or is an open dialog.</exception>
    public bool TogglePopover(bool? force = null) => Bound().TogglePopover(_node, force);

    /// <summary>Asks to show the element in fullscreen, as <c>element.requestFullscreen()</c> does; <c>fullscreenchange</c> or <c>fullscreenerror</c> follows on the element.</summary>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    public void RequestFullscreen() => Bound().RequestFullscreen(_node);

    /// <summary>Leaves fullscreen, as <c>document.exitFullscreen()</c> does.</summary>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    public void ExitFullscreen() => Bound().ExitFullscreen();

    private UiContext Bound() =>
        _context is null || _node == 0
            ? throw new InvalidOperationException("The element reference is not bound; use it after the component is mounted (OnMounted) and while its element exists.")
            : _context;

    internal UiContext? Context => _context;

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
