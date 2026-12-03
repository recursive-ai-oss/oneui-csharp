using System.Collections.Generic;

namespace OneUI.Components.Tests.Samples;

public partial class ReloadPanel
{
    [State]
    public partial int Count { get; set; }

    [State]
    public partial string Text { get; set; }

    [State]
    public partial bool Show { get; set; }

    [State]
    public partial string Tone { get; set; }

    [State]
    public partial List<string> People { get; set; }

    public ReloadPanel()
    {
        Text = "";
        Tone = "calm";
        People = ["ann", "bo"];
    }

    private void Increment() => Count++;

    private void Reset() => Count = 0;
}
