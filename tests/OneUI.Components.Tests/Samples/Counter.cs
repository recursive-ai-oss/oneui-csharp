using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

public partial class Counter
{
    [State]
    public partial int Count { get; set; }

    private void Increment() => Count++;
}
