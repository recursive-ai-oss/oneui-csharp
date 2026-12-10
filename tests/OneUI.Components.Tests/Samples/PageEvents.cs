using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

public partial class PageEvents
{
    [State]
    public partial double Width { get; set; }

    [State]
    public partial double Height { get; set; }

    [State]
    public partial bool Online { get; set; }

    [State]
    public partial bool Printing { get; set; }

    [State]
    public partial bool Hidden { get; set; }

    [State]
    public partial int Keys { get; set; }

    public PageEvents() => Online = true;

    private void OnResize(ResizeEvent e)
    {
        Width = e.InnerWidth;
        Height = e.InnerHeight;
    }

    private void OnBeforePrint() => Printing = true;

    private void OnVisibility(VisibilityChangeEvent e) => Hidden = e.Hidden;

    private void OnKey(KeyboardEvent e) => Keys++;
}
