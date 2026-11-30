namespace OneUI.Components.Tests.Samples;

public partial class Page
{
    [State]
    public partial string Heading { get; set; }

    [State]
    public partial int Count { get; set; }

    public Page() => Heading = "Hello";
}
