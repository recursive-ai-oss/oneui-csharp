using OneUI.Canvas;
using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class CanvasTests
{
    private static (Harness H, Sketch S, CanvasContext2D G) Mounted()
    {
        var h = new Harness();
        Sketch s = h.Mount(new Sketch());
        return (h, s, s.Surface.GetContext2D());
    }

    [Fact]
    public void CommandsAreRecordedInCallOrderAndSentWithTheBatch()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        int node = s.Surface.Node;
        Assert.Empty(h.Dom.CanvasFrames(node)); // creating the element and its size attributes sends no frame
        int before = h.Dom.Commits.Count;

        h.Context.Batch(() =>
        {
            g.FillStyle = "red";
            g.FillRect(1, 2, 3, 4);
            g.BeginPath();
            g.MoveTo(0, 0);
            g.LineTo(10, 10);
            g.Stroke();
        });

        CanvasFrame frame = Assert.Single(h.Dom.CanvasFrames(node));
        Assert.Equal(before, h.Dom.Commits.Count); // canvas drawing does not use a change set
        Assert.Equal(
            [CanvasOp.SetFillStyle, CanvasOp.FillRect, CanvasOp.BeginPath, CanvasOp.MoveTo, CanvasOp.LineTo, CanvasOp.Stroke],
            frame.Commands.Select(c => c.Op));
        Assert.Equal("red", ((CanvasPaint)frame.Commands[0].Arg!).Color);
        Assert.Equal((1d, 2d, 3d, 4d), (frame.Commands[1].A, frame.Commands[1].B, frame.Commands[1].C, frame.Commands[1].D));
        Assert.True(frame.Reset);
        Assert.Equal((200, 120), (frame.Width, frame.Height));
    }

    [Fact]
    public void AClickThatDrawsManyShapesSendsOneFrameAndIdleSendsNone()
    {
        (Harness h, Sketch s, _) = Mounted();
        int node = s.Surface.Node;
        h.Dom.Click("button");
        Assert.Single(h.Dom.CanvasFrames(node));
        Assert.Equal(1 + 4 + 1 + 1, h.Dom.CanvasFrames(node)[0].Commands.Count); // fill style, four bars, font, text
        h.Context.Commit();
        h.Context.Commit();
        Assert.Single(h.Dom.CanvasFrames(node));
    }

    [Fact]
    public void FramesContinueOnTheBitmapUntilItIsReplaced()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        int node = s.Surface.Node;
        g.FillRect(0, 0, 5, 5);
        g.FillRect(1, 1, 5, 5);
        IReadOnlyList<CanvasFrame> frames = h.Dom.CanvasFrames(node);
        Assert.Equal(2, frames.Count);
        Assert.True(frames[0].Reset);
        Assert.False(frames[1].Reset);
        Assert.Equal(2, h.Dom.CanvasCommands(node).Count);
    }

    [Fact]
    public void ChangingTheSizeReplacesTheBitmapAndResetsState()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        int node = s.Surface.Node;
        g.Save();
        g.Translate(5, 5);
        g.LineWidth = 7;
        g.BeginPath();
        g.MoveTo(1, 1);
        g.FillRect(0, 0, 1, 1);

        s.W = 321; // bound in markup: the same effect as g.Width = 321
        Assert.Equal(321, g.Width);
        Assert.Equal(120, g.Height);
        Assert.Equal(CanvasMatrix.Identity, g.GetTransform());
        Assert.Equal(1, g.LineWidth);
        g.Restore(); // the stack was cleared, so this does nothing
        g.FillRect(0, 0, 2, 2);

        IReadOnlyList<CanvasFrame> frames = h.Dom.CanvasFrames(node);
        CanvasFrame reset = frames[^2];
        Assert.True(reset.Reset);
        Assert.Equal(321, reset.Width);
        Assert.Empty(reset.Commands);
        Assert.False(frames[^1].Reset);
        Assert.Single(h.Dom.CanvasCommands(node)); // everything before the replacement is gone
    }

    [Fact]
    public void SettingTheSameSizeStillClearsTheBitmap()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        g.FillRect(0, 0, 5, 5);
        g.Width = 200;
        Assert.True(h.Dom.CanvasFrames(s.Surface.Node)[^1].Reset);
        Assert.Empty(h.Dom.CanvasCommands(s.Surface.Node));
    }

    [Theory]
    [InlineData("300", 300)]
    [InlineData(" +42", 42)]
    [InlineData("12.5", 12)]
    [InlineData("abc", 150)]
    [InlineData("-3", 150)]
    [InlineData("99999999999", 150)]
    [InlineData(null, 150)]
    public void SizeAttributesFollowTheNonNegativeIntegerRules(string? value, int expected)
    {
        var h = new Harness();
        int node = h.Context.CreateElement("canvas");
        if (value is not null)
        {
            h.Context.SetAttribute(node, "height", value);
        }

        Assert.Equal(expected, h.Context.GetCanvas2D(node).Height);
    }

    [Fact]
    public void SaveAndRestoreKeepAndReturnState()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.LineWidth = 3;
        g.FillStyle = "green";
        g.Translate(10, 20);
        g.Save();
        g.LineWidth = 9;
        g.FillStyle = "blue";
        g.Scale(2, 2);
        Assert.Equal(new CanvasMatrix(2, 0, 0, 2, 10, 20), g.GetTransform());
        g.Restore();
        Assert.Equal(3, g.LineWidth);
        Assert.Equal("green", g.FillStyle.Color);
        Assert.Equal(new CanvasMatrix(1, 0, 0, 1, 10, 20), g.GetTransform());
    }

    [Fact]
    public void RestoreOnAnEmptyStackRecordsNothing()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        g.Restore();
        g.Save();
        g.Restore();
        g.Restore();
        Assert.Equal([CanvasOp.Save, CanvasOp.Restore], h.Dom.CanvasCommands(s.Surface.Node).Select(c => c.Op));
    }

    [Fact]
    public void InvalidValuesAreIgnoredAsTheSpecificationSays()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        g.LineWidth = -1;
        g.LineWidth = double.NaN;
        g.GlobalAlpha = 2;
        g.GlobalAlpha = double.NaN;
        g.MiterLimit = 0;
        g.ShadowBlur = -1;
        g.Font = "  ";
        g.SetLineDash(1, -2);
        g.Translate(double.PositiveInfinity, 0);
        g.FillRect(double.NaN, 0, 1, 1);
        g.FillText("x", 0, 0, 0);
        Assert.Equal(1, g.LineWidth);
        Assert.Equal(1, g.GlobalAlpha);
        Assert.Equal(10, g.MiterLimit);
        Assert.Equal("10px sans-serif", g.Font);
        Assert.Empty(g.GetLineDash());
        Assert.Empty(h.Dom.CanvasCommands(s.Surface.Node));
    }

    [Fact]
    public void AnOddDashListIsRepeated()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        g.SetLineDash(5, 2, 1);
        Assert.Equal([5d, 2, 1, 5, 2, 1], g.GetLineDash());
        Assert.Equal([5d, 2, 1, 5, 2, 1], h.Dom.CanvasCommands(s.Surface.Node)[0].Numbers!);
    }

    [Fact]
    public void GradientsAndPatternsAreCopiedWhenAssigned()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        CanvasGradient gradient = CanvasGradient.Linear(0, 0, 100, 0);
        gradient.AddColorStop(0, "red");
        g.FillStyle = gradient;
        gradient.AddColorStop(1, "blue"); // after assignment: not part of the recorded style
        var paint = (CanvasPaint)h.Dom.CanvasCommands(s.Surface.Node)[0].Arg!;
        Assert.Single(paint.Gradient!.ColorStops);
        Assert.Equal(CanvasGradientKind.Linear, paint.Gradient.Kind);
        Assert.Throws<ArgumentOutOfRangeException>(() => gradient.AddColorStop(1.5, "red"));
        Assert.Throws<ArgumentOutOfRangeException>(() => CanvasGradient.Radial(0, 0, -1, 0, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => CanvasGradient.Linear(0, double.NaN, 0, 0));
    }

    [Fact]
    public void DrawImageRecordsTheSpecificationsThreeForms()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        var src = CanvasImageSource.FromUrl("logo.png");
        g.DrawImage(src, 1, 2);
        g.DrawImage(src, 1, 2, 3, 4);
        g.DrawImage(src, 1, 2, 3, 4, 5, 6, 7, 8);
        Assert.Equal([2, 4, 8], h.Dom.CanvasCommands(s.Surface.Node).Select(c => c.Numbers!.Length));
        Assert.Throws<InvalidOperationException>(() => CanvasImageSource.FromElement(new ElementRef()));
    }

    [Fact]
    public void DrawImageFromAnotherCanvasNamesTheElement()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        g.DrawImage(CanvasImageSource.FromElement(s.Surface), 0, 0);
        var src = (CanvasImageSource)h.Dom.CanvasCommands(s.Surface.Node)[0].Arg!;
        Assert.Equal(CanvasImageSourceKind.Element, src.Kind);
        Assert.Equal(s.Surface.Node, src.Node);
    }

    [Fact]
    public void ImageDataIsCopiedOnPutAndValidated()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        var data = new ImageData(2, 2);
        data.Data[0] = 255;
        g.PutImageData(data, 3, 4);
        data.Data[0] = 0;
        var sent = (ImageData)h.Dom.CanvasCommands(s.Surface.Node)[0].Arg!;
        Assert.Equal(255, sent.Data[0]);
        Assert.Equal(16, sent.Data.Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageData(0, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageData(new byte[10], 2));
        Assert.Equal(3, new ImageData(new byte[24], 2).Height);
        Assert.Throws<ArgumentOutOfRangeException>(() => g.GetImageData(0, 0, 0, 5));
    }

    [Fact]
    public void ReadingPixelsAsksTheBackendAndSaysSoWhenItCannot()
    {
        (_, _, CanvasContext2D g) = Mounted();
        Assert.Throws<CanvasUnavailableException>(() => g.GetImageData(0, 0, 4, 4));
        var noHost = new UiContext(new NullSink());
        CanvasContext2D bare = noHost.GetCanvas2D(noHost.CreateElement("canvas"));
        Assert.Throws<CanvasUnavailableException>(() => bare.GetImageData(0, 0, 1, 1));
        Assert.Throws<CanvasUnavailableException>(() => bare.MeasureText("x"));
    }

    [Fact]
    public void MeasureTextUsesTheReferenceApproximation()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.Font = "bold 20px serif";
        Assert.Equal(60, g.MeasureText("12345").Width, 6);
    }

    [Fact]
    public void WithoutAHostDrawingIsAcceptedAndDropped()
    {
        var ctx = new UiContext(new NullSink());
        int canvas = ctx.CreateElement("canvas");
        CanvasContext2D g = ctx.GetCanvas2D(canvas);
        g.FillRect(0, 0, 1, 1);
        g.FillRect(0, 0, 1, 1);
        ctx.Commit(); // nothing accumulates and nothing throws
    }

    [Fact]
    public void ARemovedCanvasHasNoContextAndDrawsNothing()
    {
        var h = new Harness();
        Sketch s = h.Mount(new Sketch());
        CanvasContext2D g = s.Surface.GetContext2D();
        int node = s.Surface.Node;
        h.Context.BeginBatch();
        g.FillRect(0, 0, 1, 1);
        h.Context.Unmount(s);
        h.Context.EndBatch();
        Assert.Empty(h.Dom.CanvasFrames(node));
        Assert.Throws<InvalidOperationException>(() => h.Context.GetCanvas2D(node));
        Assert.Throws<InvalidOperationException>(() => s.Surface.GetContext2D());
    }

    [Fact]
    public void OnlyCanvasElementsHaveAContext()
    {
        var h = new Harness();
        int div = h.Context.CreateElement("div");
        Assert.Throws<InvalidOperationException>(() => h.Context.GetCanvas2D(div));
    }

    [Fact]
    public void PathsAreRecordedAndSnapshotted()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        var p = new CanvasPath();
        p.MoveTo(0, 0);
        p.LineTo(10, 0);
        g.Fill(p);
        p.LineTo(10, 10); // later edits do not change what was recorded
        g.Stroke(p);
        IReadOnlyList<CanvasCommand> cmds = h.Dom.CanvasCommands(s.Surface.Node);
        Assert.Equal(2, ((CanvasPath)cmds[0].Arg!).Segments.Count);
        Assert.Equal(3, ((CanvasPath)cmds[1].Arg!).Segments.Count);
        Assert.Throws<InvalidOperationException>(() => ((CanvasPath)cmds[0].Arg!).LineTo(1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.Arc(0, 0, -1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => g.Ellipse(0, 0, 1, -1, 0, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => g.RoundRect(0, 0, 1, 1, -2));
    }

    [Fact]
    public void SvgPathDataBuildsTheSameOperationsAsCalls()
    {
        var p = new CanvasPath("M10 10 h 80 v 80 H 10 Z m 5 5 l 1 1");
        Assert.Equal(
            [CanvasOp.MoveTo, CanvasOp.LineTo, CanvasOp.LineTo, CanvasOp.LineTo, CanvasOp.ClosePath, CanvasOp.MoveTo, CanvasOp.LineTo],
            p.Segments.Select(c => c.Op));
        Assert.Equal((90d, 10d), (p.Segments[1].A, p.Segments[1].B));
        Assert.Equal((90d, 90d), (p.Segments[2].A, p.Segments[2].B));
        Assert.Equal((15d, 15d), (p.Segments[5].A, p.Segments[5].B)); // after z the current point is the subpath start
        Assert.Equal((16d, 16d), (p.Segments[6].A, p.Segments[6].B));
    }

    [Fact]
    public void SvgPathCurvesSmoothSegmentsAndImplicitRepeats()
    {
        var p = new CanvasPath("M0,0 C 1,1 2,2 3,3 S 5,5 6,6 Q 7,7 8,8 T 10,10 20,20");
        Assert.Equal(
            [CanvasOp.MoveTo, CanvasOp.BezierCurveTo, CanvasOp.BezierCurveTo, CanvasOp.QuadraticCurveTo, CanvasOp.QuadraticCurveTo, CanvasOp.QuadraticCurveTo],
            p.Segments.Select(c => c.Op));
        Assert.Equal((4d, 4d), (p.Segments[2].A, p.Segments[2].B)); // reflection of the previous control point (2,2) about (3,3)
        Assert.Equal((9d, 9d), (p.Segments[4].A, p.Segments[4].B));
        Assert.Equal((11d, 11d), (p.Segments[5].A, p.Segments[5].B));
        Assert.Equal(CanvasOp.LineTo, new CanvasPath("M 1 1 2 2").Segments[1].Op); // extra pairs after M are lineto
    }

    [Fact]
    public void SvgArcsBecomeEllipsesWithTheirFlagsRead()
    {
        var p = new CanvasPath("M0 0 A 10 10 0 0110 10");
        CanvasCommand e = p.Segments[1];
        Assert.Equal(CanvasOp.Ellipse, e.Op);
        Assert.Equal(0, e.Numbers![0], 6); // centre (0, 10): clockwise from the top of that circle to its right side
        Assert.Equal(10, e.Numbers[1], 6);
        Assert.Equal(10, e.Numbers[2], 6);
        Assert.Equal(0, e.Numbers[7]); // sweep flag 1: clockwise
        Assert.Equal(CanvasOp.LineTo, new CanvasPath("M0 0 A 0 5 0 0 0 4 4").Segments[1].Op); // zero radius is a line
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void EmptySvgDataIsAnEmptyPathAndValid(string d)
    {
        Assert.True(CanvasPath.TryParse(d, out CanvasPath p));
        Assert.True(p.IsEmpty);
    }

    [Theory]
    [InlineData("L 1 1")]
    [InlineData("M 1")]
    [InlineData("M 0 0 L 1 x")]
    [InlineData("M 0 0 X")]
    [InlineData("M 0 0 A 1 1 0 2 0 1 1")]
    [InlineData("M 0 0 Z 5")]
    public void InvalidSvgDataIsRejectedStrictlyAndKeepsTheValidPrefixOtherwise(string d)
    {
        Assert.False(CanvasPath.TryParse(d, out CanvasPath strict));
        var lenient = new CanvasPath(d);
        Assert.Equal(strict.Segments.Count, lenient.Segments.Count);
        if (d.StartsWith("M 0 0", StringComparison.Ordinal))
        {
            Assert.Equal(CanvasOp.MoveTo, lenient.Segments[0].Op);
        }
        else
        {
            Assert.True(lenient.IsEmpty || d == "M 1");
        }
    }

    [Fact]
    public void PointInPathFollowsTheFillRulesAndTheTransformInForceWhenTheShapeWasAdded()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.BeginPath();
        g.Rect(0, 0, 100, 100);
        g.Rect(25, 25, 50, 50); // same direction: the inner square has winding 2
        Assert.True(g.IsPointInPath(50, 50));
        Assert.False(g.IsPointInPath(50, 50, CanvasFillRule.EvenOdd));
        Assert.True(g.IsPointInPath(10, 10, CanvasFillRule.EvenOdd));
        Assert.False(g.IsPointInPath(150, 50));
        Assert.False(g.IsPointInPath(double.NaN, 0));

        g.BeginPath();
        g.Translate(200, 0);
        g.Rect(0, 0, 10, 10); // added at translate(200, 0): lies at x 200..210 in bitmap space
        g.ResetTransform();
        Assert.True(g.IsPointInPath(205, 5));
        Assert.False(g.IsPointInPath(5, 5));
    }

    [Fact]
    public void PointInPathCoversArcsCurvesAndRoundedRectangles()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.BeginPath();
        g.Arc(50, 50, 40, 0, Math.PI * 2);
        Assert.True(g.IsPointInPath(50, 50));
        Assert.True(g.IsPointInPath(85, 50));
        Assert.False(g.IsPointInPath(95, 50));

        g.BeginPath();
        g.Arc(50, 50, 40, 0, Math.PI); // half disc below the centre line, closed by the fill
        Assert.True(g.IsPointInPath(50, 70));
        Assert.False(g.IsPointInPath(50, 30));

        g.BeginPath();
        g.RoundRect(0, 0, 100, 100, 30);
        Assert.True(g.IsPointInPath(50, 50));
        Assert.False(g.IsPointInPath(2, 2)); // the corner is cut away
        Assert.True(g.IsPointInPath(30, 30));

        g.BeginPath();
        g.MoveTo(0, 0);
        g.BezierCurveTo(0, 100, 100, 100, 100, 0);
        Assert.True(g.IsPointInPath(50, 50));
        Assert.False(g.IsPointInPath(50, 90));

        g.BeginPath();
        g.MoveTo(0, 0);
        g.ArcTo(100, 0, 100, 100, 20);
        g.LineTo(100, 100);
        g.LineTo(0, 100);
        Assert.True(g.IsPointInPath(50, 50));
        Assert.False(g.IsPointInPath(99, 1)); // the corner at (100, 0) is rounded off
    }

    [Fact]
    public void PointInPathWorksOnAPath2DWithTheCurrentTransform()
    {
        (_, _, CanvasContext2D g) = Mounted();
        var p = new CanvasPath("M0 0 h10 v10 h-10 z");
        Assert.True(p.Contains(5, 5));
        g.Scale(2, 2);
        Assert.True(g.IsPointInPath(p, 15, 15));
        Assert.False(g.IsPointInPath(p, 25, 5));
        var moved = new CanvasPath();
        moved.AddPath(p, new CanvasMatrix(1, 0, 0, 1, 100, 0));
        Assert.True(moved.Contains(105, 5));
        Assert.False(moved.Contains(5, 5));
    }

    [Fact]
    public void PointInStrokeUsesTheLineWidth()
    {
        (_, _, CanvasContext2D g) = Mounted();
        g.LineWidth = 10;
        g.BeginPath();
        g.MoveTo(0, 50);
        g.LineTo(100, 50);
        Assert.True(g.IsPointInStroke(50, 54));
        Assert.False(g.IsPointInStroke(50, 60));
        Assert.False(g.IsPointInStroke(120, 50));
    }

    [Fact]
    public void RoundRectLimitsRadiiAndKeepsCornersWhenFlipped()
    {
        var p = new CanvasPath();
        p.RoundRect(0, 0, 10, 10, 20);
        CanvasCommand c = p.Segments[0];
        Assert.Equal(CanvasOp.RoundRect, c.Op);
        Assert.Equal(5, c.Numbers![0], 6); // two radii of 20 on a side of 10 scale to 5
        var q = new CanvasPath();
        q.RoundRect(10, 10, -10, -10, 1, 2, 3, 4);
        Assert.Equal((0d, 0d, 10d, 10d), (q.Segments[0].A, q.Segments[0].B, q.Segments[0].C, q.Segments[0].D));
        Assert.Throws<ArgumentOutOfRangeException>(() => q.RoundRect(0, 0, 1, 1, 1, 2, 3, 4, 5));
    }

    [Fact]
    public void ADirectionAndTextStateAreRecordedAsSpecNames()
    {
        (Harness h, Sketch s, CanvasContext2D g) = Mounted();
        g.TextAlign = CanvasTextAlign.Center;
        g.TextBaseline = CanvasTextBaseline.Middle;
        g.Direction = CanvasDirection.Rtl;
        g.GlobalCompositeOperation = CanvasCompositeOperation.ColorDodge;
        g.LineCap = CanvasLineCap.Round;
        g.LineJoin = CanvasLineJoin.Bevel;
        g.ImageSmoothingQuality = CanvasSmoothingQuality.High;
        g.TextAlign = (CanvasTextAlign)99; // not a member: ignored
        Assert.Equal(
            ["center", "middle", "rtl", "color-dodge", "round", "bevel", "high"],
            h.Dom.CanvasCommands(s.Surface.Node).Select(c => c.Text));
    }

    private sealed class NullSink : IChangeSink
    {
        public void Apply(ChangeSet changes)
        {
        }
    }
}
