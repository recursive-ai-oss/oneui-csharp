namespace OneUI.Components.Tests.Samples;

public partial class Badge
{
    [Param(Required = true)]
    public partial string Label { get; set; }

    [Param]
    public partial string Kind { get; set; }

    public Badge()
    {
        Label = "";
        Kind = "plain";
    }
}
