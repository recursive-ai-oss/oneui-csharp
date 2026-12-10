using OneUI.Components;

namespace OneUI.AotSmoke;

/// <summary>A dialog opened as a modal and closed with a value, and a popover shown and hidden, for the smoke test.</summary>
public partial class SmokeDialogs
{
    public ElementRef Dlg { get; } = new();

    public ElementRef Pop { get; } = new();
}
