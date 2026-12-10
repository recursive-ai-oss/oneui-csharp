namespace OneUI.Canvas;

/// <summary>How a canvas draw combines with what is already there (<c>globalCompositeOperation</c>, Compositing and Blending Level 1). The names are the specification's, in the same order as <see cref="CanvasNames.Of(CanvasCompositeOperation)"/>.</summary>
public enum CanvasCompositeOperation
{
    /// <summary><c>source-over</c>, the default.</summary>
    SourceOver,
    /// <summary><c>source-in</c>.</summary>
    SourceIn,
    /// <summary><c>source-out</c>.</summary>
    SourceOut,
    /// <summary><c>source-atop</c>.</summary>
    SourceAtop,
    /// <summary><c>destination-over</c>.</summary>
    DestinationOver,
    /// <summary><c>destination-in</c>.</summary>
    DestinationIn,
    /// <summary><c>destination-out</c>.</summary>
    DestinationOut,
    /// <summary><c>destination-atop</c>.</summary>
    DestinationAtop,
    /// <summary><c>lighter</c>.</summary>
    Lighter,
    /// <summary><c>copy</c>.</summary>
    Copy,
    /// <summary><c>xor</c>.</summary>
    Xor,
    /// <summary><c>multiply</c>.</summary>
    Multiply,
    /// <summary><c>screen</c>.</summary>
    Screen,
    /// <summary><c>overlay</c>.</summary>
    Overlay,
    /// <summary><c>darken</c>.</summary>
    Darken,
    /// <summary><c>lighten</c>.</summary>
    Lighten,
    /// <summary><c>color-dodge</c>.</summary>
    ColorDodge,
    /// <summary><c>color-burn</c>.</summary>
    ColorBurn,
    /// <summary><c>hard-light</c>.</summary>
    HardLight,
    /// <summary><c>soft-light</c>.</summary>
    SoftLight,
    /// <summary><c>difference</c>.</summary>
    Difference,
    /// <summary><c>exclusion</c>.</summary>
    Exclusion,
    /// <summary><c>hue</c>.</summary>
    Hue,
    /// <summary><c>saturation</c>.</summary>
    Saturation,
    /// <summary><c>color</c>.</summary>
    Color,
    /// <summary><c>luminosity</c>.</summary>
    Luminosity,
}

/// <summary>The end of an open line (<c>lineCap</c>).</summary>
public enum CanvasLineCap
{
    /// <summary>Flat at the end point.</summary>
    Butt,
    /// <summary>A half circle.</summary>
    Round,
    /// <summary>A half square.</summary>
    Square,
}

/// <summary>The corner between two line segments (<c>lineJoin</c>).</summary>
public enum CanvasLineJoin
{
    /// <summary>A circular arc.</summary>
    Round,
    /// <summary>A cut-off corner.</summary>
    Bevel,
    /// <summary>A pointed corner, limited by <c>miterLimit</c>.</summary>
    Miter,
}

/// <summary>Horizontal text alignment (<c>textAlign</c>).</summary>
public enum CanvasTextAlign
{
    /// <summary>The start edge for the text direction.</summary>
    Start,
    /// <summary>The end edge for the text direction.</summary>
    End,
    /// <summary>The left edge.</summary>
    Left,
    /// <summary>The right edge.</summary>
    Right,
    /// <summary>The middle.</summary>
    Center,
}

/// <summary>Vertical text alignment (<c>textBaseline</c>).</summary>
public enum CanvasTextBaseline
{
    /// <summary>The top of the em square.</summary>
    Top,
    /// <summary>The hanging baseline.</summary>
    Hanging,
    /// <summary>The middle of the em square.</summary>
    Middle,
    /// <summary>The alphabetic baseline.</summary>
    Alphabetic,
    /// <summary>The ideographic baseline.</summary>
    Ideographic,
    /// <summary>The bottom of the em square.</summary>
    Bottom,
}

/// <summary>Text direction (<c>direction</c>).</summary>
public enum CanvasDirection
{
    /// <summary>Taken from the canvas element, <c>inherit</c>. Left to right when the backend has no element to ask.</summary>
    Inherit,
    /// <summary>Left to right.</summary>
    Ltr,
    /// <summary>Right to left.</summary>
    Rtl,
}

/// <summary>How well scaled images are resampled (<c>imageSmoothingQuality</c>).</summary>
public enum CanvasSmoothingQuality
{
    /// <summary><c>low</c>, the default.</summary>
    Low,
    /// <summary><c>medium</c>.</summary>
    Medium,
    /// <summary><c>high</c>.</summary>
    High,
}

/// <summary>Which side of a path counts as inside (<c>fill</c>, <c>clip</c> and <c>isPointInPath</c>).</summary>
public enum CanvasFillRule
{
    /// <summary>The non-zero winding rule, the default.</summary>
    NonZero,
    /// <summary>The even-odd rule.</summary>
    EvenOdd,
}

/// <summary>How a pattern tiles (<c>createPattern</c>).</summary>
public enum CanvasRepetition
{
    /// <summary><c>repeat</c>, the default.</summary>
    Repeat,
    /// <summary><c>repeat-x</c>.</summary>
    RepeatX,
    /// <summary><c>repeat-y</c>.</summary>
    RepeatY,
    /// <summary><c>no-repeat</c>.</summary>
    NoRepeat,
}

/// <summary>Whether a font's kerning is applied (<c>fontKerning</c>).</summary>
public enum CanvasFontKerning
{
    /// <summary><c>auto</c>, the default: the engine decides.</summary>
    Auto,
    /// <summary><c>normal</c>: kerning is applied.</summary>
    Normal,
    /// <summary><c>none</c>: kerning is not applied.</summary>
    None,
}

/// <summary>The speed and legibility trade-off of text drawing (<c>textRendering</c>, CSS Text Level 3 <c>text-rendering</c>).</summary>
public enum CanvasTextRendering
{
    /// <summary><c>auto</c>, the default.</summary>
    Auto,
    /// <summary><c>optimizeSpeed</c>.</summary>
    OptimizeSpeed,
    /// <summary><c>optimizeLegibility</c>.</summary>
    OptimizeLegibility,
    /// <summary><c>geometricPrecision</c>.</summary>
    GeometricPrecision,
}

/// <summary>The width of the font face (<c>fontStretch</c>, the keywords of CSS Fonts Level 4 <c>font-stretch</c>). The numbers run from -4 (ultra-condensed) to 4 (ultra-expanded) around <c>Normal</c> = 0.</summary>
public enum CanvasFontStretch
{
    /// <summary><c>ultra-condensed</c>.</summary>
    UltraCondensed = -4,
    /// <summary><c>extra-condensed</c>.</summary>
    ExtraCondensed = -3,
    /// <summary><c>condensed</c>.</summary>
    Condensed = -2,
    /// <summary><c>semi-condensed</c>.</summary>
    SemiCondensed = -1,
    /// <summary><c>normal</c>, the default.</summary>
    Normal = 0,
    /// <summary><c>semi-expanded</c>.</summary>
    SemiExpanded = 1,
    /// <summary><c>expanded</c>.</summary>
    Expanded = 2,
    /// <summary><c>extra-expanded</c>.</summary>
    ExtraExpanded = 3,
    /// <summary><c>ultra-expanded</c>.</summary>
    UltraExpanded = 4,
}

/// <summary>Which capital-letter forms text uses (<c>fontVariantCaps</c>, CSS Fonts Level 4 <c>font-variant-caps</c>).</summary>
public enum CanvasFontVariantCaps
{
    /// <summary><c>normal</c>, the default.</summary>
    Normal,
    /// <summary><c>small-caps</c>.</summary>
    SmallCaps,
    /// <summary><c>all-small-caps</c>.</summary>
    AllSmallCaps,
    /// <summary><c>petite-caps</c>.</summary>
    PetiteCaps,
    /// <summary><c>all-petite-caps</c>.</summary>
    AllPetiteCaps,
    /// <summary><c>unicase</c>.</summary>
    Unicase,
    /// <summary><c>titling-caps</c>.</summary>
    TitlingCaps,
}

/// <summary>The colour space of a canvas bitmap (<c>PredefinedColorSpace</c>, HTML Standard §4.12.5.1).</summary>
public enum CanvasColorSpace
{
    /// <summary><c>srgb</c>, the default.</summary>
    Srgb,
    /// <summary><c>display-p3</c>.</summary>
    DisplayP3,
}

/// <summary>The specification's spellings of the canvas enumerations, as they appear in <see cref="CanvasCommand.Text"/>.</summary>
public static class CanvasNames
{
    private static readonly string[] Composite =
    [
        "source-over", "source-in", "source-out", "source-atop", "destination-over", "destination-in", "destination-out", "destination-atop",
        "lighter", "copy", "xor", "multiply", "screen", "overlay", "darken", "lighten", "color-dodge", "color-burn", "hard-light", "soft-light",
        "difference", "exclusion", "hue", "saturation", "color", "luminosity",
    ];

    /// <summary>The name of a compositing operation.</summary>
    /// <param name="value">The operation.</param>
    /// <returns>For instance <c>source-over</c>.</returns>
    public static string Of(CanvasCompositeOperation value) => Composite[(int)value];

    /// <summary>The name of a line cap.</summary>
    /// <param name="value">The cap.</param>
    /// <returns><c>butt</c>, <c>round</c> or <c>square</c>.</returns>
    public static string Of(CanvasLineCap value) => value switch { CanvasLineCap.Round => "round", CanvasLineCap.Square => "square", _ => "butt" };

    /// <summary>The name of a line join.</summary>
    /// <param name="value">The join.</param>
    /// <returns><c>round</c>, <c>bevel</c> or <c>miter</c>.</returns>
    public static string Of(CanvasLineJoin value) => value switch { CanvasLineJoin.Round => "round", CanvasLineJoin.Bevel => "bevel", _ => "miter" };

    /// <summary>The name of a text alignment.</summary>
    /// <param name="value">The alignment.</param>
    /// <returns>For instance <c>center</c>.</returns>
    public static string Of(CanvasTextAlign value) => value switch { CanvasTextAlign.End => "end", CanvasTextAlign.Left => "left", CanvasTextAlign.Right => "right", CanvasTextAlign.Center => "center", _ => "start" };

    /// <summary>The name of a text baseline.</summary>
    /// <param name="value">The baseline.</param>
    /// <returns>For instance <c>alphabetic</c>.</returns>
    public static string Of(CanvasTextBaseline value) => value switch
    {
        CanvasTextBaseline.Top => "top",
        CanvasTextBaseline.Hanging => "hanging",
        CanvasTextBaseline.Middle => "middle",
        CanvasTextBaseline.Ideographic => "ideographic",
        CanvasTextBaseline.Bottom => "bottom",
        _ => "alphabetic",
    };

    /// <summary>The name of a text direction.</summary>
    /// <param name="value">The direction.</param>
    /// <returns><c>ltr</c>, <c>rtl</c> or <c>inherit</c>.</returns>
    public static string Of(CanvasDirection value) => value switch { CanvasDirection.Ltr => "ltr", CanvasDirection.Rtl => "rtl", _ => "inherit" };

    /// <summary>The name of a smoothing quality.</summary>
    /// <param name="value">The quality.</param>
    /// <returns><c>low</c>, <c>medium</c> or <c>high</c>.</returns>
    public static string Of(CanvasSmoothingQuality value) => value switch { CanvasSmoothingQuality.Medium => "medium", CanvasSmoothingQuality.High => "high", _ => "low" };

    /// <summary>The name of a fill rule.</summary>
    /// <param name="value">The rule.</param>
    /// <returns><c>nonzero</c> or <c>evenodd</c>.</returns>
    public static string Of(CanvasFillRule value) => value == CanvasFillRule.EvenOdd ? "evenodd" : "nonzero";

    /// <summary>The name of a pattern repetition.</summary>
    /// <param name="value">The repetition.</param>
    /// <returns>For instance <c>repeat-x</c>.</returns>
    public static string Of(CanvasRepetition value) => value switch { CanvasRepetition.RepeatX => "repeat-x", CanvasRepetition.RepeatY => "repeat-y", CanvasRepetition.NoRepeat => "no-repeat", _ => "repeat" };

    /// <summary>The name of a font kerning mode.</summary>
    /// <param name="value">The mode.</param>
    /// <returns><c>auto</c>, <c>normal</c> or <c>none</c>.</returns>
    public static string Of(CanvasFontKerning value) => value switch { CanvasFontKerning.Normal => "normal", CanvasFontKerning.None => "none", _ => "auto" };

    /// <summary>The name of a text rendering mode.</summary>
    /// <param name="value">The mode.</param>
    /// <returns>For instance <c>optimizeLegibility</c>.</returns>
    public static string Of(CanvasTextRendering value) => value switch
    {
        CanvasTextRendering.OptimizeSpeed => "optimizeSpeed",
        CanvasTextRendering.OptimizeLegibility => "optimizeLegibility",
        CanvasTextRendering.GeometricPrecision => "geometricPrecision",
        _ => "auto",
    };

    /// <summary>The name of a font stretch.</summary>
    /// <param name="value">The stretch.</param>
    /// <returns>For instance <c>semi-condensed</c>.</returns>
    public static string Of(CanvasFontStretch value) => value switch
    {
        CanvasFontStretch.UltraCondensed => "ultra-condensed",
        CanvasFontStretch.ExtraCondensed => "extra-condensed",
        CanvasFontStretch.Condensed => "condensed",
        CanvasFontStretch.SemiCondensed => "semi-condensed",
        CanvasFontStretch.SemiExpanded => "semi-expanded",
        CanvasFontStretch.Expanded => "expanded",
        CanvasFontStretch.ExtraExpanded => "extra-expanded",
        CanvasFontStretch.UltraExpanded => "ultra-expanded",
        _ => "normal",
    };

    /// <summary>The name of a capitals variant.</summary>
    /// <param name="value">The variant.</param>
    /// <returns>For instance <c>all-small-caps</c>.</returns>
    public static string Of(CanvasFontVariantCaps value) => value switch
    {
        CanvasFontVariantCaps.SmallCaps => "small-caps",
        CanvasFontVariantCaps.AllSmallCaps => "all-small-caps",
        CanvasFontVariantCaps.PetiteCaps => "petite-caps",
        CanvasFontVariantCaps.AllPetiteCaps => "all-petite-caps",
        CanvasFontVariantCaps.Unicase => "unicase",
        CanvasFontVariantCaps.TitlingCaps => "titling-caps",
        _ => "normal",
    };

    /// <summary>The name of a colour space.</summary>
    /// <param name="value">The colour space.</param>
    /// <returns><c>srgb</c> or <c>display-p3</c>.</returns>
    public static string Of(CanvasColorSpace value) => value == CanvasColorSpace.DisplayP3 ? "display-p3" : "srgb";
}
