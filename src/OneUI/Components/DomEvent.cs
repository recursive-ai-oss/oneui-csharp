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

    /// <summary>Stops the event from reaching listeners on ancestors.</summary>
    public void StopPropagation() => PropagationStopped = true;

    /// <summary>Cancels the event's default action.</summary>
    public void PreventDefault() => DefaultPrevented = true;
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

    /// <summary>Wheel movement in CSS pixels along x, for <c>wheel</c> events.</summary>
    public double DeltaX { get; init; }

    /// <summary>Wheel movement in CSS pixels along y, for <c>wheel</c> events.</summary>
    public double DeltaY { get; init; }

    /// <summary>The modifier keys held.</summary>
    public EventModifiers Modifiers { get; init; }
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

    /// <summary>The modifier keys held.</summary>
    public EventModifiers Modifiers { get; init; }
}

/// <summary>Payload of <c>input</c> and <c>change</c> on form controls: the control's current value and checked state.</summary>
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
            or "mouseover" or "mouseout" or "pointerdown" or "pointerup" or "pointermove" or "wheel" => typeof(MouseEvent),
        "keydown" or "keyup" => typeof(KeyboardEvent),
        "input" or "change" => typeof(InputEvent),
        "focus" or "blur" or "focusin" or "focusout" => typeof(FocusEvent),
        "submit" or "reset" or "scroll" or "load" or "error" or "toggle" or "select" => typeof(DomEvent),
        _ => null,
    };

    /// <summary>Whether an event of this type bubbles to ancestors' listeners (UI Events and HTML specifications).</summary>
    /// <param name="type">The DOM event type.</param>
    /// <returns><see langword="false"/> for <c>focus</c>, <c>blur</c>, <c>mouseenter</c>, <c>mouseleave</c>, <c>load</c> and <c>error</c>.</returns>
    public static bool Bubbles(string type) => type is not ("focus" or "blur" or "mouseenter" or "mouseleave" or "load" or "error" or "scroll");
}
