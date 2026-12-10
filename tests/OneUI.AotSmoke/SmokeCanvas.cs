using OneUI.Canvas;
using OneUI.Components;

namespace OneUI.AotSmoke;

/// <summary>A canvas component for the smoke test: drawing, a Path2D from SVG data and a gradient must survive trimming and ahead-of-time compilation.</summary>
public partial class SmokeCanvas
{
    [State]
    public partial int W { get; set; }

    public ElementRef Surface { get; } = new();

    public SmokeCanvas() => W = 120;

    public void Paint()
    {
        CanvasContext2D g = Surface.GetContext2D();
        CanvasGradient gradient = CanvasGradient.Linear(0, 0, 120, 0);
        gradient.AddColorStop(0, "#2563eb");
        gradient.AddColorStop(1, "#7c3aed");
        g.FillStyle = gradient;
        g.RoundRect(4, 4, 112, 72, 8);
        g.Fill();
        g.StrokeStyle = "white";
        g.Stroke(new CanvasPath("M10 40 C 30 10 60 70 110 40"));
        g.Font = "14px sans-serif";
        g.FontKerning = CanvasFontKerning.None;
        g.Lang = "en";
        g.Filter = "blur(0)";
        g.FillText("smoke", 12, 24);
        gradient.AddColorStop(0.5, "#ffffff"); // a stop after assignment is recorded as an update
        g.RoundRect(8, 8, 40, 20, [new CanvasCornerRadius(10, 4)]);
    }
}
