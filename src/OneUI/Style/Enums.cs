namespace OneUI;

/// <summary>The <c>display</c> property. Every element is a flex container; there is no block or inline flow.</summary>
public enum DisplayMode
{
    /// <summary>A flex container (the default).</summary>
    Flex,
    /// <summary>Not rendered and takes no space.</summary>
    None,
}

/// <summary>The <c>position</c> property.</summary>
public enum PositionMode
{
    /// <summary>In flow; <c>left/top/right/bottom</c> shift the box after layout.</summary>
    Relative,
    /// <summary>Out of flow, placed against the padding box of its parent.</summary>
    Absolute,
    /// <summary>Out of flow, placed against the screen (the root's size).</summary>
    Fixed,
}

/// <summary>The <c>box-sizing</c> property. The default is border-box, unlike CSS.</summary>
public enum BoxSizing
{
    /// <summary><c>width</c> and <c>height</c> include padding and border.</summary>
    BorderBox,
    /// <summary><c>width</c> and <c>height</c> size the content box.</summary>
    ContentBox,
}

/// <summary>The <c>flex-direction</c> property.</summary>
public enum FlexDirection
{
    /// <summary>Left to right.</summary>
    Row,
    /// <summary>Right to left.</summary>
    RowReverse,
    /// <summary>Top to bottom.</summary>
    Column,
    /// <summary>Bottom to top.</summary>
    ColumnReverse,
}

/// <summary>The <c>flex-wrap</c> property.</summary>
public enum FlexWrap
{
    /// <summary>One line.</summary>
    NoWrap,
    /// <summary>Multiple lines, first line at the cross start.</summary>
    Wrap,
    /// <summary>Multiple lines, first line at the cross end.</summary>
    WrapReverse,
}

/// <summary>Values for <c>justify-content</c>, <c>align-items</c>, <c>align-self</c> and <c>align-content</c>. <c>flex-start</c> and <c>start</c> are the same here, as are <c>flex-end</c> and <c>end</c>.</summary>
public enum Align
{
    /// <summary>For <c>align-self</c>: use the parent's <c>align-items</c>. For <c>align-content</c>: <c>normal</c>, which stretches.</summary>
    Auto,
    /// <summary>Pack toward the start.</summary>
    Start,
    /// <summary>Pack toward the end.</summary>
    End,
    /// <summary>Center.</summary>
    Center,
    /// <summary>Fill the cross axis (items without a cross size).</summary>
    Stretch,
    /// <summary>Align on text baselines. Baselines are not computed yet; this behaves as <see cref="Start"/>.</summary>
    Baseline,
    /// <summary>First and last at the edges, equal space between.</summary>
    SpaceBetween,
    /// <summary>Equal space around each item (half at the edges).</summary>
    SpaceAround,
    /// <summary>Equal space between and at the edges.</summary>
    SpaceEvenly,
}

/// <summary>The <c>overflow</c> property.</summary>
public enum OverflowMode
{
    /// <summary>Content spills out unclipped.</summary>
    Visible,
    /// <summary>Content is clipped to the padding box.</summary>
    Hidden,
    /// <summary>Clipped and scrollable.</summary>
    Scroll,
    /// <summary>Clipped and scrollable (scroll bars are drawn by the component kit, not here).</summary>
    Auto,
}

/// <summary>The <c>visibility</c> property.</summary>
public enum VisibilityMode
{
    /// <summary>Drawn.</summary>
    Visible,
    /// <summary>Takes space but is not drawn and cannot be hit.</summary>
    Hidden,
}

/// <summary>The <c>pointer-events</c> property.</summary>
public enum PointerEvents
{
    /// <summary>The element can be the target of pointer input.</summary>
    Auto,
    /// <summary>Pointer input passes through the element (its children still receive it).</summary>
    None,
}

/// <summary>
/// The <c>cursor</c> property: the keywords of CSS Basic User Interface Module Level 4, section 5.1. The first five members keep the numbers they had
/// before the others were added.
/// </summary>
public enum CursorShape
{
    /// <summary><c>default</c>: The ordinary arrow.</summary>
    Default = 0,
    /// <summary><c>pointer</c>: A hand, over something clickable. Also written <c>hand</c> in a style; both parse to this member. (The CSS keyword's name, <c>Pointer</c>, is not used for the member because the analyzer rules reject an identifier that names a type.)</summary>
    Hand = 1,
    /// <summary><c>text</c>: A text insertion beam.</summary>
    Text = 2,
    /// <summary><c>grab</c>: An open hand, over something draggable.</summary>
    Grab = 3,
    /// <summary><c>not-allowed</c>: The action is not allowed.</summary>
    NotAllowed = 4,
    /// <summary><c>auto</c>: Chosen from the element: the text beam over editable text, the arrow elsewhere. Resolved by <see cref="UiTree.Cursor"/>, which never returns it.</summary>
    Auto = 5,
    /// <summary><c>none</c>: No cursor.</summary>
    None = 6,
    /// <summary><c>context-menu</c>: A context menu is available.</summary>
    ContextMenu = 7,
    /// <summary><c>help</c>: Help is available.</summary>
    Help = 8,
    /// <summary><c>progress</c>: Working in the background; the pointer stays usable.</summary>
    Progress = 9,
    /// <summary><c>wait</c>: Busy.</summary>
    Wait = 10,
    /// <summary><c>cell</c>: A cell or set of cells can be selected.</summary>
    Cell = 11,
    /// <summary><c>crosshair</c>: A crosshair.</summary>
    Crosshair = 12,
    /// <summary><c>vertical-text</c>: A text insertion beam for vertical text.</summary>
    VerticalText = 13,
    /// <summary><c>alias</c>: A shortcut or alias will be created.</summary>
    Alias = 14,
    /// <summary><c>copy</c>: Something will be copied.</summary>
    Copy = 15,
    /// <summary><c>move</c>: Something will be moved.</summary>
    Move = 16,
    /// <summary><c>no-drop</c>: The dragged item cannot be dropped here.</summary>
    NoDrop = 17,
    /// <summary><c>grabbing</c>: A closed hand, while dragging.</summary>
    Grabbing = 18,
    /// <summary><c>all-scroll</c>: Scrollable in every direction.</summary>
    AllScroll = 19,
    /// <summary><c>col-resize</c>: A column can be resized.</summary>
    ColResize = 20,
    /// <summary><c>row-resize</c>: A row can be resized.</summary>
    RowResize = 21,
    /// <summary><c>n-resize</c>: An edge moves north.</summary>
    NResize = 22,
    /// <summary><c>e-resize</c>: An edge moves east.</summary>
    EResize = 23,
    /// <summary><c>s-resize</c>: An edge moves south.</summary>
    SResize = 24,
    /// <summary><c>w-resize</c>: An edge moves west.</summary>
    WResize = 25,
    /// <summary><c>ne-resize</c>: A corner moves north-east.</summary>
    NeResize = 26,
    /// <summary><c>nw-resize</c>: A corner moves north-west.</summary>
    NwResize = 27,
    /// <summary><c>se-resize</c>: A corner moves south-east.</summary>
    SeResize = 28,
    /// <summary><c>sw-resize</c>: A corner moves south-west.</summary>
    SwResize = 29,
    /// <summary><c>ew-resize</c>: Resizes east-west.</summary>
    EwResize = 30,
    /// <summary><c>ns-resize</c>: Resizes north-south.</summary>
    NsResize = 31,
    /// <summary><c>nesw-resize</c>: Resizes along the north-east to south-west diagonal.</summary>
    NeswResize = 32,
    /// <summary><c>nwse-resize</c>: Resizes along the north-west to south-east diagonal.</summary>
    NwseResize = 33,
    /// <summary><c>zoom-in</c>: Zooms in.</summary>
    ZoomIn = 34,
    /// <summary><c>zoom-out</c>: Zooms out.</summary>
    ZoomOut = 35,
}

/// <summary>The <c>font-style</c> property.</summary>
public enum FontStyle
{
    /// <summary>Upright.</summary>
    Normal,
    /// <summary>Italic or oblique.</summary>
    Italic,
}

/// <summary>The <c>text-align</c> property (left to right text only for now).</summary>
public enum TextAlignment
{
    /// <summary>Line start.</summary>
    Start,
    /// <summary>Line end.</summary>
    End,
    /// <summary>Centered.</summary>
    Center,
}

/// <summary>The <c>white-space</c> property.</summary>
public enum WhiteSpace
{
    /// <summary>Wrap at break opportunities when the line is full.</summary>
    Normal,
    /// <summary>Never wrap.</summary>
    NoWrap,
    /// <summary>Never wrap, and break at newline characters.</summary>
    Pre,
}

/// <summary>The <c>image-rendering</c> property (CSS Images 3 §5.3): how an image is resampled when it is drawn at another size than its own pixels.</summary>
public enum ImageRendering
{
    /// <summary>Smooth (bilinear) filtering. The default.</summary>
    Auto,
    /// <summary>Nearest-neighbour: every source pixel becomes a sharp block, for pixel art and icons that must stay crisp at any UI scale. Inherited.</summary>
    Pixelated,
}

/// <summary>The <c>background-repeat</c> property (CSS Backgrounds 3 §3.3). The default is <c>no-repeat</c>, so a lone image is drawn once.</summary>
public enum BackgroundRepeat
{
    /// <summary>The image is drawn once.</summary>
    NoRepeat,
    /// <summary>Tiled across and down.</summary>
    Repeat,
    /// <summary>Tiled across only.</summary>
    RepeatX,
    /// <summary>Tiled down only.</summary>
    RepeatY,
}

/// <summary>The keyword forms of <c>background-size</c> (CSS Backgrounds 3 §3.9).</summary>
public enum BackgroundSizing
{
    /// <summary>The image is stretched to the whole box. This is the default and what an image element does.</summary>
    Fill,
    /// <summary>The image's natural size times the UI scale. <c>background-width</c> and <c>background-height</c> override it.</summary>
    Auto,
    /// <summary>Scaled, keeping its aspect ratio, to the smallest size that covers the box.</summary>
    Cover,
    /// <summary>Scaled, keeping its aspect ratio, to the largest size that fits inside the box.</summary>
    Contain,
}

/// <summary>Which axes of a background image repeat, as carried by a display list command.</summary>
[Flags]
public enum TileAxes
{
    /// <summary>Neither.</summary>
    None = 0,
    /// <summary>Across.</summary>
    X = 1,
    /// <summary>Down.</summary>
    Y = 2,
}
