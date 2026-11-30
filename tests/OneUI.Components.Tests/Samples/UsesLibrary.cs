using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>An app component that uses components declared in another assembly.</summary>
public partial class UsesLibrary
{
    [State]
    public partial string Title { get; set; }

    [State]
    public partial bool Raised { get; set; }

    [State]
    public partial string Tint { get; set; }

    public UsesLibrary()
    {
        Title = "Hello";
        Tint = "red";
    }
}
