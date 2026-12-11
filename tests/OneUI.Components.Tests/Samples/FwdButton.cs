namespace OneUI.Components.Tests.Samples;

/// <summary>A component that passes the attributes its parent writes on its tag to its button.</summary>
public partial class FwdButton
{
    [Param]
    public partial string Variant { get; set; }

    [State]
    public partial string Color { get; set; }

    public int Presses { get; private set; }

    public FwdButton()
    {
        Variant = "primary";
        Color = "red";
    }

    private void Pressed() => Presses++;
}
