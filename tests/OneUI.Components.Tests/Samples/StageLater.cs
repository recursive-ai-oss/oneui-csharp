namespace OneUI.Components.Tests.Samples;

/// <summary>Mounts typed elements later, inside a conditional and a list.</summary>
public partial class StageLater
{
    [State]
    public partial bool Shown { get; set; }

    [State]
    public partial List<int> Ids { get; set; }

    public int Readies { get; set; }

    public double Seconds { get; set; }

    public StageLater()
    {
        Ids = [];
    }

    private void OnReady() => Readies++;

    private void OnTime(TimeEventArgs a) => Seconds = a.Seconds;
}
