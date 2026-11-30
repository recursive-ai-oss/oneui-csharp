using OneUI.Components;

namespace OneUI.AotSmoke;

/// <summary>A markup component for the smoke test: it exercises generated code that must survive trimming and ahead-of-time compilation.</summary>
public partial class SmokeList
{
    [State]
    public partial string Draft { get; set; }

    [State]
    public partial List<string> Items { get; set; }

    public SmokeList()
    {
        Draft = "";
        Items = [];
    }

    private void Add()
    {
        Items = [.. Items, Draft];
        Draft = "";
    }

    private void Remove(string item) => Items = [.. Items.Where(i => i != item)];
}
