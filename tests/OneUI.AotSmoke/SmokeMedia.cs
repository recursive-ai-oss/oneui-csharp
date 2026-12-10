using OneUI.Components;

namespace OneUI.AotSmoke;

/// <summary>A video asked for picture-in-picture, and dialog events bound in markup, for the smoke test.</summary>
public partial class SmokeMedia
{
    [State]
    public partial string Log { get; set; }

    public ElementRef Video { get; } = new();

    public SmokeMedia() => Log = "";
}
