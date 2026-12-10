using OneUI.Components;

namespace OneUI.Canvas;

/// <summary>Pixels as the canvas <c>ImageData</c> holds them: <see cref="Data"/> is <c>Width × Height × 4</c> bytes of non-premultiplied sRGB red, green, blue and alpha, row by row from the top-left.</summary>
public sealed class ImageData
{
    /// <summary>Creates a transparent black image.</summary>
    /// <param name="width">The width in pixels; greater than 0.</param>
    /// <param name="height">The height in pixels; greater than 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size is 0 or negative, or the pixel count does not fit in memory (<c>IndexSizeError</c> in the specification).</exception>
    public ImageData(int width, int height)
    {
        Check(width, height);
        Width = width;
        Height = height;
        Data = new byte[checked(width * height * 4)];
    }

    /// <summary>Wraps existing pixel bytes without copying them.</summary>
    /// <param name="data">RGBA bytes; the length must be a multiple of 4 and a whole number of rows.</param>
    /// <param name="width">The width in pixels; greater than 0.</param>
    /// <param name="height">The height in pixels, or 0 to derive it from the length.</param>
    /// <exception cref="ArgumentOutOfRangeException">The size is not positive, or does not match the data length.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
    public ImageData(byte[] data, int width, int height = 0)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (width <= 0 || data.Length == 0 || data.Length % 4 != 0 || (data.Length / 4) % width != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(data), "The data length must be a positive multiple of 4 × width.");
        }

        int rows = data.Length / 4 / width;
        if (height != 0 && height != rows)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "The height does not match the data length.");
        }

        Width = width;
        Height = rows;
        Data = data;
    }

    /// <summary>The width in pixels.</summary>
    public int Width { get; }

    /// <summary>The height in pixels.</summary>
    public int Height { get; }

    /// <summary>The RGBA bytes; writable, so code can edit pixels before <see cref="CanvasContext2D.PutImageData(ImageData, double, double)"/>.</summary>
    public byte[] Data { get; }

    internal ImageData Copy() => new((byte[])Data.Clone(), Width, Height);

    private static void Check(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(width <= 0 ? nameof(width) : nameof(height), "An image needs a width and a height greater than 0.");
        }

        if ((long)width * height * 4 > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "The image is too large.");
        }
    }
}

/// <summary>What <see cref="CanvasContext2D.DrawImage(CanvasImageSource, double, double)"/> and patterns draw from: a document element, a URL or pixels.</summary>
public sealed class CanvasImageSource
{
    private CanvasImageSource(CanvasImageSourceKind kind, int node, string? url, ImageData? data)
    {
        Kind = kind;
        Node = node;
        Url = url;
        Data = data;
    }

    /// <summary>What this source refers to.</summary>
    public CanvasImageSourceKind Kind { get; }

    /// <summary>For <see cref="CanvasImageSourceKind.Element"/>: the element's node id (an <c>img</c>, a <c>canvas</c> or a <c>video</c>); otherwise 0.</summary>
    public int Node { get; }

    /// <summary>For <see cref="CanvasImageSourceKind.Url"/>: the image address as written; the backend loads it. Otherwise <see langword="null"/>.</summary>
    public string? Url { get; }

    /// <summary>For <see cref="CanvasImageSourceKind.Pixels"/>: a private copy of the pixels; otherwise <see langword="null"/>.</summary>
    public ImageData? Data { get; }

    /// <summary>An element of the document, such as an <c>img</c> or another <c>canvas</c>, by its reference.</summary>
    /// <param name="element">A bound reference.</param>
    /// <returns>The source.</returns>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    public static CanvasImageSource FromElement(ElementRef element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.IsBound
            ? new CanvasImageSource(CanvasImageSourceKind.Element, element.Node, null, null)
            : throw new InvalidOperationException("The element reference is not bound; use it after the component is mounted and while its element exists.");
    }

    /// <summary>An element by node id.</summary>
    /// <param name="node">The element id; greater than 0.</param>
    /// <returns>The source.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="node"/> is 0 or negative.</exception>
    public static CanvasImageSource FromNode(int node) =>
        node > 0 ? new CanvasImageSource(CanvasImageSourceKind.Element, node, null, null) : throw new ArgumentOutOfRangeException(nameof(node));

    /// <summary>An image by address. Drawing waits for nothing: a backend that has not loaded it yet draws nothing, as a browser does for an image that is not complete.</summary>
    /// <param name="url">The address.</param>
    /// <returns>The source.</returns>
    /// <exception cref="ArgumentException"><paramref name="url"/> is empty.</exception>
    public static CanvasImageSource FromUrl(string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        return new CanvasImageSource(CanvasImageSourceKind.Url, 0, url, null);
    }

    /// <summary>Pixels; they are copied now, so later edits do not change what was drawn.</summary>
    /// <param name="data">The pixels.</param>
    /// <returns>The source.</returns>
    public static CanvasImageSource FromImageData(ImageData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new CanvasImageSource(CanvasImageSourceKind.Pixels, 0, null, data.Copy());
    }
}

/// <summary>The kind of a <see cref="CanvasImageSource"/>.</summary>
public enum CanvasImageSourceKind
{
    /// <summary>An element of the document, by node id.</summary>
    Element,
    /// <summary>An address the backend loads.</summary>
    Url,
    /// <summary>Pixels carried in the source.</summary>
    Pixels,
}

/// <summary>The kind of a <see cref="CanvasGradient"/>.</summary>
public enum CanvasGradientKind
{
    /// <summary><c>createLinearGradient</c>: <see cref="CanvasGradient.Parameters"/> = x0, y0, x1, y1.</summary>
    Linear,
    /// <summary><c>createRadialGradient</c>: x0, y0, r0, x1, y1, r1.</summary>
    Radial,
    /// <summary><c>createConicGradient</c>: start angle, x, y.</summary>
    Conic,
}

/// <summary>One colour of a gradient.</summary>
/// <param name="Offset">The position from 0 to 1.</param>
/// <param name="Color">A CSS colour.</param>
public readonly record struct CanvasColorStop(double Offset, string Color);

/// <summary>A gradient fill or stroke style, made with <see cref="CanvasContext2D"/>'s <c>Create…Gradient</c> methods.</summary>
public sealed class CanvasGradient
{
    private readonly List<CanvasColorStop> _stops = [];

    internal CanvasGradient(CanvasGradientKind kind, double[] parameters)
    {
        Kind = kind;
        Parameters = parameters;
    }

    /// <summary>Creates a linear gradient along a line (<c>createLinearGradient</c>).</summary>
    /// <param name="x0">Start x.</param>
    /// <param name="y0">Start y.</param>
    /// <param name="x1">End x.</param>
    /// <param name="y1">End y.</param>
    /// <returns>The gradient; add stops, then assign it to a style.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A number is not finite.</exception>
    public static CanvasGradient Linear(double x0, double y0, double x1, double y1) => new(CanvasGradientKind.Linear, Finite(x0, y0, x1, y1));

    /// <summary>Creates a radial gradient between two circles (<c>createRadialGradient</c>).</summary>
    /// <param name="x0">Start circle x.</param>
    /// <param name="y0">Start circle y.</param>
    /// <param name="r0">Start radius; not negative.</param>
    /// <param name="x1">End circle x.</param>
    /// <param name="y1">End circle y.</param>
    /// <param name="r1">End radius; not negative.</param>
    /// <returns>The gradient.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A number is not finite or a radius is negative.</exception>
    public static CanvasGradient Radial(double x0, double y0, double r0, double x1, double y1, double r1)
    {
        if (r0 < 0 || r1 < 0)
        {
            throw new ArgumentOutOfRangeException(r0 < 0 ? nameof(r0) : nameof(r1), "A radius cannot be negative.");
        }

        return new CanvasGradient(CanvasGradientKind.Radial, Finite(x0, y0, r0, x1, y1, r1));
    }

    /// <summary>Creates a conic gradient around a point (<c>createConicGradient</c>).</summary>
    /// <param name="startAngle">The angle in radians where the first stop sits.</param>
    /// <param name="x">Centre x.</param>
    /// <param name="y">Centre y.</param>
    /// <returns>The gradient.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A number is not finite.</exception>
    public static CanvasGradient Conic(double startAngle, double x, double y) => new(CanvasGradientKind.Conic, Finite(startAngle, x, y));

    private static double[] Finite(params double[] values)
    {
        foreach (double d in values)
        {
            if (!double.IsFinite(d))
            {
                throw new ArgumentOutOfRangeException(nameof(values), "Gradient numbers must be finite.");
            }
        }

        return values;
    }

    /// <summary>The shape of the gradient.</summary>
    public CanvasGradientKind Kind { get; }

    /// <summary>The numbers given at creation, in the order documented on <see cref="CanvasGradientKind"/>.</summary>
    public IReadOnlyList<double> Parameters { get; }

    /// <summary>The colour stops in the order they were added.</summary>
    public IReadOnlyList<CanvasColorStop> ColorStops => _stops;

    /// <summary>Adds a colour stop (<c>addColorStop</c>).</summary>
    /// <param name="offset">From 0 to 1.</param>
    /// <param name="color">A CSS colour; the backend ignores a stop whose colour it cannot parse.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="offset"/> is outside 0 to 1 or not a number (<c>IndexSizeError</c> in the specification).</exception>
    /// <remarks>A gradient is copied when it is assigned to <c>FillStyle</c> or <c>StrokeStyle</c>, so add every stop before assigning it.</remarks>
    public void AddColorStop(double offset, string color)
    {
        ArgumentNullException.ThrowIfNull(color);
        if (!(offset >= 0 && offset <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(offset), "A colour stop offset is from 0 to 1.");
        }

        _stops.Add(new CanvasColorStop(offset, color));
    }

    internal CanvasGradient Freeze()
    {
        var copy = new CanvasGradient(Kind, [.. ((double[])Parameters)]);
        copy._stops.AddRange(_stops);
        return copy;
    }
}

/// <summary>A repeating image used as a fill or stroke style (<c>createPattern</c>).</summary>
public sealed class CanvasPattern
{
    /// <summary>Creates a pattern from an image (<c>createPattern</c>).</summary>
    /// <param name="source">The image.</param>
    /// <param name="repetition">How it tiles.</param>
    public CanvasPattern(CanvasImageSource source, CanvasRepetition repetition = CanvasRepetition.Repeat)
    {
        ArgumentNullException.ThrowIfNull(source);
        Source = source;
        Repetition = repetition;
    }

    /// <summary>The image that tiles.</summary>
    public CanvasImageSource Source { get; }

    /// <summary>How it tiles.</summary>
    public CanvasRepetition Repetition { get; }

    /// <summary>The pattern's own transform (<c>setTransform</c>), applied to the tiling; identity by default.</summary>
    public CanvasMatrix Transform { get; private set; } = CanvasMatrix.Identity;

    /// <summary>Sets the pattern's transform. Like gradients, a pattern is copied when it is assigned as a style.</summary>
    /// <param name="matrix">The matrix.</param>
    public void SetTransform(CanvasMatrix matrix) => Transform = matrix;

    internal CanvasPattern Freeze() => new(Source, Repetition) { Transform = Transform };
}

/// <summary>A fill or stroke style: a CSS colour, a gradient or a pattern. A string converts implicitly, so <c>ctx.FillStyle = "#fff"</c> reads like the DOM.</summary>
public sealed class CanvasPaint
{
    private CanvasPaint(string? color, CanvasGradient? gradient, CanvasPattern? pattern)
    {
        Color = color;
        Gradient = gradient;
        Pattern = pattern;
    }

    /// <summary>The CSS colour, when this is a colour.</summary>
    public string? Color { get; }

    /// <summary>The gradient (a private copy), when this is a gradient.</summary>
    public CanvasGradient? Gradient { get; }

    /// <summary>The pattern (a private copy), when this is a pattern.</summary>
    public CanvasPattern? Pattern { get; }

    /// <summary>A colour in CSS syntax.</summary>
    /// <param name="color">The colour text, as written.</param>
    /// <returns>The paint.</returns>
    public static CanvasPaint FromColor(string color)
    {
        ArgumentNullException.ThrowIfNull(color);
        return new CanvasPaint(color, null, null);
    }

    /// <summary>A gradient, copied now.</summary>
    /// <param name="gradient">The gradient.</param>
    /// <returns>The paint.</returns>
    public static CanvasPaint FromGradient(CanvasGradient gradient)
    {
        ArgumentNullException.ThrowIfNull(gradient);
        return new CanvasPaint(null, gradient.Freeze(), null);
    }

    /// <summary>A pattern, copied now.</summary>
    /// <param name="pattern">The pattern.</param>
    /// <returns>The paint.</returns>
    public static CanvasPaint FromPattern(CanvasPattern pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        return new CanvasPaint(null, null, pattern.Freeze());
    }

    /// <summary>Converts a CSS colour.</summary>
    /// <param name="color">The colour text.</param>
    public static implicit operator CanvasPaint(string color) => FromColor(color);

    /// <summary>Converts a gradient.</summary>
    /// <param name="gradient">The gradient.</param>
    public static implicit operator CanvasPaint(CanvasGradient gradient) => FromGradient(gradient);

    /// <summary>Converts a pattern.</summary>
    /// <param name="pattern">The pattern.</param>
    public static implicit operator CanvasPaint(CanvasPattern pattern) => FromPattern(pattern);

    /// <inheritdoc/>
    public override string ToString() => Color ?? (Gradient is not null ? Gradient.Kind + " gradient" : "pattern");
}

/// <summary>The measurements of a run of text (<c>TextMetrics</c>), in CSS pixels.</summary>
public sealed class TextMetrics
{
    /// <summary>The advance width of the text.</summary>
    public double Width { get; init; }

    /// <summary>Distance from the alignment point to the left of the text's bounding box; positive when the box extends left of the point.</summary>
    public double ActualBoundingBoxLeft { get; init; }

    /// <summary>Distance from the alignment point to the right of the bounding box.</summary>
    public double ActualBoundingBoxRight { get; init; }

    /// <summary>Distance from the baseline to the top of the bounding box.</summary>
    public double ActualBoundingBoxAscent { get; init; }

    /// <summary>Distance from the baseline to the bottom of the bounding box.</summary>
    public double ActualBoundingBoxDescent { get; init; }

    /// <summary>Distance from the baseline to the top of the font's bounding box.</summary>
    public double FontBoundingBoxAscent { get; init; }

    /// <summary>Distance from the baseline to the bottom of the font's bounding box.</summary>
    public double FontBoundingBoxDescent { get; init; }

    /// <summary>Distance from the baseline to the top of the em square.</summary>
    public double EmHeightAscent { get; init; }

    /// <summary>Distance from the baseline to the bottom of the em square.</summary>
    public double EmHeightDescent { get; init; }

    /// <summary>Distance from the baseline to the hanging baseline.</summary>
    public double HangingBaseline { get; init; }

    /// <summary>Distance from the baseline to the alphabetic baseline (0 for the alphabetic baseline itself).</summary>
    public double AlphabeticBaseline { get; init; }

    /// <summary>Distance from the baseline to the ideographic baseline.</summary>
    public double IdeographicBaseline { get; init; }
}

/// <summary>The text state a backend needs to measure a string, as set on the context at the time of the call.</summary>
/// <param name="Font">The CSS font shorthand.</param>
/// <param name="TextAlign">The alignment.</param>
/// <param name="TextBaseline">The baseline.</param>
/// <param name="Direction">The direction.</param>
/// <param name="LetterSpacing">A CSS length.</param>
/// <param name="WordSpacing">A CSS length.</param>
public readonly record struct CanvasTextStyle(string Font, CanvasTextAlign TextAlign, CanvasTextBaseline TextBaseline, CanvasDirection Direction, string LetterSpacing, string WordSpacing);

/// <summary>
/// A batch of canvas commands for one canvas, handed to the backend when a commit is applied. Immutable; a backend may keep it.
/// See <see cref="ICanvasHost"/> for how frames build the bitmap.
/// </summary>
public sealed class CanvasFrame
{
    internal CanvasFrame(int node, int width, int height, bool reset, CanvasCommand[] commands)
    {
        Node = node;
        Width = width;
        Height = height;
        Reset = reset;
        Commands = commands;
    }

    /// <summary>The canvas element's node id.</summary>
    public int Node { get; }

    /// <summary>The bitmap width in pixels (the <c>width</c> attribute, 300 by default).</summary>
    public int Width { get; }

    /// <summary>The bitmap height in pixels (the <c>height</c> attribute, 150 by default).</summary>
    public int Height { get; }

    /// <summary>True when the bitmap is to be recreated transparent at <see cref="Width"/> × <see cref="Height"/> with the drawing state back to its defaults before <see cref="Commands"/> run; false when they continue on the existing bitmap.</summary>
    public bool Reset { get; }

    /// <summary>The commands, in call order; may be empty after a reset.</summary>
    public IReadOnlyList<CanvasCommand> Commands { get; }
}

/// <summary>
/// What a backend implements to show canvas drawing. The change sink usually implements it (<see cref="UiContext"/> asks the sink), or the host
/// sets <see cref="UiContext.CanvasHost"/>. All calls are on the UI thread, never re-entrantly.
/// </summary>
public interface ICanvasHost
{
    /// <summary>
    /// Applies a frame, after the change set that created the canvas or changed its attributes has been applied. The bitmap persists between
    /// frames. Not called for a canvas removed in the same commit.
    /// </summary>
    /// <param name="frame">The frame.</param>
    void SubmitCanvas(CanvasFrame frame);

    /// <summary>Measures text with the canvas's font state (<c>measureText</c>).</summary>
    /// <param name="node">The canvas node.</param>
    /// <param name="text">The text.</param>
    /// <param name="style">The text state.</param>
    /// <returns>The metrics, or <see langword="null"/> when the backend cannot measure.</returns>
    TextMetrics? MeasureText(int node, string text, CanvasTextStyle style) => null;

    /// <summary>Reads pixels back (<c>getImageData</c>) after every frame so far was applied. The rectangle may extend past the bitmap; outside pixels are transparent black.</summary>
    /// <param name="node">The canvas node.</param>
    /// <param name="x">Left, in bitmap pixels.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width, greater than 0.</param>
    /// <param name="height">Height, greater than 0.</param>
    /// <returns>The pixels, or <see langword="null"/> when the backend cannot read them.</returns>
    ImageData? GetImageData(int node, int x, int y, int width, int height) => null;
}

/// <summary>Thrown when a canvas feature needs the backend and it does not provide it (<see cref="ICanvasHost.MeasureText"/>, <see cref="ICanvasHost.GetImageData"/>).</summary>
public sealed class CanvasUnavailableException : InvalidOperationException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">What is missing.</param>
    public CanvasUnavailableException(string message)
        : base(message)
    {
    }
}
