using OneUI.Components;

namespace OneUI.AotSmoke;

/// <summary>Uses components from another assembly, an inline SVG and an element reference, for the ahead-of-time smoke run.</summary>
public partial class SmokeIcons
{
    [State]
    public partial string Tint { get; set; }

    public ElementRef Field { get; } = new();

    public SmokeIcons()
    {
        Tint = "red";
    }

    private void Go() => Field.Focus();
}
