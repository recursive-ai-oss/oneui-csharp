using OneUI.Components;

namespace OneUI.AotSmoke;

/// <summary>Passes classes, a style, a bound attribute and a handler through a child component, for the smoke test.</summary>
public partial class SmokeForward
{
    [State]
    public partial string Mood { get; set; }

    [State]
    public partial int Clicks { get; set; }

    public SmokeForward() => Mood = "glad";
}
