using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>A canvas with a focusable button as fallback content, and a button outside it.</summary>
public partial class FocusCanvas
{
    public ElementRef Surface { get; } = new();

    public ElementRef Inner { get; } = new();

    public ElementRef Other { get; } = new();
}
