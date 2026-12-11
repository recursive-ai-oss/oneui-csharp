using OneUI.Components;

namespace OneUI.AotSmoke;

/// <summary>A component that passes its tag's attributes to its button, for the smoke test.</summary>
public partial class SmokeForwardTarget
{
    [Param]
    public partial string Tone { get; set; }

    public int Presses { get; private set; }

    public SmokeForwardTarget() => Tone = "calm";

    private void Count() => Presses++;
}
