using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>Labels, a checkbox and a button, for activation behaviour.</summary>
public partial class Labels
{
    [State]
    public partial bool Agree { get; set; }

    [State]
    public partial bool Wrapped { get; set; }

    [State]
    public partial int Presses { get; set; }

    [State]
    public partial bool Locked { get; set; }
}
