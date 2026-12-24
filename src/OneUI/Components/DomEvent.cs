namespace OneUI.Components;

/// <summary>
/// A DOM event delivered from a backend: the event type, the node it was dispatched at and the payload of its kind. Backends build
/// the subclass that matches the event type (see <see cref="DomEvents.PayloadOf"/>); handlers declared in markup take that type.
/// </summary>
public class DomEvent
{
    /// <summary>Creates an event.</summary>
    /// <param name="type">The DOM event type, such as <c>"click"</c>.</param>
    public DomEvent(string type)
    {
        ArgumentNullException.ThrowIfNull(type);
        Type = type;
    }

    /// <summary>The DOM event type, such as <c>"click"</c>.</summary>
    public string Type { get; }

    /// <summary>The id of the node the event was dispatched at; set by the backend.</summary>
    public int Target { get; init; }

    /// <summary>The id of the node whose listener is running now; set while the event bubbles.</summary>
    public int CurrentTarget { get; internal set; }

    /// <summary>Whether a handler asked to stop the event from reaching ancestors' listeners (DOM <c>stopPropagation</c>).</summary>
    public bool PropagationStopped { get; private set; }

    /// <summary>Whether a handler asked to cancel the default action (DOM <c>preventDefault</c>); the backend reads it after dispatch.</summary>
    public bool DefaultPrevented { get; private set; }

    // Set when dispatch replaced a backend's older, narrower payload with the class the type now carries: the flags set on the
    // replacement are passed back to the event the backend holds, and later nodes on the path get the same replacement.
    internal DomEvent? Source { get; set; }

    internal DomEvent? Upgraded { get; set; }

    /// <summary>Stops the event from reaching listeners on ancestors.</summary>
    public void StopPropagation()
    {
        PropagationStopped = true;
        Source?.StopPropagation();
    }

    /// <summary>Cancels the event's default action.</summary>
    public void PreventDefault()
    {
        DefaultPrevented = true;
        Source?.PreventDefault();
    }
}

/// <summary>Modifier keys held during a keyboard or mouse event.</summary>
[Flags]
public enum EventModifiers : byte
{
    /// <summary>No modifier.</summary>
    None = 0,

    /// <summary>Shift.</summary>
    Shift = 1,

    /// <summary>Control.</summary>
    Control = 2,

    /// <summary>Alt (Option on macOS).</summary>
    Alt = 4,

    /// <summary>Meta (Windows key, Command on macOS).</summary>
    Meta = 8,
}

/// <summary>Payload of pointer-button and wheel events (<c>click</c>, <c>mousedown</c>, <c>wheel</c> and the like), after the UI Events specification's MouseEvent.</summary>
public class MouseEvent : DomEvent
{
    /// <summary>Creates a mouse event.</summary>
    /// <param name="type">The DOM event type.</param>
    public MouseEvent(string type)
        : base(type)
    {
    }

    /// <summary>The button that changed state: 0 main, 1 auxiliary, 2 secondary.</summary>
    public int Button { get; init; }

    /// <summary>Horizontal position in CSS pixels, relative to the viewport.</summary>
    public double ClientX { get; init; }

    /// <summary>Vertical position in CSS pixels, relative to the viewport.</summary>
    public double ClientY { get; init; }

    /// <summary>Horizontal position in CSS pixels, relative to the page (the viewport plus the document's scroll offset).</summary>
    public double PageX { get; init; }

    /// <summary>Vertical position in CSS pixels, relative to the page.</summary>
    public double PageY { get; init; }

    /// <summary>Horizontal position in CSS pixels, relative to the padding edge of the target element.</summary>
    public double OffsetX { get; init; }

    /// <summary>Vertical position in CSS pixels, relative to the padding edge of the target element.</summary>
    public double OffsetY { get; init; }

    /// <summary>Horizontal position in CSS pixels, relative to the screen.</summary>
    public double ScreenX { get; init; }

    /// <summary>Vertical position in CSS pixels, relative to the screen.</summary>
    public double ScreenY { get; init; }

    /// <summary>The buttons held after this event, as UI Events' <c>buttons</c> bitmask: 1 main, 2 secondary, 4 auxiliary, 8 back, 16 forward, 32 pen eraser.</summary>
    public int Buttons { get; init; }

    /// <summary>The click count for <c>click</c>, <c>dblclick</c>, <c>mousedown</c> and <c>mouseup</c> (1, 2, 3, ...), and 0 for events that carry none.</summary>
    public int Detail { get; init; }

    /// <summary>For <c>mouseover</c>, <c>mouseout</c>, <c>mouseenter</c>, <c>mouseleave</c> and their pointer forms, the node the pointer came from or went to, or 0.</summary>
    public int RelatedTarget { get; init; }

    /// <summary>Wheel movement along x, for <c>wheel</c> events, in the unit <see cref="WheelEvent.DeltaMode"/> names (CSS pixels unless it says otherwise).</summary>
    public double DeltaX { get; init; }

    /// <summary>Wheel movement along y, for <c>wheel</c> events, in the unit <see cref="WheelEvent.DeltaMode"/> names (CSS pixels unless it says otherwise).</summary>
    public double DeltaY { get; init; }

    /// <summary>The modifier keys held.</summary>
    public EventModifiers Modifiers { get; init; }

    /// <summary>Whether Shift was held.</summary>
    public bool ShiftKey => (Modifiers & EventModifiers.Shift) != 0;

    /// <summary>Whether Control was held.</summary>
    public bool CtrlKey => (Modifiers & EventModifiers.Control) != 0;

    /// <summary>Whether Alt (Option on macOS) was held.</summary>
    public bool AltKey => (Modifiers & EventModifiers.Alt) != 0;

    /// <summary>Whether Meta (Windows key, Command on macOS) was held.</summary>
    public bool MetaKey => (Modifiers & EventModifiers.Meta) != 0;
}

/// <summary>Payload of <c>keydown</c> and <c>keyup</c>, after the UI Events specification's KeyboardEvent.</summary>
public class KeyboardEvent : DomEvent
{
    /// <summary>Creates a keyboard event.</summary>
    /// <param name="type">The DOM event type.</param>
    public KeyboardEvent(string type)
        : base(type)
    {
    }

    /// <summary>The key value (<c>"a"</c>, <c>"Enter"</c>, <c>"ArrowDown"</c>).</summary>
    public string Key { get; init; } = "";

    /// <summary>The physical key code (<c>"KeyA"</c>, <c>"Enter"</c>).</summary>
    public string Code { get; init; } = "";

    /// <summary>Whether the key is auto-repeating.</summary>
    public bool Repeat { get; init; }

    /// <summary>Whether the key was pressed while an IME composition session was active (UI Events <c>isComposing</c>).</summary>
    public bool IsComposing { get; init; }

    /// <summary>Where on the keyboard the key is (UI Events <c>location</c>).</summary>
    public KeyLocation Location { get; init; }

    /// <summary>The modifier keys held.</summary>
    public EventModifiers Modifiers { get; init; }

    /// <summary>Whether Shift was held.</summary>
    public bool ShiftKey => (Modifiers & EventModifiers.Shift) != 0;

    /// <summary>Whether Control was held.</summary>
    public bool CtrlKey => (Modifiers & EventModifiers.Control) != 0;

    /// <summary>Whether Alt (Option on macOS) was held.</summary>
    public bool AltKey => (Modifiers & EventModifiers.Alt) != 0;

    /// <summary>Whether Meta (Windows key, Command on macOS) was held.</summary>
    public bool MetaKey => (Modifiers & EventModifiers.Meta) != 0;
}

/// <summary>Where a key sits on the keyboard: UI Events' <c>KeyboardEvent.location</c> constants.</summary>
public enum KeyLocation : byte
{
    /// <summary>The key has one place (<c>DOM_KEY_LOCATION_STANDARD</c>).</summary>
    Standard = 0,

    /// <summary>The left of two keys such as Shift (<c>DOM_KEY_LOCATION_LEFT</c>).</summary>
    Left = 1,

    /// <summary>The right of two keys such as Shift (<c>DOM_KEY_LOCATION_RIGHT</c>).</summary>
    Right = 2,

    /// <summary>The numeric keypad (<c>DOM_KEY_LOCATION_NUMPAD</c>).</summary>
    Numpad = 3,
}

/// <summary>
/// Payload of <c>input</c>, <c>change</c> and <c>beforeinput</c>: on form controls the control's current value and checked state, and, after
/// Input Events Level 2, what kind of edit it is. <c>beforeinput</c> is cancelable and comes before the edit; <c>input</c> after it.
/// </summary>
public class InputEvent : DomEvent
{
    /// <summary>Creates an input event.</summary>
    /// <param name="type">The DOM event type.</param>
    public InputEvent(string type)
        : base(type)
    {
    }

    /// <summary>The control's value after the change (empty for a checkbox).</summary>
    public string Value { get; init; } = "";

    /// <summary>The control's checked state after the change, for checkboxes and radio buttons.</summary>
    public bool Checked { get; init; }

    /// <summary>The kind of edit, as Input Events Level 2's <c>inputType</c> (<c>"insertText"</c>, <c>"insertFromPaste"</c>, <c>"deleteContentBackward"</c>, <c>"insertCompositionText"</c>, ...); empty when the backend does not say.</summary>
    public string InputType { get; init; } = "";

    /// <summary>The text inserted, or <see langword="null"/> when the edit inserts none (a deletion) or the data is in <see cref="DataTransfer"/>.</summary>
    public string? Data { get; init; }

    /// <summary>Whether the edit happens during an IME composition session.</summary>
    public bool IsComposing { get; init; }

    /// <summary>The data a paste or drop inserts, when the edit takes rich data (Input Events Level 2 <c>dataTransfer</c>); otherwise <see langword="null"/>.</summary>
    public DataTransfer? DataTransfer { get; init; }
}

/// <summary>Payload of <c>focus</c>, <c>blur</c>, <c>focusin</c> and <c>focusout</c>.</summary>
public class FocusEvent : DomEvent
{
    /// <summary>Creates a focus event.</summary>
    /// <param name="type">The DOM event type.</param>
    public FocusEvent(string type)
        : base(type)
    {
    }

    /// <summary>The node losing or gaining focus on the other side, or 0.</summary>
    public int RelatedTarget { get; init; }
}

/// <summary>The DOM event types that markup may bind, and the payload class each carries.</summary>
public static class DomEvents
{
    /// <summary>The payload class for an event type, or <see langword="null"/> when the type is not one the component model knows.</summary>
    /// <param name="type">The DOM event type.</param>
    /// <returns>The payload type, for example <c>typeof(MouseEvent)</c> for <c>"click"</c>.</returns>
    public static Type? PayloadOf(string type) => type switch
    {
        "click" or "dblclick" or "auxclick" or "contextmenu" or "mousedown" or "mouseup" or "mousemove" or "mouseenter" or "mouseleave"
            or "mouseover" or "mouseout" => typeof(MouseEvent),
        "pointerdown" or "pointerup" or "pointermove" or "pointerover" or "pointerout" or "pointerenter" or "pointerleave" or "pointercancel"
            or "gotpointercapture" or "lostpointercapture" => typeof(PointerEvent),
        "wheel" => typeof(WheelEvent),
        "keydown" or "keyup" or "keypress" => typeof(KeyboardEvent),
        "input" or "change" or "beforeinput" => typeof(InputEvent),
        "compositionstart" or "compositionupdate" or "compositionend" => typeof(CompositionEvent),
        "copy" or "cut" or "paste" => typeof(ClipboardEvent),
        "drag" or "dragstart" or "dragend" or "dragenter" or "dragleave" or "dragover" or "drop" => typeof(DragEvent),
        "touchstart" or "touchmove" or "touchend" or "touchcancel" => typeof(TouchEvent),
        "focus" or "blur" or "focusin" or "focusout" => typeof(FocusEvent),
        "submit" or "reset" or "scroll" or "load" or "error" or "toggle" or "select" or "selectstart" or "selectionchange" => typeof(DomEvent),
        "cancel" or "close" or "beforetoggle" or "slotchange" or "cuechange" or "formdata" or "invalid" or "contextlost" or "contextrestored" or "scrollend" or "beforematch"
            or "enterpictureinpicture" or "leavepictureinpicture" => typeof(DomEvent),
        "suspend" or "command" or "animationstart" or "animationend" or "animationiteration" or "animationcancel" or "transitionrun" or "transitionstart"
            or "transitionend" or "transitioncancel" => typeof(DomEvent),
        "resize" => typeof(ResizeEvent),
        "visibilitychange" => typeof(VisibilityChangeEvent),
        "beforeprint" or "afterprint" or "online" or "offline" or "languagechange" or "pageshow" or "pagehide" or "fullscreenchange" or "fullscreenerror" => typeof(DomEvent),
        "loadstart" or "durationchange" or "loadedmetadata" or "loadeddata" or "progress" or "canplay" or "canplaythrough" or "play" or "playing" or "pause"
            or "waiting" or "seeking" or "seeked" or "timeupdate" or "volumechange" or "ratechange" or "ended" or "emptied" or "abort" or "stalled" => typeof(DomEvent),
        _ => null,
    };

    /// <summary>
    /// Replaces an event whose class is an older, narrower payload for its type with the class the type carries now: a plain <see cref="MouseEvent"/> for a
    /// pointer type becomes a <see cref="PointerEvent"/> (mouse, id 1, primary, pressure 0.5 while a button is down, 1 by 1 contact) and for <c>wheel</c> a
    /// <see cref="WheelEvent"/> in pixels. Backends written before those classes existed keep working; <c>PreventDefault</c> and <c>StopPropagation</c> on the
    /// replacement reach the original.
    /// </summary>
    internal static DomEvent Upgrade(DomEvent e)
    {
        if (e.Upgraded is { } done)
        {
            return done;
        }

        if (e.GetType() != typeof(MouseEvent))
        {
            return e;
        }

        var m = (MouseEvent)e;
        DomEvent? up = PayloadOf(e.Type) switch
        {
            Type t when t == typeof(PointerEvent) => new PointerEvent(e.Type)
            {
                Target = e.Target,
                Button = m.Button, Buttons = m.Buttons, Detail = m.Detail, ClientX = m.ClientX, ClientY = m.ClientY, PageX = m.PageX, PageY = m.PageY,
                OffsetX = m.OffsetX, OffsetY = m.OffsetY, ScreenX = m.ScreenX, ScreenY = m.ScreenY, RelatedTarget = m.RelatedTarget,
                DeltaX = m.DeltaX, DeltaY = m.DeltaY, Modifiers = m.Modifiers,
                Pressure = m.Buttons != 0 ? 0.5 : 0,
            },
            Type t when t == typeof(WheelEvent) => new WheelEvent(e.Type)
            {
                Target = e.Target,
                Button = m.Button, Buttons = m.Buttons, Detail = m.Detail, ClientX = m.ClientX, ClientY = m.ClientY, PageX = m.PageX, PageY = m.PageY,
                OffsetX = m.OffsetX, OffsetY = m.OffsetY, ScreenX = m.ScreenX, ScreenY = m.ScreenY, RelatedTarget = m.RelatedTarget,
                DeltaX = m.DeltaX, DeltaY = m.DeltaY, Modifiers = m.Modifiers, DeltaMode = WheelDeltaMode.Pixel,
            },
            _ => null,
        };
        if (up is null)
        {
            return e;
        }

        up.Source = e;
        if (e.DefaultPrevented)
        {
            up.PreventDefault();
        }

        e.Upgraded = up;
        return up;
    }

    /// <summary>Whether an event of this type is cancelable, so <see cref="DomEvent.PreventDefault"/> changes what the backend does next (UI Events, Pointer Events, Touch Events, Clipboard API, Input Events and HTML specifications). A backend ignores the flag on the others.</summary>
    /// <param name="type">The DOM event type.</param>
    /// <returns><see langword="true"/> for example for <c>click</c>, <c>keydown</c>, <c>beforeinput</c>, <c>compositionstart</c>, <c>paste</c>, <c>dragover</c>, <c>drop</c> and <c>touchstart</c>; <see langword="false"/> for <c>input</c>, <c>focus</c>, <c>pointerenter</c>, <c>pointercancel</c>, <c>dragend</c> and <c>selectionchange</c>.</returns>
    public static bool IsCancelable(string type) => type is
        "click" or "dblclick" or "auxclick" or "contextmenu" or "mousedown" or "mouseup" or "mousemove" or "mouseover" or "mouseout" or "wheel"
        or "pointerdown" or "pointerup" or "pointermove" or "pointerover" or "pointerout"
        or "keydown" or "keyup" or "keypress" or "beforeinput" or "copy" or "cut" or "paste"
        or "drag" or "dragstart" or "dragenter" or "dragover" or "drop"
        or "touchstart" or "touchmove" or "touchend" or "submit" or "reset" or "selectstart"
        or "cancel" or "beforetoggle" or "invalid" or "contextlost" or "compositionstart";

    /// <summary>Whether an event of this type bubbles to ancestors' listeners (UI Events and HTML specifications).</summary>
    /// <param name="type">The DOM event type.</param>
    /// <returns><see langword="false"/> for <c>focus</c>, <c>blur</c>, <c>mouseenter</c>, <c>mouseleave</c>, <c>pointerenter</c>, <c>pointerleave</c>, <c>selectionchange</c>, <c>load</c>, <c>error</c>, <c>scroll</c>, <c>cancel</c>, <c>close</c>, <c>toggle</c>, <c>beforetoggle</c>, <c>invalid</c>, <c>cuechange</c>, <c>scrollend</c>, <c>contextlost</c>, <c>contextrestored</c>, <c>resize</c>, <c>beforeprint</c>, <c>afterprint</c>, <c>online</c>, <c>offline</c>, <c>languagechange</c>, <c>pageshow</c>, <c>pagehide</c> and the media element events (<c>play</c>, <c>pause</c>, <c>timeupdate</c>, <c>ended</c> and the rest).</returns>
    public static bool Bubbles(string type) => type is not ("focus" or "blur" or "mouseenter" or "mouseleave" or "pointerenter" or "pointerleave" or "selectionchange" or "load" or "error" or "scroll" or "cancel" or "close" or "toggle" or "beforetoggle" or "invalid" or "cuechange" or "scrollend" or "contextlost" or "contextrestored"
        or "resize" or "beforeprint" or "afterprint" or "online" or "offline" or "languagechange" or "pageshow" or "pagehide"
        or "loadstart" or "progress" or "suspend" or "abort" or "emptied" or "stalled" or "loadedmetadata" or "loadeddata" or "canplay" or "canplaythrough"
        or "playing" or "waiting" or "seeking" or "seeked" or "ended" or "durationchange" or "timeupdate" or "play" or "pause" or "ratechange" or "volumechange");

    // Names only media elements give a meaning of their own; on any other element an event so named is some custom event.
    internal static bool IsMediaOnly(string type) => type is "loadstart" or "suspend" or "emptied" or "stalled" or "loadedmetadata" or "loadeddata"
        or "canplay" or "canplaythrough" or "playing" or "waiting" or "seeking" or "seeked" or "ended" or "durationchange" or "timeupdate" or "play"
        or "pause" or "ratechange" or "volumechange";
}
