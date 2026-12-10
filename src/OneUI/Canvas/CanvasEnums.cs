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
}
