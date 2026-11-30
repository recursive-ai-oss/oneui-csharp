using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>A dialog the way a kit writes one: initial focus on mount, a one-stop focus trap, Escape to close.</summary>
public partial class FocusDialog
{
    [Param]
    public partial Action? OnClose { get; set; }

    public ElementRef Close { get; } = new();

    protected override void OnMounted() => Close.Focus();

    private void Key(KeyboardEvent e)
    {
        if (e.Key == "Escape")
        {
            OnClose?.Invoke();
        }
        else if (e.Key == "Tab")
        {
            // The dialog has one tab stop, so Tab stays on it instead of leaving.
            e.PreventDefault();
            Close.Focus();
        }
    }
}
