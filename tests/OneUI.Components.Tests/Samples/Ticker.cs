using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>Starts timers from code and shows what they did.</summary>
public partial class Ticker
{
    [State]
    public partial int Ticks { get; set; }

    [State]
    public partial string Label { get; set; }

    public Ticker() => Label = "";

    public IDisposable? Handle { get; private set; }

    public void StartInterval(TimeSpan every) => Handle = SetInterval(every, () =>
    {
        Ticks++;
        Label = "tick" + Ticks;
    });

    public void StartTimeout(TimeSpan after) => Handle = SetTimeout(after, () => Label = "done");
}
