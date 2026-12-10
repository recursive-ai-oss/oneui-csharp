using OneUI.Components;

namespace OneUI.AotSmoke;

/// <summary>A component with window and document listeners and an interpolated binding, for the smoke test.</summary>
public partial class SmokePage
{
    [State]
    public partial double Width { get; set; }

    [State]
    public partial bool Printing { get; set; }

    [State]
    public partial bool Hidden { get; set; }

    private void OnResize(ResizeEvent e) => Width = e.InnerWidth;
}
