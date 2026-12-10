namespace OneUI.Canvas;

/// <summary>
/// One call on a <see cref="CanvasContext2D"/>, recorded for a backend. The argument layout of each operation is documented on its
/// <see cref="CanvasOp"/> member. Unused fields are 0 or <see langword="null"/>.
/// </summary>
/// <param name="Op">The operation.</param>
/// <param name="A">The first number argument.</param>
/// <param name="B">The second number argument.</param>
/// <param name="C">The third number argument.</param>
/// <param name="D">The fourth number argument.</param>
/// <param name="E">The fifth number argument.</param>
/// <param name="F">The sixth number argument.</param>
/// <param name="Text">A string argument: text to draw, a CSS value, or an enumerated name spelled as the HTML Standard spells it.</param>
/// <param name="Arg">An object argument: a <see cref="CanvasPaint"/>, <see cref="CanvasPath"/>, <see cref="CanvasImageSource"/> or <see cref="ImageData"/>. Always an immutable snapshot (a gradient or pattern inside a <see cref="CanvasPaint"/> carries an <c>Id</c> that later <see cref="CanvasOp.UpdateGradient"/> and <see cref="CanvasOp.UpdatePattern"/> commands refer to).</param>
/// <param name="Numbers">A list of numbers (line dash, image rectangles, ellipse and rounded-rectangle arguments).</param>
public readonly record struct CanvasCommand(
    CanvasOp Op,
    double A = 0,
    double B = 0,
    double C = 0,
    double D = 0,
    double E = 0,
    double F = 0,
    string? Text = null,
    object? Arg = null,
    double[]? Numbers = null)
{
    /// <summary>Whether <see cref="Op"/> builds a path (it is valid in a <see cref="CanvasPath"/>).</summary>
    public bool IsPathOp => Op >= CanvasOp.ClosePath && Op <= CanvasOp.RoundRect;
}

/// <summary>
/// The operations of the recorded command stream. Each one is the call of the same name on the HTML Standard's
/// <c>CanvasRenderingContext2D</c> (§4.12.5.1) unless said otherwise; the stream keeps the context's own state (stack, transform, path,
/// clip, styles) between frames, so a backend replays the calls in order.
/// </summary>
public enum CanvasOp : byte
{
    /// <summary>Path operation: <c>closePath()</c>. No arguments.</summary>
    ClosePath,

    /// <summary>Path operation: <c>moveTo(A = x, B = y)</c>.</summary>
    MoveTo,

    /// <summary>Path operation: <c>lineTo(A = x, B = y)</c>.</summary>
    LineTo,

    /// <summary>Path operation: <c>bezierCurveTo(A = cp1x, B = cp1y, C = cp2x, D = cp2y, E = x, F = y)</c>.</summary>
    BezierCurveTo,

    /// <summary>Path operation: <c>quadraticCurveTo(A = cpx, B = cpy, C = x, D = y)</c>.</summary>
    QuadraticCurveTo,

    /// <summary>Path operation: <c>arc(A = x, B = y, C = radius, D = startAngle, E = endAngle, F = 1 for counterclockwise)</c>.</summary>
    Arc,

    /// <summary>Path operation: <c>arcTo(A = x1, B = y1, C = x2, D = y2, E = radius)</c>.</summary>
    ArcTo,

    /// <summary>Path operation: <c>ellipse(x, y, radiusX, radiusY, rotation, startAngle, endAngle, counterclockwise)</c> with <c>Numbers</c> = those eight values (the last 1 or 0).</summary>
    Ellipse,

    /// <summary>Path operation: <c>rect(A = x, B = y, C = width, D = height)</c>.</summary>
    Rect,

    /// <summary>Path operation: <c>roundRect(A = x, B = y, C = width, D = height)</c> with <c>Numbers</c> = the four corner radii as eight values (x then y of the top-left, top-right, bottom-right and bottom-left corner), already limited as the specification says.</summary>
    RoundRect,

    /// <summary><c>beginPath()</c>: empties the current default path.</summary>
    BeginPath,

    /// <summary><c>save()</c>.</summary>
    Save,

    /// <summary><c>restore()</c>. Only recorded when the stack is not empty.</summary>
    Restore,

    /// <summary><c>reset()</c>: clears the bitmap, the stack, the path and every state value to its default.</summary>
    Reset,

    /// <summary><c>scale(A = x, B = y)</c>.</summary>
    Scale,

    /// <summary><c>rotate(A = angle in radians)</c>.</summary>
    Rotate,

    /// <summary><c>translate(A = x, B = y)</c>.</summary>
    Translate,

    /// <summary><c>transform(A = a, B = b, C = c, D = d, E = e, F = f)</c>: multiplies the current matrix.</summary>
    Transform,

    /// <summary><c>setTransform(A = a, B = b, C = c, D = d, E = e, F = f)</c>; <c>resetTransform()</c> is this with the identity.</summary>
    SetTransform,

    /// <summary>Sets <c>globalAlpha</c> (A, from 0 to 1).</summary>
    SetGlobalAlpha,

    /// <summary>Sets <c>globalCompositeOperation</c> (Text, for instance <c>source-over</c>).</summary>
    SetGlobalCompositeOperation,

    /// <summary>Sets <c>fillStyle</c> (Arg = a <see cref="CanvasPaint"/>).</summary>
    SetFillStyle,

    /// <summary>Sets <c>strokeStyle</c> (Arg = a <see cref="CanvasPaint"/>).</summary>
    SetStrokeStyle,

    /// <summary>Sets <c>lineWidth</c> (A, greater than 0).</summary>
    SetLineWidth,

    /// <summary>Sets <c>lineCap</c> (Text: <c>butt</c>, <c>round</c>, <c>square</c>).</summary>
    SetLineCap,

    /// <summary>Sets <c>lineJoin</c> (Text: <c>round</c>, <c>bevel</c>, <c>miter</c>).</summary>
    SetLineJoin,

    /// <summary>Sets <c>miterLimit</c> (A, greater than 0).</summary>
    SetMiterLimit,

    /// <summary><c>setLineDash(Numbers)</c>; the list is already even-length (an odd list is doubled) and may be empty.</summary>
    SetLineDash,

    /// <summary>Sets <c>lineDashOffset</c> (A).</summary>
    SetLineDashOffset,

    /// <summary>Sets <c>shadowBlur</c> (A, not negative).</summary>
    SetShadowBlur,

    /// <summary>Sets <c>shadowColor</c> (Text, a CSS colour).</summary>
    SetShadowColor,

    /// <summary>Sets <c>shadowOffsetX</c> (A).</summary>
    SetShadowOffsetX,

    /// <summary>Sets <c>shadowOffsetY</c> (A).</summary>
    SetShadowOffsetY,

    /// <summary>Sets <c>filter</c> (Text, a CSS filter list or <c>none</c>).</summary>
    SetFilter,

    /// <summary>Sets <c>imageSmoothingEnabled</c> (A = 1 or 0).</summary>
    SetImageSmoothingEnabled,

    /// <summary>Sets <c>imageSmoothingQuality</c> (Text: <c>low</c>, <c>medium</c>, <c>high</c>).</summary>
    SetImageSmoothingQuality,

    /// <summary>Sets <c>font</c> (Text, a CSS font shorthand).</summary>
    SetFont,

    /// <summary>Sets <c>textAlign</c> (Text: <c>start</c>, <c>end</c>, <c>left</c>, <c>right</c>, <c>center</c>).</summary>
    SetTextAlign,

    /// <summary>Sets <c>textBaseline</c> (Text: <c>top</c>, <c>hanging</c>, <c>middle</c>, <c>alphabetic</c>, <c>ideographic</c>, <c>bottom</c>).</summary>
    SetTextBaseline,

    /// <summary>Sets <c>direction</c> (Text: <c>ltr</c>, <c>rtl</c>, <c>inherit</c>).</summary>
    SetDirection,

    /// <summary>Sets <c>letterSpacing</c> (Text, a CSS length).</summary>
    SetLetterSpacing,

    /// <summary>Sets <c>wordSpacing</c> (Text, a CSS length).</summary>
    SetWordSpacing,

    /// <summary><c>clearRect(A = x, B = y, C = width, D = height)</c>.</summary>
    ClearRect,

    /// <summary><c>fillRect(A = x, B = y, C = width, D = height)</c>.</summary>
    FillRect,

    /// <summary><c>strokeRect(A = x, B = y, C = width, D = height)</c>.</summary>
    StrokeRect,

    /// <summary><c>fill(Text = fill rule)</c> of the current default path: <c>nonzero</c> or <c>evenodd</c>.</summary>
    Fill,

    /// <summary><c>stroke()</c> of the current default path.</summary>
    Stroke,

    /// <summary><c>clip(Text = fill rule)</c> with the current default path.</summary>
    Clip,

    /// <summary><c>fill(path, rule)</c>: Arg = a <see cref="CanvasPath"/>, Text = fill rule.</summary>
    FillPath,

    /// <summary><c>stroke(path)</c>: Arg = a <see cref="CanvasPath"/>.</summary>
    StrokePath,

    /// <summary><c>clip(path, rule)</c>: Arg = a <see cref="CanvasPath"/>, Text = fill rule.</summary>
    ClipPath,

    /// <summary><c>fillText(Text, A = x, B = y, C = maxWidth)</c>; C is <see cref="double.NaN"/> when there is no maximum.</summary>
    FillText,

    /// <summary><c>strokeText(Text, A = x, B = y, C = maxWidth)</c>; C is <see cref="double.NaN"/> when there is no maximum.</summary>
    StrokeText,

    /// <summary>
    /// <c>drawImage(Arg = a <see cref="CanvasImageSource"/>, ...)</c> with <c>Numbers</c> of length 2 (<c>dx, dy</c>), 4 (<c>dx, dy, dw, dh</c>)
    /// or 8 (<c>sx, sy, sw, sh, dx, dy, dw, dh</c>), the forms of the specification.
    /// </summary>
    DrawImage,

    /// <summary><c>putImageData(Arg = an <see cref="ImageData"/> copy, A = dx, B = dy)</c>; <c>Numbers</c> is <see langword="null"/> or the dirty rectangle <c>x, y, width, height</c>.</summary>
    PutImageData,

    // Operations below were added with canvas stream version 2 (see CanvasProtocol); a backend that does not know them ignores them.

    /// <summary>Sets <c>fontKerning</c> (Text: <c>auto</c>, <c>normal</c>, <c>none</c>).</summary>
    SetFontKerning,

    /// <summary>Sets <c>textRendering</c> (Text: <c>auto</c>, <c>optimizeSpeed</c>, <c>optimizeLegibility</c>, <c>geometricPrecision</c>).</summary>
    SetTextRendering,

    /// <summary>Sets <c>fontStretch</c> (Text: a <c>font-stretch</c> keyword such as <c>semi-condensed</c>).</summary>
    SetFontStretch,

    /// <summary>Sets <c>fontVariantCaps</c> (Text: a <c>font-variant-caps</c> keyword such as <c>small-caps</c>).</summary>
    SetFontVariantCaps,

    /// <summary>Sets <c>lang</c> (Text: a BCP 47 language tag, or <c>inherit</c> to take the canvas element's language).</summary>
    SetLang,

    /// <summary>
    /// <c>drawFocusIfNeeded(element)</c> or <c>drawFocusIfNeeded(path, element)</c>: <c>A</c> = the element's node id, <c>Arg</c> = the
    /// <see cref="CanvasPath"/> to ring (<see langword="null"/> for the current default path), <c>B</c> = 1 when the element had keyboard focus when
    /// the call was made, 0 when it had not, -1 when the backend answers no focus queries and must ask itself. <c>Numbers</c> = the path's bounding
    /// box in bitmap coordinates (<c>x, y, width, height</c>, after the current transform), which is also the element's bounds for accessibility
    /// (HTML Standard: <c>drawFocusIfNeeded</c>). A backend draws its platform focus ring around the path when focus is (or is -1 and the element is) focused.
    /// </summary>
    DrawFocusIfNeeded,

    /// <summary>
    /// A gradient already used as a fill or stroke style got another colour stop. <c>Arg</c> = a <see cref="CanvasGradient"/> snapshot with the
    /// same <see cref="CanvasGradient.Id"/> and every stop so far. Every state that refers to that id (the current one and those on the saved-state
    /// stack) uses the new stops from the next draw on, as in a browser, where the style is the same object.
    /// </summary>
    UpdateGradient,

    /// <summary>
    /// A pattern already used as a style changed its transform. <c>Arg</c> = a <see cref="CanvasPattern"/> snapshot with the same
    /// <see cref="CanvasPattern.Id"/>; applied as for <see cref="UpdateGradient"/>.
    /// </summary>
    UpdatePattern,
}
