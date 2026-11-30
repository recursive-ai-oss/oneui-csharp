using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>A trigger and a panel with a mix of focusable and unreachable elements, for layout and focus queries.</summary>
public partial class Popup
{
    [State]
    public partial bool Open { get; set; }

    public ElementRef Anchor { get; } = new();

    public ElementRef Panel { get; } = new();

    public DomRect? PanelBoxRightAfterOpen { get; private set; }

    private void Toggle()
    {
        Open = !Open;
        Context.Commit();
        PanelBoxRightAfterOpen = Open ? Panel.GetBoundingClientRect() : null;
    }
}
