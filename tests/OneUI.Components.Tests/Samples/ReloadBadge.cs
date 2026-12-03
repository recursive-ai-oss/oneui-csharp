namespace OneUI.Components.Tests.Samples;

public partial class ReloadBadge
{
    [Param]
    public partial string Label { get; set; }

    [State]
    public partial int Clicks { get; set; }

    public ReloadBadge()
    {
        Label = "";
    }

    private void Bump() => Clicks++;
}
