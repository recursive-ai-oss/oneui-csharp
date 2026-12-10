using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>A video that floats in a picture-in-picture window, and elements that fire cancel, close and toggle events.</summary>
public partial class PipPlayer
{
    [State]
    public partial string Log { get; set; }

    public ElementRef Video { get; } = new();

    public ElementRef Dlg { get; } = new();

    public PipPlayer() => Log = "";

    private void Entered() => Log += "enter;";

    private void Left() => Log += "leave;";

    private void Full() => Log += "full;";

    private void Cancelled(DomEvent e) => Log += e.Type + ";";

    private void Closed() => Log += "close;";

    private void Before() => Log += "before;";

    private void Toggled() => Log += "toggle;";
}
