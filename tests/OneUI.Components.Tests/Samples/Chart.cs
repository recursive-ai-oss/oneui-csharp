using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>An inline SVG chart whose attributes follow state.</summary>
public partial class Chart
{
    [State]
    public partial List<int> Values { get; set; }

    [State]
    public partial string Stroke { get; set; }

    public Chart()
    {
        Values = [5, 12, 8];
        Stroke = "black";
    }

    private string Points => string.Join(' ', Values.Select((v, i) => (i * 10) + "," + (20 - v)));
}
