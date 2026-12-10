using System.IO;

namespace OneUI.Components;

/// <summary>The unit of a wheel event's deltas (UI Events <c>WheelEvent.deltaMode</c>).</summary>
public enum WheelDeltaMode : byte
{
    /// <summary>CSS pixels (<c>DOM_DELTA_PIXEL</c>).</summary>
    Pixel = 0,

    /// <summary>Lines of text (<c>DOM_DELTA_LINE</c>).</summary>
    Line = 1,

    /// <summary>Pages (<c>DOM_DELTA_PAGE</c>).</summary>
    Page = 2,
}

/// <summary>
/// Payload of <c>wheel</c>, after UI Events' WheelEvent. <see cref="MouseEvent.DeltaX"/> and <see cref="MouseEvent.DeltaY"/> are in the unit
/// <see cref="DeltaMode"/> names; <see cref="MouseEvent.Modifiers"/> says which modifier keys were held (Ctrl+wheel is how a page asks to zoom).
/// </summary>
public class WheelEvent : MouseEvent
{
    /// <summary>Creates a wheel event.</summary>
    /// <param name="type">The DOM event type, <c>"wheel"</c>.</param>
    public WheelEvent(string type)
        : base(type)
    {
    }

    /// <summary>Wheel movement along z; 0 for devices without a third axis.</summary>
    public double DeltaZ { get; init; }

    /// <summary>The unit of <see cref="MouseEvent.DeltaX"/>, <see cref="MouseEvent.DeltaY"/> and <see cref="DeltaZ"/>.</summary>
    public WheelDeltaMode DeltaMode { get; init; }
}

/// <summary>
/// Payload of the pointer events (<c>pointerdown</c>, <c>pointermove</c>, <c>pointerup</c>, <c>pointerover</c>, <c>pointerout</c>,
/// <c>pointerenter</c>, <c>pointerleave</c>, <c>pointercancel</c>, <c>gotpointercapture</c>, <c>lostpointercapture</c>), after Pointer Events
/// Level 3. The defaults describe a mouse.
/// </summary>
public class PointerEvent : MouseEvent
{
    /// <summary>Creates a pointer event.</summary>
    /// <param name="type">The DOM event type.</param>
    public PointerEvent(string type)
        : base(type)
    {
    }

    /// <summary>Identifies the pointer; stable while it stays in contact or in range. The mouse is 1.</summary>
    public int PointerId { get; init; } = 1;

    /// <summary>The device kind: <c>"mouse"</c>, <c>"pen"</c> or <c>"touch"</c>.</summary>
    public string PointerType { get; init; } = "mouse";

    /// <summary>Whether this is the primary pointer of its type.</summary>
    public bool IsPrimary { get; init; } = true;

    /// <summary>Contact width in CSS pixels (1 when the device reports none).</summary>
    public double Width { get; init; } = 1;

    /// <summary>Contact height in CSS pixels (1 when the device reports none).</summary>
    public double Height { get; init; } = 1;

    /// <summary>Normalized pressure, 0 to 1: 0.5 for a mouse button held and 0 otherwise, when the device has no pressure sensor.</summary>
    public double Pressure { get; init; }

    /// <summary>Normalized tangential (barrel) pressure, -1 to 1; 0 when unsupported.</summary>
    public double TangentialPressure { get; init; }

    /// <summary>The plane angle in degrees, -90 to 90, between the pen's plane with the screen's normal and the X axis; 0 when unsupported.</summary>
    public int TiltX { get; init; }

    /// <summary>The plane angle in degrees, -90 to 90, between the pen's plane with the screen's normal and the Y axis; 0 when unsupported.</summary>
    public int TiltY { get; init; }

    /// <summary>The pen's clockwise rotation around its own axis in degrees, 0 to 359; 0 when unsupported.</summary>
    public int Twist { get; init; }

    /// <summary>The pen's angle above the screen's plane in radians, 0 (flat) to pi/2 (upright); pi/2 when unsupported.</summary>
    public double AltitudeAngle { get; init; } = Math.PI / 2;

    /// <summary>The pen's azimuth in radians, 0 to 2*pi, 0 pointing at the positive X axis; 0 when unsupported.</summary>
    public double AzimuthAngle { get; init; }
}

/// <summary>Payload of <c>compositionstart</c>, <c>compositionupdate</c> and <c>compositionend</c>, after UI Events' CompositionEvent: an IME composition session.</summary>
public class CompositionEvent : DomEvent
{
    /// <summary>Creates a composition event.</summary>
    /// <param name="type">The DOM event type.</param>
    public CompositionEvent(string type)
        : base(type)
    {
    }

    /// <summary>The text being composed (<c>compositionstart</c> carries the selected text, or empty), or the text committed for <c>compositionend</c>.</summary>
    public string Data { get; init; } = "";
}

/// <summary>Payload of <c>copy</c>, <c>cut</c> and <c>paste</c>, after the Clipboard API and events specification. <c>PreventDefault</c> stops the default and lets the handler supply the data.</summary>
public class ClipboardEvent : DomEvent
{
    /// <summary>Creates a clipboard event.</summary>
    /// <param name="type">The DOM event type.</param>
    public ClipboardEvent(string type)
        : base(type)
    {
    }

    /// <summary>
    /// For <c>paste</c>, the clipboard's contents (read-only to the handler). For <c>copy</c> and <c>cut</c>, an empty transfer the handler may fill with
    /// <see cref="DataTransfer.SetData(string, string)"/> before calling <c>PreventDefault</c> to replace what is placed on the clipboard.
    /// </summary>
    public DataTransfer ClipboardData { get; init; } = new DataTransfer();
}

/// <summary>Payload of the drag and drop events (<c>dragstart</c>, <c>drag</c>, <c>dragenter</c>, <c>dragover</c>, <c>dragleave</c>, <c>drop</c>, <c>dragend</c>), after the HTML specification's drag-and-drop model.</summary>
public class DragEvent : MouseEvent
{
    /// <summary>Creates a drag event.</summary>
    /// <param name="type">The DOM event type.</param>
    public DragEvent(string type)
        : base(type)
    {
    }

    /// <summary>The data being dragged. The same object reaches every event of one drag, so a <c>dragover</c> handler sets <see cref="DataTransfer.DropEffect"/> on it, and a <c>dragstart</c> handler fills it.</summary>
    public DataTransfer DataTransfer { get; init; } = new DataTransfer();
}

/// <summary>One touch point of a <see cref="TouchEvent"/>, after Touch Events' Touch.</summary>
public sealed class TouchPoint
{
    /// <summary>Identifies the touch for as long as it is down.</summary>
    public int Identifier { get; init; }

    /// <summary>The id of the node the touch started on (it stays the target for the whole touch).</summary>
    public int Target { get; init; }

    /// <summary>Horizontal position in CSS pixels, relative to the viewport.</summary>
    public double ClientX { get; init; }

    /// <summary>Vertical position in CSS pixels, relative to the viewport.</summary>
    public double ClientY { get; init; }

    /// <summary>Horizontal position in CSS pixels, relative to the page.</summary>
    public double PageX { get; init; }

    /// <summary>Vertical position in CSS pixels, relative to the page.</summary>
    public double PageY { get; init; }

    /// <summary>Horizontal position in CSS pixels, relative to the screen.</summary>
    public double ScreenX { get; init; }

    /// <summary>Vertical position in CSS pixels, relative to the screen.</summary>
    public double ScreenY { get; init; }

    /// <summary>Horizontal radius of the contact ellipse in CSS pixels; 0 when unknown.</summary>
    public double RadiusX { get; init; }

    /// <summary>Vertical radius of the contact ellipse in CSS pixels; 0 when unknown.</summary>
    public double RadiusY { get; init; }

    /// <summary>Rotation of the contact ellipse in degrees, 0 to 90; 0 when unknown.</summary>
    public double RotationAngle { get; init; }

    /// <summary>Pressure, 0 to 1; 0 when the device reports none.</summary>
    public double Force { get; init; }
}

/// <summary>Payload of <c>touchstart</c>, <c>touchmove</c>, <c>touchend</c> and <c>touchcancel</c>, after the Touch Events specification.</summary>
public class TouchEvent : DomEvent
{
    private static readonly IReadOnlyList<TouchPoint> None = [];

    /// <summary>Creates a touch event.</summary>
    /// <param name="type">The DOM event type.</param>
    public TouchEvent(string type)
        : base(type)
    {
    }

    /// <summary>Every touch currently on the surface.</summary>
    public IReadOnlyList<TouchPoint> Touches { get; init; } = None;

    /// <summary>The touches currently on the surface whose first contact was on the target element.</summary>
    public IReadOnlyList<TouchPoint> TargetTouches { get; init; } = None;

    /// <summary>The touches that caused this event: the ones that went down, moved, or lifted.</summary>
    public IReadOnlyList<TouchPoint> ChangedTouches { get; init; } = None;

    /// <summary>The modifier keys held.</summary>
    public EventModifiers Modifiers { get; init; }
}

/// <summary>The drag operations of the HTML drag-and-drop model, used both for what a source allows (<see cref="DataTransfer.EffectAllowed"/>) and for what a drop does (<see cref="DataTransfer.DropEffect"/>, one value).</summary>
[Flags]
public enum DragEffects : byte
{
    /// <summary>No operation.</summary>
    None = 0,

    /// <summary>Copy.</summary>
    Copy = 1,

    /// <summary>Move.</summary>
    Move = 2,

    /// <summary>Link.</summary>
    Link = 4,

    /// <summary>All of them: the specification's <c>all</c> and the initial <c>uninitialized</c> value.</summary>
    All = Copy | Move | Link,
}

/// <summary>A file carried by a <see cref="DataTransfer"/>: its name, type and size, with its content opened on demand.</summary>
public sealed class DataTransferFile
{
    private readonly Func<Stream> _open;

    /// <summary>Creates a file entry.</summary>
    /// <param name="name">The file name, without a folder.</param>
    /// <param name="mimeType">The media type, or empty when unknown.</param>
    /// <param name="size">The size in bytes.</param>
    /// <param name="open">Opens a new readable stream over the content each time it is called.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/>, <paramref name="mimeType"/> or <paramref name="open"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> is negative.</exception>
    public DataTransferFile(string name, string mimeType, long size, Func<Stream> open)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(mimeType);
        ArgumentNullException.ThrowIfNull(open);
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        Name = name;
        MimeType = mimeType;
        Size = size;
        _open = open;
    }

    /// <summary>The file name, without a folder.</summary>
    public string Name { get; }

    /// <summary>The media type, or empty when unknown.</summary>
    public string MimeType { get; }

    /// <summary>The size in bytes.</summary>
    public long Size { get; }

    /// <summary>
    /// The path of the file on this machine, where the host has one: a file dropped from, or pasted out of, the desktop's file manager.
    /// <see langword="null"/> where the platform does not give a path (in a browser, a page is never told where a file lives) and for
    /// data a host synthesised. Set by the host that creates the entry; it is a hint, not proof the file still exists.
    /// </summary>
    public string? Path { get; init; }

    /// <summary>Opens the content. The caller disposes the stream; call on the UI thread.</summary>
    /// <returns>A new readable stream.</returns>
    public Stream Open() => _open();
}

/// <summary>
/// The data of a clipboard or drag operation, after the HTML specification's DataTransfer: values keyed by media type (<c>"text/plain"</c>,
/// <c>"text/html"</c>, <c>"text/uri-list"</c>, or an app's own), plus files. Use from the UI thread; not thread-safe.
/// </summary>
public sealed class DataTransfer
{
    private readonly List<(string Format, string Data)> _items = [];
    private readonly List<DataTransferFile> _files = [];

    /// <summary>Creates an empty transfer.</summary>
    public DataTransfer()
    {
    }

    /// <summary>The formats present, in the order they were added, followed by <c>"Files"</c> when there are files.</summary>
    public IReadOnlyList<string> Types
    {
        get
        {
            var list = new List<string>(_items.Count + 1);
            foreach ((string format, _) in _items)
            {
                list.Add(format);
            }

            if (_files.Count > 0)
            {
                list.Add("Files");
            }

            return list;
        }
    }

    /// <summary>The files carried, empty when none.</summary>
    public IReadOnlyList<DataTransferFile> Files => _files;

    /// <summary>What the source allows; a drop target's <see cref="DropEffect"/> must be one of these. Initially <see cref="DragEffects.All"/>.</summary>
    public DragEffects EffectAllowed { get; set; } = DragEffects.All;

    /// <summary>The operation the drop target chose, one of <see cref="DragEffects.None"/>, <see cref="DragEffects.Copy"/>, <see cref="DragEffects.Move"/> or <see cref="DragEffects.Link"/>; a <c>dragenter</c> or <c>dragover</c> handler sets it.</summary>
    public DragEffects DropEffect { get; set; }

    /// <summary>Gets the data of one format.</summary>
    /// <param name="format">The media type; <c>"text"</c> means <c>"text/plain"</c> and <c>"url"</c> means <c>"text/uri-list"</c>, and the match ignores case.</param>
    /// <returns>The data, or an empty string when the format is absent.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="format"/> is <see langword="null"/>.</exception>
    public string GetData(string format)
    {
        string f = Normalize(format);
        foreach ((string key, string data) in _items)
        {
            if (key == f)
            {
                return data;
            }
        }

        return "";
    }

    /// <summary>Sets the data of one format, replacing an earlier value of it.</summary>
    /// <param name="format">The media type; see <see cref="GetData(string)"/>.</param>
    /// <param name="data">The data.</param>
    /// <exception cref="ArgumentNullException"><paramref name="format"/> or <paramref name="data"/> is <see langword="null"/>.</exception>
    public void SetData(string format, string data)
    {
        ArgumentNullException.ThrowIfNull(data);
        string f = Normalize(format);
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i].Format == f)
            {
                _items[i] = (f, data);
                return;
            }
        }

        _items.Add((f, data));
    }

    /// <summary>Removes one format, or every format when <paramref name="format"/> is <see langword="null"/>; files stay.</summary>
    /// <param name="format">The media type, or <see langword="null"/> for all.</param>
    public void ClearData(string? format = null)
    {
        if (format is null)
        {
            _items.Clear();
            return;
        }

        string f = Normalize(format);
        _items.RemoveAll(i => i.Format == f);
    }

    /// <summary>Adds a file; a backend does this when it builds the event.</summary>
    /// <param name="file">The file.</param>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is <see langword="null"/>.</exception>
    public void AddFile(DataTransferFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        _files.Add(file);
    }

    private static string Normalize(string format)
    {
        ArgumentNullException.ThrowIfNull(format);
        string f = format.ToLowerInvariant();
        return f switch
        {
            "text" => "text/plain",
            "url" => "text/uri-list",
            _ => f,
        };
    }
}

/// <summary>
/// Payload of the window's <c>resize</c> event (CSSOM View): the viewport's new size. Delivered to a <c>&lt;window on:resize&gt;</c> listener;
/// the host sends this class with <see cref="ChangeSetProtocol.WindowNode"/> as its node.
/// </summary>
public class ResizeEvent : DomEvent
{
    /// <summary>Creates a resize event.</summary>
    /// <param name="type">The DOM event type, <c>"resize"</c>.</param>
    public ResizeEvent(string type = "resize")
        : base(type)
    {
    }

    /// <summary>The viewport width in CSS pixels, as <c>window.innerWidth</c>.</summary>
    public double InnerWidth { get; init; }

    /// <summary>The viewport height in CSS pixels, as <c>window.innerHeight</c>.</summary>
    public double InnerHeight { get; init; }
}

/// <summary>
/// Payload of <c>visibilitychange</c> (Page Visibility): whether the page is now hidden (minimised, on another tab or workspace, or covered).
/// Delivered to a <c>&lt;document on:visibilitychange&gt;</c> or <c>&lt;window on:visibilitychange&gt;</c> listener.
/// </summary>
public class VisibilityChangeEvent : DomEvent
{
    /// <summary>Creates a visibility event.</summary>
    /// <param name="type">The DOM event type, <c>"visibilitychange"</c>.</param>
    public VisibilityChangeEvent(string type = "visibilitychange")
        : base(type)
    {
    }

    /// <summary>Whether <c>document.visibilityState</c> is now <c>"hidden"</c>.</summary>
    public bool Hidden { get; init; }
}
