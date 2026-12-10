using OneUI.Canvas;
using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>A canvas whose bitmap width is state, with a button that draws a bar chart in one click.</summary>
public partial class Sketch
{
    [State]
    public partial int W { get; set; }

    public ElementRef Surface { get; } = new();

    public int Frames { get; private set; }

    public Sketch() => W = 200;

    protected override void OnMounted() => Frames++;

    private void Draw()
    {
        CanvasContext2D g = Surface.GetContext2D();
        g.FillStyle = "#2563eb";
        for (int i = 0; i < 4; i++)
        {
            g.FillRect(10 + i * 40, 100 - i * 20, 30, i * 20 + 10);
        }

        g.Font = "12px sans-serif";
        g.FillText("sales", 10, 14);
    }
}
