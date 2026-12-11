using OneUI.Components;

public partial class Counter
{
    [State]
    public partial int Count { get; set; }

    private string Label => Count > 9 ? "That's a lot" : "Keep going";

    private void Increment() => Count++;
}
