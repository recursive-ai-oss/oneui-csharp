using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>Two nested scroll containers with an item in the inner one, a box that does not scroll and one with overflow hidden.</summary>
public partial class ScrollPane
{
    public ElementRef Outer { get; } = new();

    public ElementRef Inner { get; } = new();

    public ElementRef Item { get; } = new();

    public ElementRef Plain { get; } = new();

    public ElementRef Clipped { get; } = new();
}
