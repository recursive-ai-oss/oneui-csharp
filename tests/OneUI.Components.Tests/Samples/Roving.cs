using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>Tabs with roving focus: arrow keys move focus between tabs, and only the selected tab is in the tab order.</summary>
public partial class Roving
{
    private static readonly string[] Names = ["One", "Two", "Three"];

    [State]
    public partial int Selected { get; set; }

    [State]
    public partial bool DialogOpen { get; set; }

    public ElementRef First { get; } = new();

    public ElementRef Second { get; } = new();

    public ElementRef Third { get; } = new();

    public ElementRef Opener { get; } = new();

    private ElementRef RefAt(int i) => i == 0 ? First : i == 1 ? Second : Third;

    private void Pick(int i)
    {
        Selected = i;
        RefAt(i).Focus();
    }

    private void Key(KeyboardEvent e)
    {
        int n = Names.Length;
        if (e.Key == "ArrowRight")
        {
            Pick((Selected + 1) % n);
        }
        else if (e.Key == "ArrowLeft")
        {
            Pick((Selected + n - 1) % n);
        }
    }

    private void Open()
    {
        DialogOpen = true;
    }

    private void Dismiss()
    {
        DialogOpen = false;
        Opener.Focus();
    }
}
