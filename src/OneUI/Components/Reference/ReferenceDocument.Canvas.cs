using System.Globalization;
using OneUI.Canvas;

namespace OneUI.Components.Reference;

public sealed partial class ReferenceDocument
{
    private readonly Dictionary<int, List<CanvasFrame>> _canvasFrames = [];

    /// <summary>The frames a canvas has received, oldest first (an empty list for a canvas that was never drawn on). Tests read what a component drew from here.</summary>
    /// <param name="node">The canvas node id.</param>
    /// <returns>The frames.</returns>
    public IReadOnlyList<CanvasFrame> CanvasFrames(int node) => _canvasFrames.TryGetValue(node, out List<CanvasFrame>? list) ? list : [];

    /// <summary>The commands a canvas has received since its bitmap was last replaced, in order: what is on the canvas, as a list of calls.</summary>
    /// <param name="node">The canvas node id.</param>
    /// <returns>The commands.</returns>
    public IReadOnlyList<CanvasCommand> CanvasCommands(int node)
    {
        var result = new List<CanvasCommand>();
        foreach (CanvasFrame f in CanvasFrames(node))
        {
            if (f.Reset)
            {
                result.Clear();
            }

            result.AddRange(f.Commands);
        }

        return result;
    }

    /// <inheritdoc/>
    void ICanvasHost.SubmitCanvas(CanvasFrame frame)
    {
        if (!_canvasFrames.TryGetValue(frame.Node, out List<CanvasFrame>? list))
        {
            _canvasFrames[frame.Node] = list = [];
        }

        list.Add(frame);
    }

    /// <summary>
    /// An approximation for tests: every UTF-16 unit is 0.6 em wide, ascent 0.8 em and descent 0.2 em, the em being the first pixel size in
    /// the font string (10 when there is none). Letter and word spacing and alignment are ignored.
    /// </summary>
    /// <param name="node">The canvas node.</param>
    /// <param name="text">The text.</param>
    /// <param name="style">The text state.</param>
    /// <returns>The metrics.</returns>
    TextMetrics? ICanvasHost.MeasureText(int node, string text, CanvasTextStyle style)
    {
        double em = 10;
        foreach (string token in style.Font.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string t = token.Split('/')[0];
            if (t.EndsWith("px", StringComparison.Ordinal) && double.TryParse(t.AsSpan(0, t.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out double px) && px > 0)
            {
                em = px;
                break;
            }
        }

        double width = text.Length * 0.6 * em;
        return new TextMetrics
        {
            Width = width,
            ActualBoundingBoxRight = width,
            ActualBoundingBoxAscent = 0.8 * em,
            ActualBoundingBoxDescent = 0.2 * em,
            FontBoundingBoxAscent = 0.8 * em,
            FontBoundingBoxDescent = 0.2 * em,
            EmHeightAscent = 0.8 * em,
            EmHeightDescent = 0.2 * em,
        };
    }

    // The reference document keeps no pixels, so pixel reads are not available; the interface default answers null.
}
