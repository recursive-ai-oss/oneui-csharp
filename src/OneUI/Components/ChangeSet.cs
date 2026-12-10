namespace OneUI.Components;

/// <summary>The kind of one mutation in a <see cref="ChangeSet"/>. The meaning of <see cref="Change.Node"/>, <see cref="Change.Other"/>, <see cref="Change.Before"/>, <see cref="Change.Name"/> and <see cref="Change.Value"/> per kind is documented on each member.</summary>
public enum ChangeKind : byte
{
    /// <summary>Creates a detached element. <c>Node</c> = new id, <c>Name</c> = lower-case tag name.</summary>
    CreateElement,

    /// <summary>Creates a detached text node. <c>Node</c> = new id, <c>Value</c> = its data.</summary>
    CreateText,

    /// <summary>Inserts a detached node. <c>Node</c> = parent id, <c>Other</c> = child id, <c>Before</c> = the sibling to insert before, or 0 to append.</summary>
    Insert,

    /// <summary>Moves a node that is already in the tree (same identity, same listeners). Fields as <see cref="Insert"/>.</summary>
    Move,

    /// <summary>Detaches a node and destroys it with its whole subtree; the ids are never reused. <c>Node</c> = the subtree root.</summary>
    Remove,

    /// <summary>Sets an attribute. <c>Node</c>, <c>Name</c>, <c>Value</c>. Setting <c>class</c> replaces the whole class list.</summary>
    SetAttribute,

    /// <summary>Removes an attribute. <c>Node</c>, <c>Name</c>.</summary>
    RemoveAttribute,

    /// <summary>Replaces the data of a text node. <c>Node</c>, <c>Value</c>.</summary>
    SetText,

    /// <summary>Adds a class to the element's class list. <c>Node</c>, <c>Name</c> = the class.</summary>
    AddClass,

    /// <summary>Removes a class from the element's class list. <c>Node</c>, <c>Name</c> = the class.</summary>
    RemoveClass,

    /// <summary>Sets one inline style declaration. <c>Node</c>, <c>Name</c> = the CSS property (or a <c>--custom</c> property), <c>Value</c> = its value.</summary>
    SetStyle,

    /// <summary>Removes one inline style declaration. <c>Node</c>, <c>Name</c> = the CSS property.</summary>
    RemoveStyle,

    /// <summary>Sets a DOM property that is not an attribute (<c>value</c> and <c>checked</c> of form controls; <c>checked</c> carries <c>"true"</c> or <c>"false"</c>) and the properties of custom elements. <c>Node</c>, <c>Name</c>, <c>Value</c> (the text form); from protocol version 4 also <c>ValueKind</c> and <c>Number</c> type the value (null, string, boolean or number) for a backend that sets script properties.</summary>
    SetProperty,

    /// <summary>
    /// Starts delivering events of one type from a node. <c>Node</c>, <c>Name</c> = the DOM event type (<c>"click"</c>). From protocol version 5
    /// <c>Node</c> may also be <see cref="ChangeSetProtocol.WindowNode"/> or <see cref="ChangeSetProtocol.DocumentNode"/>: the backend adds the listener
    /// to the page's <c>window</c> or <c>document</c> and reports each event back through <see cref="UiContext.Dispatch"/> with that id.
    /// </summary>
    AddListener,

    /// <summary>Stops delivering events of one type from a node. <c>Node</c>, <c>Name</c> = the DOM event type. <c>Node</c> may be the window or document id as for <see cref="AddListener"/>.</summary>
    RemoveListener,

    /// <summary>Adds a style sheet that applies to the whole document. <c>Name</c> = a key that identifies it (the same key is added once), <c>Value</c> = the CSS text.</summary>
    AddStyleSheet,

    /// <summary>
    /// Creates a detached element in an XML namespace (protocol version 2). <c>Node</c> = new id, <c>Name</c> = the local name with its case kept
    /// (<c>linearGradient</c>), <c>Value</c> = the namespace URI (<see cref="ChangeSetProtocol.SvgNamespace"/> for inline SVG). A DOM
    /// backend calls <c>createElementNS(Value, Name)</c>. Attributes, classes, styles and listeners on it use the ordinary kinds, with
    /// attribute names exactly as given (<c>viewBox</c>, <c>stroke-width</c>).
    /// </summary>
    CreateElementNS,

    /// <summary>
    /// Moves keyboard focus to an element (protocol version 2), as the DOM's <c>element.focus()</c> does: if the element is not a
    /// focusable area, or is disabled or detached, nothing happens. <c>Node</c> = the element. The backend raises
    /// <c>blur</c>, <c>focusout</c>, <c>focus</c> and <c>focusin</c> and reports them back through <see cref="UiContext.Dispatch"/>.
    /// </summary>
    Focus,

    /// <summary>
    /// Scrolls the scroll containers above an element until it is in view (protocol version 3), as the DOM's
    /// <c>element.scrollIntoView({ block, inline, behavior })</c> does (CSSOM View, "scroll an element into view"). <c>Node</c> = the element,
    /// <c>Name</c> = the block alignment, <c>Value</c> = the inline alignment (each <c>"start"</c>, <c>"center"</c>, <c>"end"</c> or <c>"nearest"</c>),
    /// <c>Other</c> = the behavior (0 = <c>auto</c>, 1 = <c>instant</c>, 2 = <c>smooth</c>; see <see cref="ScrollBehavior"/>).
    /// The backend applies it against the layout as of the changes before it in the same set. Nothing happens when the element has no box.
    /// </summary>
    ScrollIntoView,

    /// <summary>
    /// Scrolls one element to a position (protocol version 3), as <c>element.scrollTo({ left, top, behavior })</c> does, and as assigning
    /// <c>scrollLeft</c> or <c>scrollTop</c> does. <c>Node</c> = the scroll container, <c>Name</c> = the left position and <c>Value</c> = the top position in CSS
    /// pixels as invariant-culture decimal text (<c>"120"</c>, <c>"0.5"</c>), either <see langword="null"/> to leave that axis where it is,
    /// <c>Other</c> = the behavior as for <see cref="ScrollIntoView"/>. A non-finite number counts as 0. The position is clamped to the scrollable range;
    /// an element that is not a scroll container, or has no box, is left alone.
    /// </summary>
    ScrollTo,

    /// <summary>
    /// Scrolls one element by an offset (protocol version 3), as <c>element.scrollBy({ left, top, behavior })</c> does. Fields as
    /// <see cref="ScrollTo"/>, except that <c>Name</c> and <c>Value</c> are the horizontal and vertical offsets added to the current position;
    /// <see langword="null"/> counts as 0.
    /// </summary>
    ScrollBy,

    /// <summary>
    /// Opens a <c>dialog</c> as a modal (protocol version 6), as <c>dialog.showModal()</c> does: sets <c>open</c>, makes the dialog the top
    /// layer's topmost modal element and the rest of the document inert. <c>Node</c> = the dialog. The producer has already checked the
    /// exceptions the HTML Standard lists, so a backend may assume a connected, closed dialog.
    /// </summary>
    ShowModal,

    /// <summary>Opens a <c>dialog</c> without making it modal (protocol version 6), as <c>dialog.show()</c> does. <c>Node</c> = the dialog.</summary>
    ShowDialog,

    /// <summary>
    /// Closes a <c>dialog</c> (protocol version 6), as <c>dialog.close(returnValue)</c> does: removes <c>open</c>, sets <c>returnValue</c> when
    /// given and raises <c>close</c>. <c>Node</c> = the dialog, <c>Value</c> = the return value, or <see langword="null"/> to leave it.
    /// </summary>
    CloseDialog,

    /// <summary>Shows a popover (protocol version 6), as <c>element.showPopover()</c> does; raises <c>beforetoggle</c> and <c>toggle</c>. <c>Node</c> = the element with the <c>popover</c> attribute.</summary>
    ShowPopover,

    /// <summary>Hides a popover (protocol version 6), as <c>element.hidePopover()</c> does; raises <c>beforetoggle</c> and <c>toggle</c>. <c>Node</c> = the element.</summary>
    HidePopover,

    /// <summary>
    /// Shows a popover that is hidden, or hides one that is showing (protocol version 6), as <c>element.togglePopover(force)</c> does.
    /// <c>Node</c> = the element, <c>Value</c> = <c>"true"</c> or <c>"false"</c> for <c>force</c>, or <see langword="null"/> for none.
    /// </summary>
    TogglePopover,

    /// <summary>Asks to show an element in fullscreen (protocol version 6), as <c>element.requestFullscreen()</c> does; success or failure comes back as a <c>fullscreenchange</c> or <c>fullscreenerror</c> event on the element. <c>Node</c> = the element.</summary>
    RequestFullscreen,

    /// <summary>Leaves fullscreen (protocol version 6), as <c>document.exitFullscreen()</c> does. <c>Node</c> = 0.</summary>
    ExitFullscreen,
}

/// <summary>
/// One mutation of the document. Plain data so a backend (the native DOM, a JavaScript bridge, a test document) can read it
/// without knowing anything else about the component model. Fields a kind does not use are 0 or <see langword="null"/>.
/// </summary>
/// <param name="Kind">What the change does.</param>
/// <param name="Node">The id of the node the change is about (the parent for <see cref="ChangeKind.Insert"/> and <see cref="ChangeKind.Move"/>).</param>
/// <param name="Other">The child id for <see cref="ChangeKind.Insert"/> and <see cref="ChangeKind.Move"/>.</param>
/// <param name="Before">The sibling id to insert before; 0 appends.</param>
/// <param name="Name">A tag, attribute, class, style property, DOM property or event type name, depending on <paramref name="Kind"/>.</param>
/// <param name="Value">An attribute, text, style or property value, or a style sheet's text. For <see cref="ChangeKind.SetProperty"/> it is always the text form of the value.</param>
public readonly record struct Change(ChangeKind Kind, int Node, int Other = 0, int Before = 0, string? Name = null, string? Value = null)
{
    /// <summary>For <see cref="ChangeKind.SetProperty"/> (protocol version 4), the type of the value; <see cref="PropertyKind.None"/> for every other kind and for producers that state none.</summary>
    public PropertyKind ValueKind { get; init; }

    /// <summary>For <see cref="ChangeKind.SetProperty"/> with <see cref="PropertyKind.Number"/> or <see cref="PropertyKind.Boolean"/>, the value as a double (1 or 0 for a boolean); 0 otherwise.</summary>
    public double Number { get; init; }
}

/// <summary>
/// The type of the value of a <see cref="ChangeKind.SetProperty"/> change (protocol version 4). A backend that sets script properties
/// uses it to pass a null, a string, a boolean or a number, where text alone would make <c>el.muted = "false"</c> true.
/// </summary>
public enum PropertyKind : byte
{
    /// <summary>The producer states no type (a producer older than version 4, and the form properties <c>value</c> and <c>checked</c>): treat <c>Value</c> as text, <see langword="null"/> meaning null.</summary>
    None,

    /// <summary>The property is set to null; <c>Value</c> is <see langword="null"/>.</summary>
    Null,

    /// <summary>The property is set to a string, <c>Value</c>. Enums arrive as this, by member name; so does a <see cref="char"/>.</summary>
    Text,

    /// <summary>The property is set to a boolean: <c>Number</c> is 1 or 0 and <c>Value</c> is <c>"true"</c> or <c>"false"</c>.</summary>
    Boolean,

    /// <summary>The property is set to a number: <c>Number</c> is its value as a double (every integer up to 2^53 exactly; <c>NaN</c> and infinities as such) and <c>Value</c> its invariant-culture text.</summary>
    Number,
}

/// <summary>
/// An ordered batch of changes that a backend applies as one atomic step: one commit per state-change batch. Ids in a change set
/// are integers allocated by the producer; <see cref="ChangeSetProtocol.RootNode"/> (1) is the container the backend owns and every
/// other node is created by a <see cref="ChangeKind.CreateElement"/> or <see cref="ChangeKind.CreateText"/> before it is used.
/// </summary>
public sealed class ChangeSet
{
    internal ChangeSet(long sequence, Change[] changes)
    {
        Sequence = sequence;
        Changes = changes;
        Version = LowestVersion(changes);
    }

    /// <summary>
    /// The lowest protocol version that can express every change in this set, not the highest version this library speaks
    /// (<see cref="ChangeSetProtocol.Version"/>): 6 when it opens or closes a dialog or a popover or goes fullscreen, else 5 when a listener is added to or removed from the window or the document, else 4 when a <see cref="ChangeKind.SetProperty"/> carries a <see cref="PropertyKind.Boolean"/>
    /// or <see cref="PropertyKind.Number"/> value, else 3 when the set scrolls, else 2 when it creates a namespaced element or moves focus, else 1.
    /// A backend that implements version N applies every set whose <c>Version</c> is N or lower, so an older backend keeps working
    /// with a newer library for as long as the app uses nothing newer, and refuses only the sets that need what it lacks.
    /// </summary>
    public int Version { get; }

    /// <summary>1 for the first commit of a context, then increasing by 1; a backend can detect a dropped commit.</summary>
    public long Sequence { get; }

    /// <summary>The changes in the order to apply them.</summary>
    public IReadOnlyList<Change> Changes { get; }

    // One pass over the batch when it is built. Text and null property values are version 3 text, which every host that sets
    // properties already read; only a typed boolean or number needs version 4.
    private static int LowestVersion(Change[] changes)
    {
        int version = 1;
        foreach (Change c in changes)
        {
            switch (c.Kind)
            {
                case ChangeKind.ShowModal or ChangeKind.ShowDialog or ChangeKind.CloseDialog or ChangeKind.ShowPopover or ChangeKind.HidePopover
                    or ChangeKind.TogglePopover or ChangeKind.RequestFullscreen or ChangeKind.ExitFullscreen:
                    return 6;
                case ChangeKind.AddListener or ChangeKind.RemoveListener when c.Node is ChangeSetProtocol.WindowNode or ChangeSetProtocol.DocumentNode:
                    version = Math.Max(version, 5);
                    break;
                case ChangeKind.SetProperty:
                    if (c.ValueKind is PropertyKind.Boolean or PropertyKind.Number)
                    {
                        version = Math.Max(version, 4);
                    }

                    break;
                case ChangeKind.ScrollIntoView or ChangeKind.ScrollTo or ChangeKind.ScrollBy:
                    version = Math.Max(version, 3);
                    break;
                case ChangeKind.CreateElementNS or ChangeKind.Focus:
                    version = Math.Max(version, 2);
                    break;
            }
        }

        return version;
    }
}

/// <summary>Constants of the change-set protocol that every backend shares.</summary>
public static class ChangeSetProtocol
{
    /// <summary>
    /// The protocol version, incremented when a <see cref="ChangeKind"/> is added, removed or changes meaning. Backends refuse a
    /// version they do not know. This is the highest version this library speaks; each <see cref="ChangeSet"/> names the lowest one it needs, in <see cref="ChangeSet.Version"/>. Version 1 is the first; version 2 adds <see cref="ChangeKind.CreateElementNS"/> and <see cref="ChangeKind.Focus"/>;
    /// version 3 adds <see cref="ChangeKind.ScrollIntoView"/>, <see cref="ChangeKind.ScrollTo"/> and <see cref="ChangeKind.ScrollBy"/>.
    /// Version 4 adds <see cref="Change.ValueKind"/> and <see cref="Change.Number"/> to <see cref="ChangeKind.SetProperty"/>.
    /// Version 5 lets <see cref="ChangeKind.AddListener"/> and <see cref="ChangeKind.RemoveListener"/> name <see cref="WindowNode"/> or <see cref="DocumentNode"/>.
    /// Version 6 adds <see cref="ChangeKind.ShowModal"/>, <see cref="ChangeKind.ShowDialog"/>, <see cref="ChangeKind.CloseDialog"/>, <see cref="ChangeKind.ShowPopover"/>,
    /// <see cref="ChangeKind.HidePopover"/>, <see cref="ChangeKind.TogglePopover"/>, <see cref="ChangeKind.RequestFullscreen"/> and <see cref="ChangeKind.ExitFullscreen"/>.
    /// Each version changes nothing else.
    /// </summary>
    public const int Version = 6;

    /// <summary>The XML namespace of SVG elements, carried by <see cref="ChangeKind.CreateElementNS"/>.</summary>
    public const string SvgNamespace = "http://www.w3.org/2000/svg";

    /// <summary>The XML namespace of HTML elements, the one <see cref="ChangeKind.CreateElement"/> creates in.</summary>
    public const string HtmlNamespace = "http://www.w3.org/1999/xhtml";

    /// <summary>
    /// The id that stands for the page's <c>window</c> in <see cref="ChangeKind.AddListener"/>, <see cref="ChangeKind.RemoveListener"/> and
    /// <see cref="UiContext.Dispatch"/> (protocol version 5). Negative, so it never collides with an allocated node id.
    /// </summary>
    public const int WindowNode = -1;

    /// <summary>The id that stands for the page's <c>document</c> in the same places as <see cref="WindowNode"/> (protocol version 5).</summary>
    public const int DocumentNode = -2;

    /// <summary>The id of the container node the backend owns; top-level components are inserted into it.</summary>
    public const int RootNode = 1;
}

/// <summary>The consumer of commits: a document that applies them. Implemented by the reference document, and by the native and browser backends.</summary>
public interface IChangeSink
{
    /// <summary>
    /// Applies one commit. Called on the thread that runs the <see cref="UiContext"/> (the UI thread), never re-entrantly. May throw
    /// <see cref="ChangeSetException"/> for a change that names a node that does not exist; the producer does not retry.
    /// </summary>
    /// <param name="changes">The commit; valid only for the duration of the call unless the sink keeps the reference.</param>
    void Apply(ChangeSet changes);
}

/// <summary>Thrown by a sink for a change that cannot be applied (an unknown node id, an insert that would create a cycle).</summary>
public sealed class ChangeSetException : InvalidOperationException
{
    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">What was wrong.</param>
    public ChangeSetException(string message)
        : base(message)
    {
    }
}
