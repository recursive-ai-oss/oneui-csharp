using OneUI.Canvas;
using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

/// <summary>A host replays whole frames, so their order has to show a canvas source as it was when it was read.</summary>
public class CanvasSourceOrderTests
{
    private sealed class Recorder : ICanvasHost
    {
        public List<CanvasFrame> Frames { get; } = [];

        public void SubmitCanvas(CanvasFrame frame) => Frames.Add(frame);

        public TextMetrics? MeasureText(int node, string text, CanvasTextStyle style) => null;
    }

    private readonly Harness _h = new();
    private readonly Recorder _host = new();
    private readonly CanvasContext2D _a;
    private readonly CanvasContext2D _b;
    private readonly ElementRef _source;

    public CanvasSourceOrderTests()
    {
        Sketch first = _h.Mount(new Sketch());
        _source = first.Surface;
        _a = first.Surface.GetContext2D();
        _b = _h.Mount(new Sketch()).Surface.GetContext2D();
        _h.Context.CanvasHost = _host;
    }

    private string Sent() => string.Join(" ", _host.Frames.Select(f =>
        (f.Node == _a.Node ? "A" : "B") + "[" + string.Join(",", f.Commands.Select(c => c.Op)) + "]"));

    [Fact]
    public void TheSourceIsSentBeforeTheDrawAndLaterDrawingAfterIt()
    {
        _h.Context.Batch(() =>
        {
            _b.Reset();
            _a.FillRect(0, 0, 10, 10);
            _b.DrawImage(CanvasImageSource.FromElement(_source), 20, 20);
            _a.ClearRect(0, 0, 10, 10);
        });

        Assert.Equal("B[Reset] A[FillRect] B[DrawImage] A[ClearRect]", Sent());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APatternOfAWaitingCanvasIsSentAfterIt(bool stroke)
    {
        _h.Context.Batch(() =>
        {
            _b.Save();
            _a.FillRect(0, 0, 10, 10);
            var pattern = new CanvasPattern(CanvasImageSource.FromElement(_source));
            if (stroke)
            {
                _b.StrokeStyle = pattern;
            }
            else
            {
                _b.FillStyle = pattern;
            }
        });

        Assert.Equal("B[Save] A[FillRect] B[" + (stroke ? "SetStrokeStyle" : "SetFillStyle") + "]", Sent());
    }

    [Fact]
    public void ACanvasDrawnIntoItselfReadsWhatCameBefore()
    {
        _h.Context.Batch(() =>
        {
            _a.FillRect(0, 0, 10, 10);
            _a.DrawImage(CanvasImageSource.FromElement(_source), 20, 20);
        });

        Assert.Equal("A[FillRect] A[DrawImage]", Sent());
    }
}
