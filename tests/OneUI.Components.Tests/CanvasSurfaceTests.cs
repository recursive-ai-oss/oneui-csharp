using OneUI.Canvas;
using OneUI.Components.Reference;
using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

/// <summary>The parts of the HTML canvas interface beyond the basic drawing calls: live styles, text state, exact stroke hit testing, focus rings, settings and encoders.</summary>
public class CanvasSurfaceTests
{
    private static (Harness H, Sketch S, CanvasContext2D G) Mounted()
    {
        var h = new Harness();
        Sketch s = h.Mount(new Sketch());
        return (h, s, s.Surface.GetContext2D());
    }

    private static IReadOnlyList<CanvasCommand> Commands(Harness h, Sketch s) => h.Dom.CanvasCommands(s.Surface.Node);

    // ---------------------------------------------------------------- live gradients and patterns

    [Fact]
    public void AStopAddedAfterAssignmentIsRecordedAsAnUpdateOfTheSameGradient()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        CanvasGradient gradient = CanvasGradient.Linear(0, 0, 100, 0);
        gradient.AddColorStop(0, "red");
        g.FillStyle = gradient;
        g.FillRect(0, 0, 10, 10);
        gradient.AddColorStop(1, "blue");
        g.FillRect(0, 20, 10, 10);

        IReadOnlyList<CanvasCommand> cmds = Commands(h, s);
        Assert.Equal([CanvasOp.SetFillStyle, CanvasOp.FillRect, CanvasOp.UpdateGradient, CanvasOp.FillRect], cmds.Select(c => c.Op));
        CanvasGradient before = ((CanvasPaint)cmds[0].Arg!).Gradient!;
        var after = (CanvasGradient)cmds[2].Arg!;
        Assert.Single(before.ColorStops); // the earlier draw keeps what it saw
        Assert.Equal(2, after.ColorStops.Count);
        Assert.Equal(gradient.Id, before.Id);
        Assert.Equal(gradient.Id, after.Id);
        Assert.Throws<InvalidOperationException>(() => before.AddColorStop(0.5, "green")); // the recorded copy is immutable
    }

    [Fact]
    public void AGradientThatWasNeverAssignedRecordsNothing()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        CanvasGradient gradient = CanvasGradient.Radial(0, 0, 1, 0, 0, 5);
        gradient.AddColorStop(0.5, "red");
        g.FillRect(0, 0, 1, 1);
        Assert.Equal([CanvasOp.FillRect], Commands(h, s).Select(c => c.Op));
    }

    [Fact]
    public void ASavedStyleSeesTheLaterStopToo()
    {
        // The state stack holds the same gradient object a browser would: the update names the id, and a replay applies it to every state with that id.
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        CanvasGradient gradient = CanvasGradient.Conic(0, 5, 5);
        g.StrokeStyle = gradient;
        g.Save();
        gradient.AddColorStop(0, "red");
        Assert.Same(gradient, g.StrokeStyle.Gradient);
        Assert.Equal([CanvasOp.SetStrokeStyle, CanvasOp.Save, CanvasOp.UpdateGradient], Commands(h, s).Select(c => c.Op));
    }

    [Fact]
    public void APatternTransformSetAfterAssignmentIsRecorded()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        var pattern = new CanvasPattern(CanvasImageSource.FromUrl("tile.png"), CanvasRepetition.RepeatX);
        g.FillStyle = pattern;
        pattern.SetTransform(new CanvasMatrix(2, 0, 0, 2, 0, 0));
        CanvasCommand update = Commands(h, s)[^1];
        Assert.Equal(CanvasOp.UpdatePattern, update.Op);
        var copy = (CanvasPattern)update.Arg!;
        Assert.Equal(pattern.Id, copy.Id);
        Assert.Equal(2, copy.Transform.A);
        Assert.Equal(CanvasMatrix.Identity, ((CanvasPaint)Commands(h, s)[0].Arg!).Pattern!.Transform); // the style recorded earlier
        Assert.Throws<InvalidOperationException>(() => copy.SetTransform(CanvasMatrix.Identity));
    }

    // ---------------------------------------------------------------- text state

    [Fact]
    public void TextStateIsRecordedAsSpecNamesAndInvalidValuesAreIgnored()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        g.FontKerning = CanvasFontKerning.None;
        g.TextRendering = CanvasTextRendering.GeometricPrecision;
        g.FontStretch = CanvasFontStretch.SemiCondensed;
        g.FontVariantCaps = CanvasFontVariantCaps.AllSmallCaps;
        g.Lang = "pt-BR";
        g.LetterSpacing = "2px";
        g.WordSpacing = "0.5em";
        g.FontKerning = (CanvasFontKerning)42;
        g.Lang = "not a tag";
        g.Lang = "";
        g.LetterSpacing = "wide";
        g.WordSpacing = "5";
        Assert.Equal(
            ["none", "geometricPrecision", "semi-condensed", "all-small-caps", "pt-BR", "2px", "0.5em"],
            Commands(h, s).Select(c => c.Text));
        Assert.Equal("pt-BR", g.Lang);
        Assert.Equal("2px", g.LetterSpacing);
        Assert.Equal(CanvasFontKerning.None, g.FontKerning);
    }

    [Fact]
    public void ResetAndRestoreBringTheNewTextStateBack()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.FontStretch = CanvasFontStretch.Expanded;
        g.Save();
        g.FontStretch = CanvasFontStretch.UltraCondensed;
        g.Restore();
        Assert.Equal(CanvasFontStretch.Expanded, g.FontStretch);
        g.Reset();
        Assert.Equal(CanvasFontStretch.Normal, g.FontStretch);
        Assert.Equal("inherit", g.Lang);
        Assert.Equal(CanvasDirection.Inherit, g.Direction);
    }

    [Fact]
    public void MeasureTextGivesTheBackendTheWholeTextState()
    {
        var h = new Harness();
        var host = new SpyHost(h.Dom);
        h.Context.CanvasHost = host;
        Sketch s = h.Mount(new Sketch());
        CanvasContext2D g = s.Surface.GetContext2D();
        g.FontKerning = CanvasFontKerning.Normal;
        g.FontVariantCaps = CanvasFontVariantCaps.PetiteCaps;
        g.Lang = "ja";
        g.Direction = CanvasDirection.Rtl;
        _ = g.MeasureText("x");
        Assert.Equal(CanvasFontKerning.Normal, host.Style.FontKerning);
        Assert.Equal(CanvasFontVariantCaps.PetiteCaps, host.Style.FontVariantCaps);
        Assert.Equal("ja", host.Style.Lang);
        Assert.Equal(CanvasDirection.Rtl, host.Style.Direction);
    }

    // ---------------------------------------------------------------- roundRect

    [Fact]
    public void RoundRectTakesEllipticalRadiiAndScalesThemToFit()
    {
        var p = new CanvasPath();
        p.RoundRect(0, 0, 100, 40, [new CanvasCornerRadius(20, 10), new CanvasCornerRadius(5, 30)]);
        double[] n = p.Segments[0].Numbers!;
        // upper-left and lower-right take the first radius, upper-right and lower-left the second
        Assert.Equal([20d, 10, 5, 30, 20, 10, 5, 30], n);

        // 30 + 30 vertical radii on a 40 tall box: every radius scales by 40/60.
        var q = new CanvasPath();
        q.RoundRect(0, 0, 100, 40, [new CanvasCornerRadius(30, 30)]);
        Assert.Equal(20, q.Segments[0].Numbers![1], 9);
        Assert.Equal(20, q.Segments[0].Numbers![0], 9);

        Assert.Throws<ArgumentOutOfRangeException>(() => q.RoundRect(0, 0, 1, 1, [new CanvasCornerRadius(1, -1)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => q.RoundRect(0, 0, 1, 1, Array.Empty<CanvasCornerRadius>()));
    }

    [Fact]
    public void AnEllipticalCornerCutsTheRectangleAlongAnEllipse()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.BeginPath();
        g.RoundRect(0, 0, 100, 100, [new CanvasCornerRadius(40, 10)]);
        // the corner ellipse is centred on (40, 10) with radii 40 and 10; a circle of radius 10 would keep (20, 0.3) inside
        Assert.False(g.IsPointInPath(1, 1));
        Assert.False(g.IsPointInPath(2, 1.5));
        Assert.True(g.IsPointInPath(12, 3));
        Assert.False(g.IsPointInPath(20, 0.3));
        Assert.True(g.IsPointInPath(20, 1.5));
        Assert.True(g.IsPointInPath(50, 0.5));
    }

    // ---------------------------------------------------------------- isPointInStroke

    private static void Line(CanvasContext2D g, double x0, double y0, double x1, double y1)
    {
        g.BeginPath();
        g.MoveTo(x0, y0);
        g.LineTo(x1, y1);
    }

    [Fact]
    public void StrokeCapsChangeWhatIsInside()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.LineWidth = 10;
        Line(g, 20, 50, 80, 50);
        Assert.True(g.IsPointInStroke(50, 55));
        Assert.False(g.IsPointInStroke(17, 50)); // butt: ends at the point
        g.LineCap = CanvasLineCap.Square;
        Assert.True(g.IsPointInStroke(17, 50));
        Assert.True(g.IsPointInStroke(16, 54)); // the square's corner
        Assert.False(g.IsPointInStroke(14, 50));
        g.LineCap = CanvasLineCap.Round;
        Assert.True(g.IsPointInStroke(17, 50));
        Assert.False(g.IsPointInStroke(16, 54)); // outside the half disc
        Assert.False(g.IsPointInStroke(50, 56));
    }

    [Fact]
    public void StrokeJoinsChangeTheOuterCorner()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.LineWidth = 10;
        g.BeginPath();
        g.MoveTo(10, 10);
        g.LineTo(50, 10);
        g.LineTo(50, 50);
        g.LineJoin = CanvasLineJoin.Miter;
        Assert.True(g.IsPointInStroke(54, 6));
        Assert.False(g.IsPointInStroke(56, 4));
        g.MiterLimit = 1.2; // a right angle needs 1.414: the join falls back to a bevel
        Assert.False(g.IsPointInStroke(54, 6));
        Assert.True(g.IsPointInStroke(52, 8));
        g.MiterLimit = 10;
        g.LineJoin = CanvasLineJoin.Bevel;
        Assert.False(g.IsPointInStroke(54, 6));
        g.LineJoin = CanvasLineJoin.Round;
        Assert.True(g.IsPointInStroke(53, 8));
        Assert.False(g.IsPointInStroke(54, 6));
        Assert.False(g.IsPointInStroke(56, 30)); // beside the vertical body
    }

    [Fact]
    public void ADashedStrokeHasGaps()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.LineWidth = 2;
        g.SetLineDash(10, 10);
        Line(g, 0, 50, 100, 50);
        Assert.True(g.IsPointInStroke(5, 50));
        Assert.False(g.IsPointInStroke(15, 50));
        Assert.True(g.IsPointInStroke(25, 50));
        g.LineDashOffset = 10;
        Assert.False(g.IsPointInStroke(5, 50));
        Assert.True(g.IsPointInStroke(15, 50));
        g.LineDashOffset = -10; // negative offsets wrap
        Assert.False(g.IsPointInStroke(5, 50));
        g.SetLineDash();
        Assert.True(g.IsPointInStroke(15, 50));
    }

    [Fact]
    public void ADashContinuesAroundACorner()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.LineWidth = 2;
        g.SetLineDash(30, 10);
        g.BeginPath();
        g.MoveTo(0, 10);
        g.LineTo(20, 10);
        g.LineTo(20, 60);
        Assert.True(g.IsPointInStroke(20, 20)); // 20 + 10 = 30: the first dash turns the corner and ends here
        Assert.False(g.IsPointInStroke(20, 25)); // the gap
        Assert.True(g.IsPointInStroke(20, 55)); // the next dash
    }

    [Fact]
    public void ATransformGivesTheStrokeAnEllipticalPen()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.LineWidth = 10;
        g.Scale(4, 1);
        Line(g, 10, 10, 10, 50); // bitmap x = 40
        Assert.True(g.IsPointInStroke(55, 30)); // 15 away: inside 4 × 5 = 20
        Assert.False(g.IsPointInStroke(65, 30));
        Assert.False(g.IsPointInStroke(40, 58)); // vertically the pen is 5, not 20
        g.Scale(0, 0); // a singular matrix strokes nothing
        Assert.False(g.IsPointInStroke(40, 30));
    }

    [Fact]
    public void AZeroLengthSubpathIsADotOnlyWithARoundOrSquareCap()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.LineWidth = 10;
        Line(g, 50, 50, 50, 50);
        Assert.False(g.IsPointInStroke(52, 50));
        g.LineCap = CanvasLineCap.Round;
        Assert.True(g.IsPointInStroke(53, 50));
        Assert.False(g.IsPointInStroke(54, 54));
        g.LineCap = CanvasLineCap.Square;
        Assert.True(g.IsPointInStroke(54, 54));
        g.BeginPath();
        g.MoveTo(50, 50); // a lone moveTo draws nothing
        Assert.False(g.IsPointInStroke(50, 50));
    }

    [Fact]
    public void AClosedPathJoinsAtItsStartAndTheInsideIsNotStroked()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.LineWidth = 4;
        g.BeginPath();
        g.Rect(10, 10, 80, 80);
        Assert.True(g.IsPointInStroke(50, 10));
        Assert.False(g.IsPointInStroke(50, 50));
        Assert.True(g.IsPointInStroke(8.5, 8.5)); // the mitered corner at the start
        g.LineJoin = CanvasLineJoin.Bevel;
        Assert.False(g.IsPointInStroke(8.5, 8.5));
    }

    [Fact]
    public void APathArgumentIsStrokedWithTheCurrentLineStyleAndTransform()
    {
        (_, _, CanvasContext2D g) = Mounted();
        var circle = new CanvasPath();
        circle.Arc(50, 50, 30, 0, Math.PI * 2);
        g.LineWidth = 6;
        // the circle's left side, away from the open ends at angle 0
        Assert.True(g.IsPointInStroke(circle, 20, 50));
        Assert.True(g.IsPointInStroke(circle, 17.1, 50));
        Assert.False(g.IsPointInStroke(circle, 16.8, 50));
        Assert.True(g.IsPointInStroke(circle, 22.9, 50));
        Assert.False(g.IsPointInStroke(circle, 23.2, 50));
        Assert.False(g.IsPointInStroke(circle, 50, 50));
        g.Translate(100, 0);
        Assert.False(g.IsPointInStroke(circle, 20, 50));
        Assert.True(g.IsPointInStroke(circle, 120, 50));
    }

    // ---------------------------------------------------------------- focus rings

    private static (Harness H, FocusCanvas C, CanvasContext2D G) Focusable()
    {
        var h = new Harness();
        FocusCanvas c = h.Mount(new FocusCanvas());
        return (h, c, c.Surface.GetContext2D());
    }

    [Fact]
    public void DrawFocusIfNeededRecordsTheRingAndReportsTheBounds()
    {
        (Harness h, FocusCanvas c, CanvasContext2D g) = Focusable();
        h.Dom.Focus("#inner");
        g.BeginPath();
        g.Rect(10, 20, 30, 15);
        g.DrawFocusIfNeeded(c.Inner);
        CanvasCommand ring = h.Dom.CanvasCommands(c.Surface.Node)[^1];
        Assert.Equal(CanvasOp.DrawFocusIfNeeded, ring.Op);
        Assert.Equal(c.Inner.Node, (int)ring.A);
        Assert.Equal(1, ring.B); // focused
        Assert.Null(ring.Arg);
        Assert.Equal([10d, 20, 30, 15], ring.Numbers!);
        Assert.Equal(new DomRect(10, 20, 30, 15), g.GetFocusRingBounds(c.Inner.Node));
    }

    [Fact]
    public void DrawFocusIfNeededWithAPathUsesTheTransformedPathAndSaysWhenNotFocused()
    {
        (Harness h, FocusCanvas c, CanvasContext2D g) = Focusable();
        var path = new CanvasPath();
        path.Rect(0, 0, 10, 10);
        g.Translate(5, 5);
        g.DrawFocusIfNeeded(path, c.Inner);
        CanvasCommand ring = h.Dom.CanvasCommands(c.Surface.Node)[^1];
        Assert.Equal(0, ring.B); // nothing has focus
        Assert.NotNull(ring.Arg);
        Assert.Equal([5d, 5, 10, 10], ring.Numbers!);
    }

    [Fact]
    public void DrawFocusIfNeededIgnoresElementsOutsideTheCanvasAndEmptyPaths()
    {
        (Harness h, FocusCanvas c, CanvasContext2D g) = Focusable();
        g.BeginPath();
        g.Rect(0, 0, 5, 5);
        g.DrawFocusIfNeeded(c.Other);
        g.DrawFocusIfNeeded(c.Surface);
        g.BeginPath();
        g.DrawFocusIfNeeded(c.Inner); // empty path
        Assert.DoesNotContain(h.Dom.CanvasCommands(c.Surface.Node), x => x.Op == CanvasOp.DrawFocusIfNeeded);
        Assert.Empty(g.FocusRings);
        Assert.Throws<InvalidOperationException>(() => g.DrawFocusIfNeeded(new ElementRef()));
    }

    // ---------------------------------------------------------------- getContext settings

    [Fact]
    public void ContextAttributesHaveTheSpecDefaultsAndTheFirstCallWins()
    {
        var h = new Harness();
        Sketch s = h.Mount(new Sketch());
        CanvasContextSettings a = s.Surface.GetContext2D(new CanvasContextSettings { Alpha = false, WillReadFrequently = true, ColorSpace = CanvasColorSpace.DisplayP3 }).GetContextAttributes();
        Assert.False(a.Alpha);
        Assert.True(a.WillReadFrequently);
        Assert.False(a.Desynchronized);
        Assert.Equal(CanvasColorSpace.DisplayP3, a.ColorSpace);

        CanvasContext2D again = s.Surface.GetContext2D(new CanvasContextSettings { Alpha = true });
        Assert.False(again.GetContextAttributes().Alpha);
        s.Surface.GetContext2D().FillRect(0, 0, 1, 1);
        CanvasFrame frame = h.Dom.CanvasFrames(s.Surface.Node)[0];
        Assert.False(frame.Settings.Alpha);
        Assert.Equal(CanvasProtocol.Version, frame.Version);
        Assert.Equal(2, frame.Version);

        var plain = new Harness();
        Sketch p = plain.Mount(new Sketch());
        CanvasContextSettings d = p.Surface.GetContext2D().GetContextAttributes();
        Assert.Equal(new CanvasContextSettings(), d);
        Assert.True(d.Alpha);
        Assert.Equal(CanvasColorSpace.Srgb, d.ColorSpace);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Harness().Mount(new Sketch()).Surface.GetContext2D(new CanvasContextSettings { ColorSpace = (CanvasColorSpace)9 }));
    }

    // ---------------------------------------------------------------- toDataURL, toBlob

    [Fact]
    public async Task EncodingIsUnavailableOnTheReferenceDocument()
    {
        (_, Sketch s, _) = Mounted();
        await Assert.ThrowsAsync<CanvasUnavailableException>(() => s.Surface.ToDataUrlAsync());
        await Assert.ThrowsAsync<CanvasUnavailableException>(() => s.Surface.ToBlobAsync("image/jpeg", 0.5));
    }

    [Fact]
    public async Task EncodingAsksTheBackendWithANormalisedTypeAndQuality()
    {
        var h = new Harness();
        var host = new SpyHost(h.Dom);
        h.Context.CanvasHost = host;
        Sketch s = h.Mount(new Sketch());
        string url = await s.Surface.ToDataUrlAsync("IMAGE/JPEG", 0.8);
        Assert.Equal("data:image/jpeg;base64,AA==", url);
        Assert.Equal(("image/jpeg", 0.8), host.Requested);
        await s.Surface.ToDataUrlAsync("image/gif", 3);
        Assert.Equal(("image/png", (double?)null), host.Requested);
        CanvasBlob? blob = await s.Surface.ToBlobAsync("image/webp", 0.1);
        Assert.Equal("image/webp", blob!.Type);
        Assert.Equal([1], blob.Data);
    }

    [Fact]
    public async Task EncodingAnEmptyBitmapNeverAsksTheBackend()
    {
        var h = new Harness();
        var host = new SpyHost(h.Dom);
        h.Context.CanvasHost = host;
        Sketch s = h.Mount(new Sketch());
        s.W = 0;
        Assert.Equal("data:,", await s.Surface.ToDataUrlAsync());
        Assert.Null(await s.Surface.ToBlobAsync());
        Assert.Equal(0, host.Encodes);
    }

    [Fact]
    public async Task EncodingCommitsTheDrawingFirst()
    {
        var h = new Harness();
        var host = new SpyHost(h.Dom);
        h.Context.CanvasHost = host;
        Sketch s = h.Mount(new Sketch());
        CanvasContext2D g = s.Surface.GetContext2D();
        h.Context.Batch(() =>
        {
            g.FillRect(0, 0, 5, 5);
        });
        g.FillRect(1, 1, 1, 1);
        await g.ToDataUrlAsync();
        Assert.Equal(2, h.Dom.CanvasCommands(s.Surface.Node).Count(c => c.Op == CanvasOp.FillRect));
    }

    // ---------------------------------------------------------------- filter

    [Theory]
    [InlineData("none")]
    [InlineData("blur(5px)")]
    [InlineData("blur(0)")]
    [InlineData("brightness(1.5) contrast(120%) saturate(2)")]
    [InlineData("hue-rotate(90deg)")]
    [InlineData("hue-rotate(0)")]
    [InlineData("grayscale() sepia(50%)")]
    [InlineData("drop-shadow(2px 4px 6px #333)")]
    [InlineData("drop-shadow(red 2px 4px)")]
    [InlineData("drop-shadow(0 0 2px rgb(0 0 0 / 50%))")]
    [InlineData("url(#shadow) opacity(0.5)")]
    [InlineData("blur(calc(1px + 2px))")]
    public void AValidFilterIsAccepted(string value)
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.Filter = value;
        Assert.Equal(value, g.Filter);
    }

    [Theory]
    [InlineData("")]
    [InlineData("blur(5)")]
    [InlineData("blur(-2px)")]
    [InlineData("blur(5px")]
    [InlineData("brightness(-1)")]
    [InlineData("brightness(2px)")]
    [InlineData("hue-rotate(10px)")]
    [InlineData("hue-rotate(10)")]
    [InlineData("sparkle(3)")]
    [InlineData("blur(2px) nonsense")]
    [InlineData("drop-shadow(2px)")]
    [InlineData("drop-shadow(1px 2px 3px 4px)")]
    [InlineData("drop-shadow(1px red 2px)")]
    [InlineData("5px")]
    public void AnInvalidFilterIsIgnoredAndTheOldValueStays(string value)
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        g.Filter = "blur(1px)";
        g.Filter = value;
        Assert.Equal("blur(1px)", g.Filter);
        Assert.Equal(["blur(1px)"], Commands(h, s).Select(c => c.Text));
    }

    private sealed class SpyHost(ReferenceDocument inner) : ICanvasHost
    {
        public CanvasTextStyle Style { get; private set; }

        public (string Type, double? Quality) Requested { get; private set; }

        public int Encodes { get; private set; }

        public void SubmitCanvas(CanvasFrame frame) => ((ICanvasHost)inner).SubmitCanvas(frame);

        public TextMetrics? MeasureText(int node, string text, CanvasTextStyle style)
        {
            Style = style;
            return new TextMetrics { Width = text.Length };
        }

        public Task<string?> ToDataUrlAsync(int node, string type, double? quality)
        {
            Encodes++;
            Requested = (type, quality);
            return Task.FromResult<string?>("data:" + type + ";base64,AA==");
        }

        public Task<CanvasBlob?> ToBlobAsync(int node, string type, double? quality)
        {
            Encodes++;
            Requested = (type, quality);
            return Task.FromResult<CanvasBlob?>(new CanvasBlob(type, [1]));
        }
    }
}
