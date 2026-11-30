using OneUI.Components;

namespace OneUI.TestLibrary;

/// <summary>A titled box with a body slot and a footer slot, styled by its own stylesheet.</summary>
public partial class LibCard
{
    /// <summary>The heading text.</summary>
    [Param(Required = true)]
    public partial string Heading { get; set; }

    /// <summary>Whether the card is drawn raised.</summary>
    [Param]
    public partial bool Raised { get; set; }
}
