namespace OneUI.Components.Tests.Samples;

public partial class FwdPage
{
    [State]
    public partial bool Show { get; set; }

    [State]
    public partial string Tone { get; set; }

    [State]
    public partial string? Label { get; set; }

    [State]
    public partial bool Off { get; set; }

    [State]
    public partial string Opacity { get; set; }

    [State]
    public partial string Kind { get; set; }

    [State]
    public partial int Clicks { get; set; }

    [State]
    public partial int Keys { get; set; }

    [State]
    public partial string Text { get; set; }

    public FwdPage()
    {
        Show = true;
        Tone = "calm";
        Label = "Go now";
        Opacity = "1";
        Kind = "primary";
        Text = "";
    }
}
