using System.Threading.Tasks;
using OneUI.Components;

namespace OneUI.Canvas;

/// <summary>
/// The 2D drawing context of a <c>canvas</c> element, shaped after the HTML Standard's <c>CanvasRenderingContext2D</c> (§4.12.5.1) with C# names.
/// Get it from <see cref="ElementRef.GetContext2D()"/> or <see cref="UiContext.GetCanvas2D(int)"/>. Calls only record <see cref="CanvasCommand"/>s;
/// the commands reach the backend (<see cref="ICanvasHost"/>) with the commit of the batch the calls were made in, so a handler that draws a
/// thousand shapes costs one frame, and a canvas nobody draws on costs nothing.
/// </summary>
/// <remarks>
/// Use it on the UI thread. Values that the specification says are ignored when invalid (a negative <see cref="LineWidth"/>, a global alpha
/// outside 0 to 1, a non-finite number) are ignored here too; arguments the specification turns into exceptions (negative radii, a zero-size
/// image data) throw <see cref="ArgumentOutOfRangeException"/>. The context holds no pixels, so <see cref="GetImageData"/> and
/// <see cref="MeasureText(string)"/> ask the backend and throw <see cref="CanvasUnavailableException"/> when it cannot answer.
/// </remarks>
public sealed class CanvasContext2D
{
    private const int DefaultWidth = 300;
    private const int DefaultHeight = 150;

    private readonly UiContext _ui;
    private readonly List<CanvasCommand> _commands = [];
    private readonly Stack<DrawState> _stack = new();
    private readonly List<CanvasCommand> _path = [];
    private readonly List<CanvasMatrix> _pathMatrix = [];
    private DrawState _state = new();
    private bool _reset = true;
    private bool _queued;
    private bool _sent;
    private readonly Dictionary<int, DomRect> _focusRings = [];
    private CanvasContextSettings _settings = new();
    private bool _modeSet;
    private int _width = DefaultWidth;
    private int _height = DefaultHeight;

    internal CanvasContext2D(UiContext ui, int node)
    {
        _ui = ui;
        Node = node;
    }

    /// <summary>
    /// The settings the context was created with (<c>getContextAttributes()</c>): <c>alpha</c>, <c>desynchronized</c>, <c>colorSpace</c> and
    /// <c>willReadFrequently</c>, with the defaults of the HTML Standard for what <c>getContext</c> did not give. A copy; the values are fixed by
    /// the first <c>GetContext2D</c> call.
    /// </summary>
    /// <returns>The settings.</returns>
    public CanvasContextSettings GetContextAttributes() => _settings with { };

    // The first getContext call decides the settings; later calls return the same context and ignore theirs (HTML Standard, getContext).
    internal void ApplySettings(CanvasContextSettings? settings)
    {
        if (_modeSet)
        {
            return;
        }

        _modeSet = true;
        if (settings is not null)
        {
            if (!Enum.IsDefined(settings.ColorSpace))
            {
                throw new ArgumentOutOfRangeException(nameof(settings), "The colour space is not a CanvasColorSpace.");
            }

            _settings = settings with { };
        }
    }

    /// <summary>The canvas element's node id.</summary>
    public int Node { get; }

    /// <summary>
    /// The bitmap width in pixels: the <c>width</c> attribute (300 when absent or invalid). Assigning sets the attribute, which, as in the
    /// HTML Standard, clears the bitmap, resets the drawing state and empties the path and the state stack, even when the value is the same.
    /// The attribute can also be bound in markup (<c>width="{W}"</c>) with the same effect. Not negative.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">On assignment: the value is negative.</exception>
    public int Width
    {
        get => _width;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _ui.SetAttribute(Node, "width", value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    /// <summary>The bitmap height in pixels; as <see cref="Width"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">On assignment: the value is negative.</exception>
    public int Height
    {
        get => _height;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _ui.SetAttribute(Node, "height", value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    /// <summary>Whether commands wait to be sent with the next commit.</summary>
    internal bool IsQueued => _queued;

    // ---------------------------------------------------------------- frame bookkeeping

    internal void QueueMark() => _queued = true;

    internal CanvasFrame? Drain()
    {
        _queued = false;

        // A bitmap that was never sent has nothing to clear: the first frame carries the reset together with the first drawing.
        if (_commands.Count == 0 && (!_reset || !_sent))
        {
            return null;
        }

        _sent = true;
        var frame = new CanvasFrame(Node, _width, _height, _reset, [.. _commands], _settings);
        _commands.Clear();
        _reset = false;
        return frame;
    }

    /// <summary>The element's <c>width</c> or <c>height</c> attribute was set or removed: the bitmap is replaced (HTML Standard, canvas element).</summary>
    internal void AttributeChanged(string name, string? value)
    {
        int parsed = ParseSize(value, name == "width" ? DefaultWidth : DefaultHeight);
        if (name == "width")
        {
            SetSize(parsed, _height);
        }
        else
        {
            SetSize(_width, parsed);
        }
    }

    private void SetSize(int width, int height)
    {
        _width = width;
        _height = height;
        _commands.Clear();
        _stack.Clear();
        _path.Clear();
        _pathMatrix.Clear();
        _focusRings.Clear();
        _state = new DrawState();
        _reset = true;
    }

    internal static int ParseSize(string? value, int fallback)
    {
        // Rules for parsing non-negative integers (HTML Standard §2.3.4.1): optional ASCII whitespace, optional '+', digits.
        if (value is null)
        {
            return fallback;
        }

        ReadOnlySpan<char> s = value.AsSpan().TrimStart(" \t\n\f\r");
        if (s.Length > 0 && s[0] == '+')
        {
            s = s[1..];
        }

        int n = 0;
        long v = 0;
        while (n < s.Length && char.IsAsciiDigit(s[n]))
        {
            v = v * 10 + (s[n] - '0');
            if (v > int.MaxValue)
            {
                return fallback;
            }

            n++;
        }

        return n == 0 ? fallback : (int)v;
    }

    private void Emit(CanvasCommand c)
    {
        _commands.Add(c);
        _ui.CanvasChanged(this);
    }

    // ---------------------------------------------------------------- state

    /// <summary>Pushes a copy of the drawing state (transform, styles, line, shadow and text state, clip) on the stack (<c>save</c>).</summary>
    public void Save()
    {
        _stack.Push(_state.Clone());
        Emit(new CanvasCommand(CanvasOp.Save));
    }

    /// <summary>Pops the stack and restores that state (<c>restore</c>); does nothing when the stack is empty.</summary>
    public void Restore()
    {
        if (_stack.Count == 0)
        {
            return;
        }

        _state = _stack.Pop();
        Emit(new CanvasCommand(CanvasOp.Restore));
    }

    /// <summary>Clears the bitmap and returns the context to its initial state without changing the canvas size (<c>reset</c>).</summary>
    public void Reset()
    {
        _stack.Clear();
        _path.Clear();
        _pathMatrix.Clear();
        _focusRings.Clear();
        _state = new DrawState();
        Emit(new CanvasCommand(CanvasOp.Reset));
    }

    // ---------------------------------------------------------------- transform

    /// <summary>The current transformation matrix (<c>getTransform</c>).</summary>
    /// <returns>The matrix.</returns>
    public CanvasMatrix GetTransform() => _state.Transform;

    /// <summary>Scales the coordinate system (<c>scale</c>). Ignored for non-finite numbers.</summary>
    /// <param name="x">Horizontal factor.</param>
    /// <param name="y">Vertical factor.</param>
    public void Scale(double x, double y)
    {
        if (Finite(x, y))
        {
            _state.Transform = _state.Transform.Multiply(new CanvasMatrix(x, 0, 0, y, 0, 0));
            Emit(new CanvasCommand(CanvasOp.Scale, x, y));
        }
    }

    /// <summary>Rotates the coordinate system clockwise (<c>rotate</c>).</summary>
    /// <param name="angle">The angle in radians.</param>
    public void Rotate(double angle)
    {
        if (double.IsFinite(angle))
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            _state.Transform = _state.Transform.Multiply(new CanvasMatrix(c, s, -s, c, 0, 0));
            Emit(new CanvasCommand(CanvasOp.Rotate, angle));
        }
    }

    /// <summary>Moves the origin (<c>translate</c>).</summary>
    /// <param name="x">Horizontal offset.</param>
    /// <param name="y">Vertical offset.</param>
    public void Translate(double x, double y)
    {
        if (Finite(x, y))
        {
            _state.Transform = _state.Transform.Multiply(new CanvasMatrix(1, 0, 0, 1, x, y));
            Emit(new CanvasCommand(CanvasOp.Translate, x, y));
        }
    }

    /// <summary>Multiplies the current matrix by another (<c>transform</c>).</summary>
    /// <param name="a">The matrix <c>a</c>.</param>
    /// <param name="b">The matrix <c>b</c>.</param>
    /// <param name="c">The matrix <c>c</c>.</param>
    /// <param name="d">The matrix <c>d</c>.</param>
    /// <param name="e">The matrix <c>e</c>.</param>
    /// <param name="f">The matrix <c>f</c>.</param>
    public void Transform(double a, double b, double c, double d, double e, double f)
    {
        if (Finite(a, b, c, d, e, f))
        {
            _state.Transform = _state.Transform.Multiply(new CanvasMatrix(a, b, c, d, e, f));
            Emit(new CanvasCommand(CanvasOp.Transform, a, b, c, d, e, f));
        }
    }

    /// <summary>Replaces the current matrix (<c>setTransform</c>).</summary>
    /// <param name="a">The matrix <c>a</c>.</param>
    /// <param name="b">The matrix <c>b</c>.</param>
    /// <param name="c">The matrix <c>c</c>.</param>
    /// <param name="d">The matrix <c>d</c>.</param>
    /// <param name="e">The matrix <c>e</c>.</param>
    /// <param name="f">The matrix <c>f</c>.</param>
    public void SetTransform(double a, double b, double c, double d, double e, double f)
    {
        if (Finite(a, b, c, d, e, f))
        {
            _state.Transform = new CanvasMatrix(a, b, c, d, e, f);
            Emit(new CanvasCommand(CanvasOp.SetTransform, a, b, c, d, e, f));
        }
    }

    /// <summary>Replaces the current matrix (<c>setTransform(matrix)</c>).</summary>
    /// <param name="matrix">The matrix.</param>
    public void SetTransform(CanvasMatrix matrix) => SetTransform(matrix.A, matrix.B, matrix.C, matrix.D, matrix.E, matrix.F);

    /// <summary>Sets the identity matrix (<c>resetTransform</c>).</summary>
    public void ResetTransform() => SetTransform(1, 0, 0, 1, 0, 0);

    // ---------------------------------------------------------------- state values

    /// <summary>The opacity applied to every draw, 0 to 1 (<c>globalAlpha</c>). Other values, and NaN, are ignored.</summary>
    public double GlobalAlpha
    {
        get => _state.GlobalAlpha;
        set
        {
            if (value >= 0 && value <= 1)
            {
                _state.GlobalAlpha = value;
                Emit(new CanvasCommand(CanvasOp.SetGlobalAlpha, value));
            }
        }
    }

    /// <summary>How draws combine with the bitmap (<c>globalCompositeOperation</c>).</summary>
    public CanvasCompositeOperation GlobalCompositeOperation
    {
        get => _state.Composite;
        set
        {
            if (Enum.IsDefined(value))
            {
                _state.Composite = value;
                Emit(new CanvasCommand(CanvasOp.SetGlobalCompositeOperation, Text: CanvasNames.Of(value)));
            }
        }
    }

    /// <summary>The style for fills (<c>fillStyle</c>). A string converts implicitly; the default is <c>#000000</c>. A gradient or pattern stays live: a stop added or a transform set later applies to the draws that follow.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public CanvasPaint FillStyle
    {
        get => _state.Fill;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _state.Fill = value;
            if (value.Pattern is { } pattern)
            {
                _ui.SealCanvasFramesBeforeReading(pattern.Source);
            }

            Emit(new CanvasCommand(CanvasOp.SetFillStyle, Arg: value.Snapshot(this)));
        }
    }

    /// <summary>The style for strokes (<c>strokeStyle</c>); as <see cref="FillStyle"/>.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public CanvasPaint StrokeStyle
    {
        get => _state.Stroke;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _state.Stroke = value;
            if (value.Pattern is { } pattern)
            {
                _ui.SealCanvasFramesBeforeReading(pattern.Source);
            }

            Emit(new CanvasCommand(CanvasOp.SetStrokeStyle, Arg: value.Snapshot(this)));
        }
    }

    // A gradient or pattern this context uses changed: the command carries the new immutable copy (see CanvasOp.UpdateGradient).
    internal void ResourceChanged(CanvasOp op, object snapshot) => Emit(new CanvasCommand(op, Arg: snapshot));

    /// <summary>The stroke width in bitmap units (<c>lineWidth</c>); zero, negative and non-finite values are ignored. Default 1.</summary>
    public double LineWidth
    {
        get => _state.LineWidth;
        set
        {
            if (double.IsFinite(value) && value > 0)
            {
                _state.LineWidth = value;
                Emit(new CanvasCommand(CanvasOp.SetLineWidth, value));
            }
        }
    }

    /// <summary>How open lines end (<c>lineCap</c>).</summary>
    public CanvasLineCap LineCap
    {
        get => _state.Cap;
        set
        {
            if (Enum.IsDefined(value))
            {
                _state.Cap = value;
                Emit(new CanvasCommand(CanvasOp.SetLineCap, Text: CanvasNames.Of(value)));
            }
        }
    }

    /// <summary>How corners join (<c>lineJoin</c>).</summary>
    public CanvasLineJoin LineJoin
    {
        get => _state.Join;
        set
        {
            if (Enum.IsDefined(value))
            {
                _state.Join = value;
                Emit(new CanvasCommand(CanvasOp.SetLineJoin, Text: CanvasNames.Of(value)));
            }
        }
    }

    /// <summary>The longest miter, as a multiple of the line width (<c>miterLimit</c>); zero, negative and non-finite values are ignored. Default 10.</summary>
    public double MiterLimit
    {
        get => _state.MiterLimit;
        set
        {
            if (double.IsFinite(value) && value > 0)
            {
                _state.MiterLimit = value;
                Emit(new CanvasCommand(CanvasOp.SetMiterLimit, value));
            }
        }
    }

    /// <summary>Sets the dash pattern (<c>setLineDash</c>): lengths of dashes and gaps. A list with a negative or non-finite entry is ignored; an odd-length list is repeated to make it even.</summary>
    /// <param name="segments">The lengths; empty for a solid line.</param>
    public void SetLineDash(params double[] segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        foreach (double d in segments)
        {
            if (!double.IsFinite(d) || d < 0)
            {
                return;
            }
        }

        double[] list = segments.Length % 2 == 1 ? [.. segments, .. segments] : [.. segments];
        _state.Dash = list;
        Emit(new CanvasCommand(CanvasOp.SetLineDash, Numbers: list));
    }

    /// <summary>The current dash pattern (<c>getLineDash</c>), always of even length.</summary>
    /// <returns>A copy of the lengths.</returns>
    public double[] GetLineDash() => [.. _state.Dash];

    /// <summary>Where in the dash pattern a line starts (<c>lineDashOffset</c>); non-finite values are ignored.</summary>
    public double LineDashOffset
    {
        get => _state.DashOffset;
        set
        {
            if (double.IsFinite(value))
            {
                _state.DashOffset = value;
                Emit(new CanvasCommand(CanvasOp.SetLineDashOffset, value));
            }
        }
    }

    /// <summary>The blur of shadows (<c>shadowBlur</c>); negative and non-finite values are ignored.</summary>
    public double ShadowBlur
    {
        get => _state.ShadowBlur;
        set
        {
            if (double.IsFinite(value) && value >= 0)
            {
                _state.ShadowBlur = value;
                Emit(new CanvasCommand(CanvasOp.SetShadowBlur, value));
            }
        }
    }

    /// <summary>The shadow colour in CSS syntax (<c>shadowColor</c>); default fully transparent black, which draws no shadow.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string ShadowColor
    {
        get => _state.ShadowColor;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _state.ShadowColor = value;
            Emit(new CanvasCommand(CanvasOp.SetShadowColor, Text: value));
        }
    }

    /// <summary>The horizontal shadow offset (<c>shadowOffsetX</c>); non-finite values are ignored.</summary>
    public double ShadowOffsetX
    {
        get => _state.ShadowOffsetX;
        set
        {
            if (double.IsFinite(value))
            {
                _state.ShadowOffsetX = value;
                Emit(new CanvasCommand(CanvasOp.SetShadowOffsetX, value));
            }
        }
    }

    /// <summary>The vertical shadow offset (<c>shadowOffsetY</c>); non-finite values are ignored.</summary>
    public double ShadowOffsetY
    {
        get => _state.ShadowOffsetY;
        set
        {
            if (double.IsFinite(value))
            {
                _state.ShadowOffsetY = value;
                Emit(new CanvasCommand(CanvasOp.SetShadowOffsetY, value));
            }
        }
    }

    /// <summary>
    /// A CSS filter list applied to draws (<c>filter</c>), such as <c>blur(2px)</c>; <c>none</c> by default. A string that is not a valid filter
    /// list (Filter Effects Level 1: <c>blur</c>, <c>brightness</c>, <c>contrast</c>, <c>drop-shadow</c>, <c>grayscale</c>, <c>hue-rotate</c>,
    /// <c>invert</c>, <c>opacity</c>, <c>saturate</c>, <c>sepia</c>, <c>url</c>, with their arguments) is ignored and the old value stays, as the HTML
    /// Standard says; the grammar is checked, not the colour names or the target of a <c>url()</c>. What is recorded is the trimmed text.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Filter
    {
        get => _state.Filter;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (CanvasCssValues.IsFilter(value))
            {
                string text = value.Trim();
                _state.Filter = text;
                Emit(new CanvasCommand(CanvasOp.SetFilter, Text: text));
            }
        }
    }

    /// <summary>Whether scaled images are smoothed (<c>imageSmoothingEnabled</c>); default true.</summary>
    public bool ImageSmoothingEnabled
    {
        get => _state.Smoothing;
        set
        {
            _state.Smoothing = value;
            Emit(new CanvasCommand(CanvasOp.SetImageSmoothingEnabled, value ? 1 : 0));
        }
    }

    /// <summary>How well scaled images are resampled (<c>imageSmoothingQuality</c>); default low.</summary>
    public CanvasSmoothingQuality ImageSmoothingQuality
    {
        get => _state.Quality;
        set
        {
            if (Enum.IsDefined(value))
            {
                _state.Quality = value;
                Emit(new CanvasCommand(CanvasOp.SetImageSmoothingQuality, Text: CanvasNames.Of(value)));
            }
        }
    }

    // ---------------------------------------------------------------- text state

    /// <summary>The font as a CSS shorthand (<c>font</c>), such as <c>"bold 16px Inter, sans-serif"</c>; default <c>10px sans-serif</c>. An empty string is ignored; the backend ignores one it cannot parse.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Font
    {
        get => _state.Font;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.AsSpan().Trim().Length > 0)
            {
                _state.Font = value;
                Emit(new CanvasCommand(CanvasOp.SetFont, Text: value));
            }
        }
    }

    /// <summary>The horizontal alignment of text against the x coordinate (<c>textAlign</c>); default start.</summary>
    public CanvasTextAlign TextAlign
    {
        get => _state.Align;
        set
        {
            if (Enum.IsDefined(value))
            {
                _state.Align = value;
                Emit(new CanvasCommand(CanvasOp.SetTextAlign, Text: CanvasNames.Of(value)));
            }
        }
    }

    /// <summary>The vertical alignment of text against the y coordinate (<c>textBaseline</c>); default alphabetic.</summary>
    public CanvasTextBaseline TextBaseline
    {
        get => _state.Baseline;
        set
        {
            if (Enum.IsDefined(value))
            {
                _state.Baseline = value;
                Emit(new CanvasCommand(CanvasOp.SetTextBaseline, Text: CanvasNames.Of(value)));
            }
        }
    }

    /// <summary>The text direction (<c>direction</c>); default inherit.</summary>
    public CanvasDirection Direction
    {
        get => _state.Direction;
        set
        {
            if (Enum.IsDefined(value))
            {
                _state.Direction = value;
                Emit(new CanvasCommand(CanvasOp.SetDirection, Text: CanvasNames.Of(value)));
            }
        }
    }

    /// <summary>Extra space between letters as a CSS length (<c>letterSpacing</c>), default <c>0px</c>. A value that is not a length is ignored.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string LetterSpacing
    {
        get => _state.LetterSpacing;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (CanvasCssValues.IsLength(value))
            {
                _state.LetterSpacing = value.Trim();
                Emit(new CanvasCommand(CanvasOp.SetLetterSpacing, Text: _state.LetterSpacing));
            }
        }
    }

    /// <summary>Extra space between words as a CSS length (<c>wordSpacing</c>), default <c>0px</c>. A value that is not a length is ignored.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string WordSpacing
    {
        get => _state.WordSpacing;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (CanvasCssValues.IsLength(value))
            {
                _state.WordSpacing = value.Trim();
                Emit(new CanvasCommand(CanvasOp.SetWordSpacing, Text: _state.WordSpacing));
            }
        }
    }

    /// <summary>Whether kerning pairs are applied (<c>fontKerning</c>); default <c>auto</c>.</summary>
    public CanvasFontKerning FontKerning
    {
        get => _state.FontKerning;
        set
        {
            if (Enum.IsDefined(value))
            {
                _state.FontKerning = value;
                Emit(new CanvasCommand(CanvasOp.SetFontKerning, Text: CanvasNames.Of(value)));
            }
        }
    }

    /// <summary>The speed and legibility trade-off of text (<c>textRendering</c>); default <c>auto</c>.</summary>
    public CanvasTextRendering TextRendering
    {
        get => _state.TextRendering;
        set
        {
            if (Enum.IsDefined(value))
            {
                _state.TextRendering = value;
                Emit(new CanvasCommand(CanvasOp.SetTextRendering, Text: CanvasNames.Of(value)));
            }
        }
    }

    /// <summary>The width of the font face (<c>fontStretch</c>); default <c>normal</c>. It applies on top of the <c>font</c> shorthand, which cannot carry the keywords of CSS Fonts 4 beyond the CSS 2 ones.</summary>
    public CanvasFontStretch FontStretch
    {
        get => _state.FontStretch;
        set
        {
            if (Enum.IsDefined(value))
            {
                _state.FontStretch = value;
                Emit(new CanvasCommand(CanvasOp.SetFontStretch, Text: CanvasNames.Of(value)));
            }
        }
    }

    /// <summary>The capital-letter form (<c>fontVariantCaps</c>); default <c>normal</c>.</summary>
    public CanvasFontVariantCaps FontVariantCaps
    {
        get => _state.FontVariantCaps;
        set
        {
            if (Enum.IsDefined(value))
            {
                _state.FontVariantCaps = value;
                Emit(new CanvasCommand(CanvasOp.SetFontVariantCaps, Text: CanvasNames.Of(value)));
            }
        }
    }

    /// <summary>The language of drawn text for shaping and line breaking (<c>lang</c>): a BCP 47 tag, or <c>inherit</c> (the default) to take the canvas element's. A string of the wrong shape is ignored.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public string Lang
    {
        get => _state.Lang;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (CanvasCssValues.IsLanguage(value))
            {
                _state.Lang = value;
                Emit(new CanvasCommand(CanvasOp.SetLang, Text: value));
            }
        }
    }

    // ---------------------------------------------------------------- rectangles

    /// <summary>Makes a rectangle transparent (<c>clearRect</c>).</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; may be negative.</param>
    /// <param name="height">Height; may be negative.</param>
    public void ClearRect(double x, double y, double width, double height) => Rectangle(CanvasOp.ClearRect, x, y, width, height);

    /// <summary>Fills a rectangle with <see cref="FillStyle"/> (<c>fillRect</c>).</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; may be negative.</param>
    /// <param name="height">Height; may be negative.</param>
    public void FillRect(double x, double y, double width, double height) => Rectangle(CanvasOp.FillRect, x, y, width, height);

    /// <summary>Outlines a rectangle with <see cref="StrokeStyle"/> (<c>strokeRect</c>).</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; may be negative.</param>
    /// <param name="height">Height; may be negative.</param>
    public void StrokeRect(double x, double y, double width, double height) => Rectangle(CanvasOp.StrokeRect, x, y, width, height);

    private void Rectangle(CanvasOp op, double x, double y, double w, double h)
    {
        if (Finite(x, y, w, h))
        {
            Emit(new CanvasCommand(op, x, y, w, h));
        }
    }

    // ---------------------------------------------------------------- the default path

    /// <summary>Empties the default path (<c>beginPath</c>).</summary>
    public void BeginPath()
    {
        _path.Clear();
        _pathMatrix.Clear();
        Emit(new CanvasCommand(CanvasOp.BeginPath));
    }

    /// <summary>Closes the current subpath (<c>closePath</c>).</summary>
    public void ClosePath() => PathOp(new CanvasCommand(CanvasOp.ClosePath));

    /// <summary>Starts a subpath (<c>moveTo</c>).</summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    public void MoveTo(double x, double y) => PathOp(new CanvasCommand(CanvasOp.MoveTo, x, y));

    /// <summary>Adds a line (<c>lineTo</c>).</summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    public void LineTo(double x, double y) => PathOp(new CanvasCommand(CanvasOp.LineTo, x, y));

    /// <summary>Adds a cubic Bézier curve (<c>bezierCurveTo</c>).</summary>
    /// <param name="cp1x">First control point x.</param>
    /// <param name="cp1y">First control point y.</param>
    /// <param name="cp2x">Second control point x.</param>
    /// <param name="cp2y">Second control point y.</param>
    /// <param name="x">End x.</param>
    /// <param name="y">End y.</param>
    public void BezierCurveTo(double cp1x, double cp1y, double cp2x, double cp2y, double x, double y) =>
        PathOp(new CanvasCommand(CanvasOp.BezierCurveTo, cp1x, cp1y, cp2x, cp2y, x, y));

    /// <summary>Adds a quadratic Bézier curve (<c>quadraticCurveTo</c>).</summary>
    /// <param name="cpx">Control point x.</param>
    /// <param name="cpy">Control point y.</param>
    /// <param name="x">End x.</param>
    /// <param name="y">End y.</param>
    public void QuadraticCurveTo(double cpx, double cpy, double x, double y) => PathOp(new CanvasCommand(CanvasOp.QuadraticCurveTo, cpx, cpy, x, y));

    /// <summary>Adds a circular arc (<c>arc</c>).</summary>
    /// <param name="x">Centre x.</param>
    /// <param name="y">Centre y.</param>
    /// <param name="radius">The radius; not negative.</param>
    /// <param name="startAngle">Start angle in radians.</param>
    /// <param name="endAngle">End angle in radians.</param>
    /// <param name="counterclockwise">Whether to go counterclockwise.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="radius"/> is negative.</exception>
    public void Arc(double x, double y, double radius, double startAngle, double endAngle, bool counterclockwise = false)
    {
        NonNegative(radius, nameof(radius));
        PathOp(new CanvasCommand(CanvasOp.Arc, x, y, radius, startAngle, endAngle, counterclockwise ? 1 : 0));
    }

    /// <summary>Adds an arc tangent to two lines (<c>arcTo</c>).</summary>
    /// <param name="x1">The corner x.</param>
    /// <param name="y1">The corner y.</param>
    /// <param name="x2">The second point's x.</param>
    /// <param name="y2">The second point's y.</param>
    /// <param name="radius">The radius; not negative.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="radius"/> is negative.</exception>
    public void ArcTo(double x1, double y1, double x2, double y2, double radius)
    {
        NonNegative(radius, nameof(radius));
        PathOp(new CanvasCommand(CanvasOp.ArcTo, x1, y1, x2, y2, radius));
    }

    /// <summary>Adds an elliptical arc (<c>ellipse</c>).</summary>
    /// <param name="x">Centre x.</param>
    /// <param name="y">Centre y.</param>
    /// <param name="radiusX">Horizontal radius; not negative.</param>
    /// <param name="radiusY">Vertical radius; not negative.</param>
    /// <param name="rotation">Rotation in radians.</param>
    /// <param name="startAngle">Start angle in radians.</param>
    /// <param name="endAngle">End angle in radians.</param>
    /// <param name="counterclockwise">Whether to go counterclockwise.</param>
    /// <exception cref="ArgumentOutOfRangeException">A radius is negative.</exception>
    public void Ellipse(double x, double y, double radiusX, double radiusY, double rotation, double startAngle, double endAngle, bool counterclockwise = false)
    {
        NonNegative(radiusX, nameof(radiusX));
        NonNegative(radiusY, nameof(radiusY));
        PathOp(new CanvasCommand(CanvasOp.Ellipse, Numbers: [x, y, radiusX, radiusY, rotation, startAngle, endAngle, counterclockwise ? 1 : 0]));
    }

    /// <summary>Adds a closed rectangle subpath (<c>rect</c>).</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; may be negative.</param>
    /// <param name="height">Height; may be negative.</param>
    public void Rect(double x, double y, double width, double height) => PathOp(new CanvasCommand(CanvasOp.Rect, x, y, width, height));

    /// <summary>Adds a closed rounded rectangle with one radius for every corner (<c>roundRect</c>).</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; may be negative.</param>
    /// <param name="height">Height; may be negative.</param>
    /// <param name="radius">The corner radius; not negative.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="radius"/> is negative.</exception>
    public void RoundRect(double x, double y, double width, double height, double radius) => RoundRect(x, y, width, height, [radius]);

    /// <summary>Adds a closed rounded rectangle with per-corner radii; see <see cref="CanvasPath.RoundRect(double, double, double, double, double[])"/> for the list forms.</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; may be negative.</param>
    /// <param name="height">Height; may be negative.</param>
    /// <param name="radii">One to four radii.</param>
    /// <exception cref="ArgumentOutOfRangeException">A radius is negative or the list is empty or too long.</exception>
    public void RoundRect(double x, double y, double width, double height, params double[] radii)
    {
        var scratch = new CanvasPath();
        scratch.RoundRect(x, y, width, height, radii);
        foreach (CanvasCommand c in scratch.Segments)
        {
            PathOp(c);
        }
    }

    /// <summary>Adds a closed rounded rectangle with elliptical corners (<c>roundRect</c> with <c>DOMPointInit</c> radii); see <see cref="CanvasPath.RoundRect(double, double, double, double, CanvasCornerRadius[])"/> for the list forms.</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; may be negative.</param>
    /// <param name="height">Height; may be negative.</param>
    /// <param name="radii">One to four corner radii.</param>
    /// <exception cref="ArgumentOutOfRangeException">A radius component is negative or the list is empty or too long.</exception>
    public void RoundRect(double x, double y, double width, double height, CanvasCornerRadius[] radii)
    {
        var scratch = new CanvasPath();
        scratch.RoundRect(x, y, width, height, radii);
        foreach (CanvasCommand c in scratch.Segments)
        {
            PathOp(c);
        }
    }

    /// <summary>Adds a path's operations to the default path, transformed by the current matrix like every other path call (<c>addPath</c> on a <c>Path2D</c> is the builder's; here the context's own path takes the operations).</summary>
    /// <param name="path">The path.</param>
    public void AddPath(CanvasPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        foreach (CanvasCommand c in path.Segments)
        {
            PathOp(c);
        }
    }

    private void PathOp(CanvasCommand c)
    {
        if (c.Op != CanvasOp.ClosePath && !Finite(c.A, c.B, c.C, c.D, c.E, c.F))
        {
            return;
        }

        if (c.Numbers is { } n)
        {
            foreach (double d in n)
            {
                if (!double.IsFinite(d))
                {
                    return;
                }
            }
        }

        _path.Add(c);
        _pathMatrix.Add(_state.Transform);
        Emit(c);
    }

    /// <summary>Fills the default path with <see cref="FillStyle"/> (<c>fill</c>).</summary>
    /// <param name="rule">The fill rule.</param>
    public void Fill(CanvasFillRule rule = CanvasFillRule.NonZero) => Emit(new CanvasCommand(CanvasOp.Fill, Text: CanvasNames.Of(rule)));

    /// <summary>Fills a <see cref="CanvasPath"/> (<c>fill(path)</c>).</summary>
    /// <param name="path">The path; a copy is recorded.</param>
    /// <param name="rule">The fill rule.</param>
    public void Fill(CanvasPath path, CanvasFillRule rule = CanvasFillRule.NonZero)
    {
        ArgumentNullException.ThrowIfNull(path);
        Emit(new CanvasCommand(CanvasOp.FillPath, Text: CanvasNames.Of(rule), Arg: path.Snapshot()));
    }

    /// <summary>Strokes the default path with <see cref="StrokeStyle"/> (<c>stroke</c>).</summary>
    public void Stroke() => Emit(new CanvasCommand(CanvasOp.Stroke));

    /// <summary>Strokes a <see cref="CanvasPath"/> (<c>stroke(path)</c>).</summary>
    /// <param name="path">The path; a copy is recorded.</param>
    public void Stroke(CanvasPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Emit(new CanvasCommand(CanvasOp.StrokePath, Arg: path.Snapshot()));
    }

    /// <summary>Intersects the clip region with the default path; undone by <see cref="Restore"/> (<c>clip</c>).</summary>
    /// <param name="rule">The fill rule.</param>
    public void Clip(CanvasFillRule rule = CanvasFillRule.NonZero) => Emit(new CanvasCommand(CanvasOp.Clip, Text: CanvasNames.Of(rule)));

    /// <summary>Intersects the clip region with a <see cref="CanvasPath"/> (<c>clip(path)</c>).</summary>
    /// <param name="path">The path; a copy is recorded.</param>
    /// <param name="rule">The fill rule.</param>
    public void Clip(CanvasPath path, CanvasFillRule rule = CanvasFillRule.NonZero)
    {
        ArgumentNullException.ThrowIfNull(path);
        Emit(new CanvasCommand(CanvasOp.ClipPath, Text: CanvasNames.Of(rule), Arg: path.Snapshot()));
    }

    /// <summary>Whether a point, in bitmap coordinates, is inside the default path (<c>isPointInPath</c>). Answered here, without the backend.</summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <param name="rule">The fill rule.</param>
    /// <returns>True when inside.</returns>
    public bool IsPointInPath(double x, double y, CanvasFillRule rule = CanvasFillRule.NonZero) =>
        PathGeometry.Contains(PathGeometry.Flatten(_path, _pathMatrix, CanvasMatrix.Identity), x, y, rule);

    /// <summary>Whether a point is inside a <see cref="CanvasPath"/> placed with the current matrix (<c>isPointInPath(path, ...)</c>).</summary>
    /// <param name="path">The path.</param>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <param name="rule">The fill rule.</param>
    /// <returns>True when inside.</returns>
    public bool IsPointInPath(CanvasPath path, double x, double y, CanvasFillRule rule = CanvasFillRule.NonZero)
    {
        ArgumentNullException.ThrowIfNull(path);
        return PathGeometry.Contains(PathGeometry.Flatten(path.Segments, null, _state.Transform), x, y, rule);
    }

    /// <summary>
    /// Whether a point, in bitmap coordinates, is within the stroke of the default path (<c>isPointInStroke</c>), computed on the stroke's
    /// outline with the current <see cref="LineWidth"/>, <see cref="LineCap"/>, <see cref="LineJoin"/>, <see cref="MiterLimit"/>, dash pattern and
    /// <see cref="LineDashOffset"/>, and the current transform (a non-uniform scale gives an elliptical pen). Answered here, without the backend.
    /// Curves are flattened finely, so the answer is exact for straight lines and within a small fraction of a pixel on curves. A dashed closed
    /// subpath starts its pattern at its first point and does not join the last dash to the first.
    /// </summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <returns>True when within the stroke.</returns>
    public bool IsPointInStroke(double x, double y) =>
        StrokeContains(PathGeometry.Flatten(_path, _pathMatrix, CanvasMatrix.Identity), x, y, true);

    /// <summary>As <see cref="IsPointInStroke(double, double)"/> for a <see cref="CanvasPath"/>, placed with the current matrix.</summary>
    /// <param name="path">The path.</param>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <returns>True when within the stroke.</returns>
    public bool IsPointInStroke(CanvasPath path, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(path);
        return StrokeContains(PathGeometry.Flatten(path.Segments, null, CanvasMatrix.Identity), x, y, false);
    }

    // The outline is built in user space, where the pen is round or square, and the point is taken back there: that is how a stroke under a
    // non-uniform transform gets its shape. Points of the default path were mapped to bitmap space when they were added, so those come back too.
    private bool StrokeContains(List<Poly> polys, double x, double y, bool deviceSpace)
    {
        if (_state.Transform.Invert() is not { } inverse)
        {
            return false;
        }

        if (deviceSpace)
        {
            foreach (Poly poly in polys)
            {
                for (int i = 0; i < poly.Points.Count; i++)
                {
                    poly.Points[i] = inverse.Transform(poly.Points[i].X, poly.Points[i].Y);
                }
            }
        }

        (double ux, double uy) = inverse.Transform(x, y);
        return StrokeGeometry.Contains(polys, ux, uy, _state.LineWidth, _state.Cap, _state.Join, _state.MiterLimit, _state.Dash, _state.DashOffset);
    }

    // ---------------------------------------------------------------- focus ring

    /// <summary>
    /// Draws the platform focus ring around the default path when <paramref name="element"/> has keyboard focus (<c>drawFocusIfNeeded(element)</c>),
    /// and makes the path's bounding box the element's bounds for accessibility (<see cref="GetFocusRingBounds"/>), as the HTML Standard asks. The
    /// call is recorded as <see cref="CanvasOp.DrawFocusIfNeeded"/> and the backend draws the ring. Does nothing when the element is not inside this
    /// canvas (when the backend answers focus queries) or the path is empty. Redraw when focus changes; the canvas does not do that by itself.
    /// </summary>
    /// <param name="element">A bound reference to an element inside the canvas (its fallback content).</param>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    public void DrawFocusIfNeeded(ElementRef element)
    {
        ArgumentNullException.ThrowIfNull(element);
        FocusRing(null, element.Node, element.IsBound);
    }

    /// <summary>Draws the focus ring around a <see cref="CanvasPath"/> instead of the default path (<c>drawFocusIfNeeded(path, element)</c>); the path is placed with the current matrix.</summary>
    /// <param name="path">The path to ring.</param>
    /// <param name="element">A bound reference to an element inside the canvas.</param>
    /// <exception cref="InvalidOperationException">The reference is not bound.</exception>
    public void DrawFocusIfNeeded(CanvasPath path, ElementRef element)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(element);
        FocusRing(path, element.Node, element.IsBound);
    }

    /// <summary>The bounding box, in bitmap coordinates, of the focus ring last drawn for an element, which is the element's bounds for accessibility; <see langword="null"/> when none was drawn since the bitmap was last cleared.</summary>
    /// <param name="element">The element's node id.</param>
    /// <returns>The box.</returns>
    public DomRect? GetFocusRingBounds(int element) => _focusRings.TryGetValue(element, out DomRect r) ? r : null;

    /// <summary>The elements that have a focus ring on this canvas, with the bounds of each (see <see cref="GetFocusRingBounds"/>).</summary>
    public IReadOnlyDictionary<int, DomRect> FocusRings => _focusRings;

    private void FocusRing(CanvasPath? path, int node, bool bound)
    {
        if (!bound)
        {
            throw new InvalidOperationException("The element reference is not bound; use it after the component is mounted and while its element exists.");
        }

        double focused = -1;
        if (_ui.TryQueries() is { } q)
        {
            if (node == Node || !q.Contains(Node, node))
            {
                return;
            }

            focused = q.GetActiveElement() == node ? 1 : 0;
        }

        List<Poly> polys = path is null
            ? PathGeometry.Flatten(_path, _pathMatrix, CanvasMatrix.Identity)
            : PathGeometry.Flatten(path.Segments, null, _state.Transform);
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (Poly poly in polys)
        {
            foreach ((double px, double py) in poly.Points)
            {
                minX = Math.Min(minX, px);
                minY = Math.Min(minY, py);
                maxX = Math.Max(maxX, px);
                maxY = Math.Max(maxY, py);
            }
        }

        if (minX > maxX)
        {
            return;
        }

        var bounds = new DomRect(minX, minY, maxX - minX, maxY - minY);
        _focusRings[node] = bounds;
        Emit(new CanvasCommand(CanvasOp.DrawFocusIfNeeded, node, focused, Arg: path?.Snapshot(), Numbers: [bounds.X, bounds.Y, bounds.Width, bounds.Height]));
    }

    // ---------------------------------------------------------------- the element's encoders

    /// <summary>
    /// Encodes the bitmap as a <c>data:</c> URL (<c>HTMLCanvasElement.toDataURL</c>). The drawing so far is committed, then the backend encodes it.
    /// A bitmap with no pixels (width or height 0) gives <c>data:,</c> without asking the backend. A type other than <c>image/png</c>,
    /// <c>image/jpeg</c> or <c>image/webp</c> means PNG; the quality only matters for the lossy two and is used only from 0 to 1.
    /// </summary>
    /// <param name="type">The MIME type, <c>image/png</c> by default.</param>
    /// <param name="quality">The quality from 0 to 1, or <see langword="null"/> for the default.</param>
    /// <returns>The URL.</returns>
    /// <exception cref="CanvasUnavailableException">The backend cannot encode canvases (the reference document cannot).</exception>
    /// <exception cref="InvalidOperationException">Called while bindings update or a commit is applied.</exception>
    public async Task<string> ToDataUrlAsync(string type = "image/png", double? quality = null)
    {
        if (_width == 0 || _height == 0)
        {
            return "data:,";
        }

        ICanvasHost host = _ui.CanvasHostForQuery();
        string? url = await host.ToDataUrlAsync(Node, NormalizeType(type), NormalizeQuality(quality)).ConfigureAwait(true);
        return url ?? throw new CanvasUnavailableException("This backend cannot encode canvas images.");
    }

    /// <summary>
    /// Encodes the bitmap as an image (<c>HTMLCanvasElement.toBlob</c>); the type and quality rules are those of <see cref="ToDataUrlAsync"/>.
    /// </summary>
    /// <param name="type">The MIME type, <c>image/png</c> by default.</param>
    /// <param name="quality">The quality from 0 to 1, or <see langword="null"/> for the default.</param>
    /// <returns>The image, or <see langword="null"/> when the bitmap has no pixels (the specification delivers null).</returns>
    /// <exception cref="CanvasUnavailableException">The backend cannot encode canvases.</exception>
    /// <exception cref="InvalidOperationException">Called while bindings update or a commit is applied.</exception>
    public async Task<CanvasBlob?> ToBlobAsync(string type = "image/png", double? quality = null)
    {
        if (_width == 0 || _height == 0)
        {
            return null;
        }

        ICanvasHost host = _ui.CanvasHostForQuery();
        CanvasBlob? blob = await host.ToBlobAsync(Node, NormalizeType(type), NormalizeQuality(quality)).ConfigureAwait(true);
        return blob ?? throw new CanvasUnavailableException("This backend cannot encode canvas images.");
    }

    private static string NormalizeType(string? type)
    {
        string t = (type ?? string.Empty).Trim().ToLowerInvariant();
        return t is "image/jpeg" or "image/webp" ? t : "image/png";
    }

    private static double? NormalizeQuality(double? quality) => quality is >= 0 and <= 1 ? quality : null;

    // ---------------------------------------------------------------- text

    /// <summary>Fills text with <see cref="FillStyle"/> (<c>fillText</c>).</summary>
    /// <param name="text">The text.</param>
    /// <param name="x">The x coordinate, against <see cref="TextAlign"/>.</param>
    /// <param name="y">The y coordinate, against <see cref="TextBaseline"/>.</param>
    /// <param name="maxWidth">Squeeze the text to this width when it is wider; <see langword="null"/> for no limit. A value that is not positive draws nothing.</param>
    public void FillText(string text, double x, double y, double? maxWidth = null) => DrawText(CanvasOp.FillText, text, x, y, maxWidth);

    /// <summary>Outlines text with <see cref="StrokeStyle"/> (<c>strokeText</c>).</summary>
    /// <param name="text">The text.</param>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <param name="maxWidth">As for <see cref="FillText"/>.</param>
    public void StrokeText(string text, double x, double y, double? maxWidth = null) => DrawText(CanvasOp.StrokeText, text, x, y, maxWidth);

    private void DrawText(CanvasOp op, string text, double x, double y, double? maxWidth)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!Finite(x, y) || (maxWidth is { } m && !(m > 0)))
        {
            return;
        }

        Emit(new CanvasCommand(op, x, y, maxWidth ?? double.NaN, Text: text));
    }

    /// <summary>Measures text with the current font state (<c>measureText</c>). Asks the backend, after committing what was drawn so far.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The metrics.</returns>
    /// <exception cref="CanvasUnavailableException">The backend cannot measure.</exception>
    /// <exception cref="InvalidOperationException">Called while bindings update or a commit is applied.</exception>
    public TextMetrics MeasureText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var style = new CanvasTextStyle(_state.Font, _state.Align, _state.Baseline, _state.Direction, _state.LetterSpacing, _state.WordSpacing)
        {
            FontKerning = _state.FontKerning,
            TextRendering = _state.TextRendering,
            FontStretch = _state.FontStretch,
            FontVariantCaps = _state.FontVariantCaps,
            Lang = _state.Lang,
        };
        return _ui.CanvasHostForQuery().MeasureText(Node, text, style) ?? throw new CanvasUnavailableException("This backend cannot measure canvas text.");
    }

    // ---------------------------------------------------------------- images

    /// <summary>Draws an image at a position at its natural size (<c>drawImage</c>).</summary>
    /// <param name="image">The image.</param>
    /// <param name="dx">Destination x.</param>
    /// <param name="dy">Destination y.</param>
    public void DrawImage(CanvasImageSource image, double dx, double dy) => Draw(image, dx, dy);

    /// <summary>Draws an image scaled into a rectangle (<c>drawImage</c>).</summary>
    /// <param name="image">The image.</param>
    /// <param name="dx">Destination x.</param>
    /// <param name="dy">Destination y.</param>
    /// <param name="dw">Destination width.</param>
    /// <param name="dh">Destination height.</param>
    public void DrawImage(CanvasImageSource image, double dx, double dy, double dw, double dh) => Draw(image, dx, dy, dw, dh);

    /// <summary>Draws part of an image into a rectangle (<c>drawImage</c> with a source rectangle).</summary>
    /// <param name="image">The image.</param>
    /// <param name="sx">Source x.</param>
    /// <param name="sy">Source y.</param>
    /// <param name="sw">Source width.</param>
    /// <param name="sh">Source height.</param>
    /// <param name="dx">Destination x.</param>
    /// <param name="dy">Destination y.</param>
    /// <param name="dw">Destination width.</param>
    /// <param name="dh">Destination height.</param>
    public void DrawImage(CanvasImageSource image, double sx, double sy, double sw, double sh, double dx, double dy, double dw, double dh) =>
        Draw(image, sx, sy, sw, sh, dx, dy, dw, dh);

    private void Draw(CanvasImageSource image, params double[] numbers)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (Finite(numbers))
        {
            _ui.SealCanvasFramesBeforeReading(image);
            Emit(new CanvasCommand(CanvasOp.DrawImage, Arg: image, Numbers: numbers));
        }
    }

    /// <summary>Reads pixels of the bitmap (<c>getImageData</c>), in bitmap pixels without the current transform. Commits what was drawn, then asks the backend.</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; a negative size reads leftwards, as the specification says; not 0.</param>
    /// <param name="height">Height; not 0.</param>
    /// <returns>The pixels.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A size is 0.</exception>
    /// <exception cref="CanvasUnavailableException">The backend cannot read pixels.</exception>
    public ImageData GetImageData(int x, int y, int width, int height)
    {
        if (width == 0 || height == 0)
        {
            throw new ArgumentOutOfRangeException(width == 0 ? nameof(width) : nameof(height), "getImageData needs a width and a height other than 0.");
        }

        if (width < 0)
        {
            x = checked(x + width);
            width = -width;
        }

        if (height < 0)
        {
            y = checked(y + height);
            height = -height;
        }

        ICanvasHost host = _ui.CanvasHostForQuery();
        return host.GetImageData(Node, x, y, width, height) ?? throw new CanvasUnavailableException("This backend cannot read canvas pixels.");
    }

    /// <summary>Writes pixels into the bitmap, ignoring the transform, alpha, shadow and clip (<c>putImageData</c>). The pixels are copied now.</summary>
    /// <param name="data">The pixels.</param>
    /// <param name="dx">Left.</param>
    /// <param name="dy">Top.</param>
    public void PutImageData(ImageData data, double dx, double dy)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (Finite(dx, dy))
        {
            Emit(new CanvasCommand(CanvasOp.PutImageData, dx, dy, Arg: data.Copy()));
        }
    }

    /// <summary>Writes part of the pixels (<c>putImageData</c> with a dirty rectangle).</summary>
    /// <param name="data">The pixels.</param>
    /// <param name="dx">Left.</param>
    /// <param name="dy">Top.</param>
    /// <param name="dirtyX">Left of the part to write, in the image.</param>
    /// <param name="dirtyY">Top of the part.</param>
    /// <param name="dirtyWidth">Width of the part.</param>
    /// <param name="dirtyHeight">Height of the part.</param>
    public void PutImageData(ImageData data, double dx, double dy, double dirtyX, double dirtyY, double dirtyWidth, double dirtyHeight)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (Finite(dx, dy, dirtyX, dirtyY, dirtyWidth, dirtyHeight))
        {
            Emit(new CanvasCommand(CanvasOp.PutImageData, dx, dy, Arg: data.Copy(), Numbers: [dirtyX, dirtyY, dirtyWidth, dirtyHeight]));
        }
    }

    // ---------------------------------------------------------------- helpers

    private static bool Finite(params ReadOnlySpan<double> values)
    {
        foreach (double d in values)
        {
            if (!double.IsFinite(d))
            {
                return false;
            }
        }

        return true;
    }

    private static void NonNegative(double value, string name)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(name, "A radius cannot be negative.");
        }
    }

    private sealed class DrawState
    {
        public CanvasMatrix Transform = CanvasMatrix.Identity;
        public CanvasPaint Fill = CanvasPaint.FromColor("#000000");
        public CanvasPaint Stroke = CanvasPaint.FromColor("#000000");
        public double GlobalAlpha = 1;
        public CanvasCompositeOperation Composite;
        public double LineWidth = 1;
        public CanvasLineCap Cap;
        public CanvasLineJoin Join = CanvasLineJoin.Miter;
        public double MiterLimit = 10;
        public double[] Dash = [];
        public double DashOffset;
        public double ShadowBlur;
        public string ShadowColor = "rgba(0, 0, 0, 0)";
        public double ShadowOffsetX;
        public double ShadowOffsetY;
        public string Filter = "none";
        public bool Smoothing = true;
        public CanvasSmoothingQuality Quality;
        public string Font = "10px sans-serif";
        public CanvasTextAlign Align;
        public CanvasTextBaseline Baseline = CanvasTextBaseline.Alphabetic;
        public CanvasDirection Direction;
        public string LetterSpacing = "0px";
        public string WordSpacing = "0px";
        public CanvasFontKerning FontKerning;
        public CanvasTextRendering TextRendering;
        public CanvasFontStretch FontStretch;
        public CanvasFontVariantCaps FontVariantCaps;
        public string Lang = "inherit";

        public DrawState Clone() => (DrawState)MemberwiseClone();
    }
}
