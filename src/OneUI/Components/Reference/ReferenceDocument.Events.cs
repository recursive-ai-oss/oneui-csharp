namespace OneUI.Components.Reference;

// Raising the pointer, wheel, clipboard, composition, drag and touch events for tests, with the default actions the HTML, Clipboard API and
// Input Events specifications attach to them. Every method returns what a handler could change, so a test can read DefaultPrevented.
public sealed partial class ReferenceDocument
{
    private static bool TakesText(DomNode n) => n.IsElement && (n.Tag == "textarea" || (n.Tag == "input" && n.GetAttribute("type")?.ToLowerInvariant() is null or "" or "text" or "search" or "url" or "tel" or "email" or "password"));

    /// <summary>Raises one pointer event (<c>pointerdown</c>, <c>pointermove</c>, <c>pointercancel</c>, ...) at the first match, bubbling when the type bubbles.</summary>
    /// <param name="selector">The selector.</param>
    /// <param name="type">The pointer event type.</param>
    /// <param name="pointerType"><c>"mouse"</c>, <c>"pen"</c> or <c>"touch"</c>.</param>
    /// <param name="pointerId">The pointer id.</param>
    /// <param name="buttons">The UI Events <c>buttons</c> bitmask.</param>
    /// <param name="pressure">Normalized pressure.</param>
    /// <param name="modifiers">The modifier keys held.</param>
    /// <returns>The event.</returns>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public PointerEvent RaisePointer(string selector, string type, string pointerType = "mouse", int pointerId = 1, int buttons = 0, double pressure = 0, EventModifiers modifiers = EventModifiers.None)
    {
        DomNode n = Require(selector);
        var e = new PointerEvent(type)
        {
            Target = n.Id,
            PointerType = pointerType,
            PointerId = pointerId,
            Buttons = buttons,
            Pressure = pressure,
            Modifiers = modifiers,
            IsPrimary = true,
            Detail = 0,
        };
        Run(() => Dispatch(n, e));
        return e;
    }

    /// <summary>Raises <c>wheel</c> at the first match.</summary>
    /// <param name="selector">The selector.</param>
    /// <param name="deltaY">Vertical movement in <paramref name="mode"/> units.</param>
    /// <param name="deltaX">Horizontal movement in <paramref name="mode"/> units.</param>
    /// <param name="mode">The unit of the deltas.</param>
    /// <param name="modifiers">The modifier keys held.</param>
    /// <returns>The event.</returns>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public WheelEvent Wheel(string selector, double deltaY, double deltaX = 0, WheelDeltaMode mode = WheelDeltaMode.Pixel, EventModifiers modifiers = EventModifiers.None)
    {
        DomNode n = Require(selector);
        var e = new WheelEvent("wheel") { Target = n.Id, DeltaY = deltaY, DeltaX = deltaX, DeltaMode = mode, Modifiers = modifiers };
        Run(() => Dispatch(n, e));
        return e;
    }

    /// <summary>
    /// Pastes into the first match: raises <c>paste</c> with <paramref name="text"/> (and <paramref name="html"/>) on <see cref="ClipboardEvent.ClipboardData"/>; unless a
    /// handler prevents it and the target takes text, sends <c>beforeinput</c> (<c>insertFromPaste</c>), appends the text to its value and sends <c>input</c>.
    /// </summary>
    /// <param name="selector">The selector.</param>
    /// <param name="text">The plain text on the clipboard.</param>
    /// <param name="html">The HTML on the clipboard, or <see langword="null"/>.</param>
    /// <returns>The <c>paste</c> event.</returns>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public ClipboardEvent Paste(string selector, string text, string? html = null)
    {
        DomNode n = Require(selector);
        var data = new DataTransfer();
        data.SetData("text/plain", text);
        if (html is not null)
        {
            data.SetData("text/html", html);
        }

        var e = new ClipboardEvent("paste") { Target = n.Id, ClipboardData = data };
        Run(() =>
        {
            Dispatch(n, e);
            if (e.DefaultPrevented || !TakesText(n) || IsDisabled(n))
            {
                return;
            }

            var before = new InputEvent("beforeinput") { Target = n.Id, InputType = "insertFromPaste", Data = text, Value = n.GetProperty("value") ?? "" };
            Dispatch(n, before);
            if (before.DefaultPrevented)
            {
                return;
            }

            string value = (n.GetProperty("value") ?? "") + text;
            n.SetProp("value", value);
            n.UserEdited = true;
            Dispatch(n, new InputEvent("input") { Target = n.Id, Value = value, InputType = "insertFromPaste", Data = text });
        });
        return e;
    }

    /// <summary>Raises <c>copy</c> at the first match. A handler fills <see cref="ClipboardEvent.ClipboardData"/> and prevents the default to replace the clipboard's contents.</summary>
    /// <param name="selector">The selector.</param>
    /// <returns>The event.</returns>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public ClipboardEvent Copy(string selector) => Clipboard(selector, "copy");

    /// <summary>Raises <c>cut</c> at the first match. See <see cref="Copy(string)"/>.</summary>
    /// <param name="selector">The selector.</param>
    /// <returns>The event.</returns>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public ClipboardEvent Cut(string selector) => Clipboard(selector, "cut");

    private ClipboardEvent Clipboard(string selector, string type)
    {
        DomNode n = Require(selector);
        var e = new ClipboardEvent(type) { Target = n.Id };
        Run(() => Dispatch(n, e));
        return e;
    }

    /// <summary>
    /// Types through an IME into a text control: <c>compositionstart</c>, then for each step <c>compositionupdate</c> and an <c>input</c> with
    /// <c>isComposing</c> set (value = the text so far), then <c>compositionend</c> with the committed text and a last <c>input</c>.
    /// </summary>
    /// <param name="selector">The selector.</param>
    /// <param name="steps">The composition string after each update.</param>
    /// <param name="committed">The text committed when the session ends.</param>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public void Compose(string selector, IEnumerable<string> steps, string committed)
    {
        DomNode n = Require(selector);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(committed);
        string baseValue = n.GetProperty("value") ?? "";
        Run(() =>
        {
            Dispatch(n, new CompositionEvent("compositionstart") { Target = n.Id });
            foreach (string step in steps)
            {
                Dispatch(n, new CompositionEvent("compositionupdate") { Target = n.Id, Data = step });
                var before = new InputEvent("beforeinput") { Target = n.Id, InputType = "insertCompositionText", Data = step, IsComposing = true, Value = baseValue };
                Dispatch(n, before);
                if (before.DefaultPrevented)
                {
                    continue;
                }

                n.SetProp("value", baseValue + step);
                n.UserEdited = true;
                Dispatch(n, new InputEvent("input") { Target = n.Id, Value = baseValue + step, InputType = "insertCompositionText", Data = step, IsComposing = true });
            }

            Dispatch(n, new CompositionEvent("compositionend") { Target = n.Id, Data = committed });
            n.SetProp("value", baseValue + committed);
            n.UserEdited = true;
            Dispatch(n, new InputEvent("input") { Target = n.Id, Value = baseValue + committed, InputType = "insertCompositionText", Data = committed });
        });
    }

    /// <summary>
    /// Drags from one element to another as the HTML drag-and-drop model does: <c>dragstart</c> on the source (the handler fills the data; prevented
    /// cancels the drag), <c>drag</c>, then <c>dragenter</c> and <c>dragover</c> on the target; when a handler prevents <c>dragover</c> the target accepts and
    /// <c>drop</c> follows (a drop effect still <see cref="DragEffects.None"/> becomes <see cref="DragEffects.Copy"/>, the specification's default for <c>all</c>),
    /// otherwise <c>dragleave</c>. <c>dragend</c> ends it on the source with the final <see cref="DataTransfer.DropEffect"/>.
    /// </summary>
    /// <param name="source">The selector of the element dragged.</param>
    /// <param name="target">The selector of the element dropped on.</param>
    /// <param name="data">The transfer to start with (files from outside the page go here), or <see langword="null"/> for an empty one.</param>
    /// <returns>The transfer, with the drop effect the drag ended with.</returns>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public DataTransfer Drag(string source, string target, DataTransfer? data = null)
    {
        DomNode from = Require(source);
        DomNode to = Require(target);
        DataTransfer dt = data ?? new DataTransfer();
        DragEvent Make(string type, DomNode at) => new(type) { Target = at.Id, DataTransfer = dt };
        Run(() =>
        {
            DragEvent start = Make("dragstart", from);
            Dispatch(from, start);
            if (start.DefaultPrevented)
            {
                return;
            }

            Dispatch(from, Make("drag", from));
            Dispatch(to, Make("dragenter", to));
            DragEvent over = Make("dragover", to);
            Dispatch(to, over);
            if (over.DefaultPrevented)
            {
                if (dt.DropEffect == DragEffects.None && dt.EffectAllowed != DragEffects.None)
                {
                    dt.DropEffect = (dt.EffectAllowed & DragEffects.Copy) != 0 ? DragEffects.Copy : (dt.EffectAllowed & DragEffects.Move) != 0 ? DragEffects.Move : DragEffects.Link;
                }

                Dispatch(to, Make("drop", to));
            }
            else
            {
                dt.DropEffect = DragEffects.None;
                Dispatch(to, Make("dragleave", to));
            }

            Dispatch(from, Make("dragend", from));
        });
        return dt;
    }

    /// <summary>Raises one touch event at the first match with one touch point at the given position.</summary>
    /// <param name="selector">The selector.</param>
    /// <param name="type"><c>touchstart</c>, <c>touchmove</c>, <c>touchend</c> or <c>touchcancel</c>.</param>
    /// <param name="x">Horizontal client position in CSS pixels.</param>
    /// <param name="y">Vertical client position in CSS pixels.</param>
    /// <param name="identifier">The touch's identifier.</param>
    /// <returns>The event.</returns>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public TouchEvent Touch(string selector, string type, double x = 0, double y = 0, int identifier = 0)
    {
        DomNode n = Require(selector);
        var point = new TouchPoint { Identifier = identifier, Target = n.Id, ClientX = x, ClientY = y, PageX = x, PageY = y, ScreenX = x, ScreenY = y };
        TouchPoint[] one = [point];
        bool lifted = type is "touchend" or "touchcancel";
        var e = new TouchEvent(type) { Target = n.Id, ChangedTouches = one, Touches = lifted ? [] : one, TargetTouches = lifted ? [] : one };
        Run(() => Dispatch(n, e));
        return e;
    }

    /// <summary>Raises <c>selectionchange</c> at the first match, as a text control does when its selection moves (Selection API).</summary>
    /// <param name="selector">The selector.</param>
    /// <returns>The event.</returns>
    /// <exception cref="InvalidOperationException">Nothing matches, or no context is attached.</exception>
    public DomEvent SelectionChange(string selector)
    {
        DomNode n = Require(selector);
        var e = new DomEvent("selectionchange") { Target = n.Id };
        Run(() => Dispatch(n, e));
        return e;
    }

    private readonly HashSet<string> _windowListens = [];
    private readonly HashSet<string> _documentListens = [];

    /// <summary>Whether a component listens for an event type on the window (a <c>&lt;window on:type&gt;</c> in its markup).</summary>
    /// <param name="type">The DOM event type.</param>
    /// <returns>Whether a listener is registered.</returns>
    public bool WindowListens(string type) => _windowListens.Contains(type);

    /// <summary>Whether a component listens for an event type on the document (a <c>&lt;document on:type&gt;</c> in its markup).</summary>
    /// <param name="type">The DOM event type.</param>
    /// <returns>Whether a listener is registered.</returns>
    public bool DocumentListens(string type) => _documentListens.Contains(type);

    /// <summary>
    /// Raises an event at the window, as the host does for <c>resize</c>, <c>beforeprint</c>, <c>afterprint</c>, <c>online</c>, <c>offline</c> and the like.
    /// Nothing runs when no component listens for its type.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <returns>The event, so the caller can read <see cref="DomEvent.DefaultPrevented"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="e"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">No context is attached.</exception>
    public DomEvent RaiseOnWindow(DomEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        UiContext ctx = Context ?? throw new InvalidOperationException("Set ReferenceDocument.Context to the UiContext before dispatching events.");
        if (_windowListens.Contains(e.Type))
        {
            ctx.Batch(() => ctx.Dispatch(ChangeSetProtocol.WindowNode, e));
        }

        return e;
    }

    /// <summary>
    /// Raises an event at the document, then, when its type bubbles and nothing stopped it, at the window, as the DOM does for <c>visibilitychange</c>.
    /// Nothing runs where no component listens.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <returns>The event, so the caller can read <see cref="DomEvent.DefaultPrevented"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="e"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">No context is attached.</exception>
    public DomEvent RaiseOnDocument(DomEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        UiContext ctx = Context ?? throw new InvalidOperationException("Set ReferenceDocument.Context to the UiContext before dispatching events.");
        ctx.Batch(() =>
        {
            if (_documentListens.Contains(e.Type))
            {
                ctx.Dispatch(ChangeSetProtocol.DocumentNode, e);
            }

            if (!e.PropagationStopped && DomEvents.Bubbles(e.Type) && _windowListens.Contains(e.Type))
            {
                ctx.Dispatch(ChangeSetProtocol.WindowNode, e);
            }
        });
        return e;
    }
}
