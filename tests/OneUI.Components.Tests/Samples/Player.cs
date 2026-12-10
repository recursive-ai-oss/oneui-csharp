using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>A video with its media events handled in the template and driven from C#.</summary>
public partial class Player
{
    [State]
    public partial string Log { get; set; }

    public ElementRef Video { get; } = new();

    public Player() => Log = "";

    private void Played() => Log += "play;";

    private void Paused() => Log += "pause;";

    private void Tick(DomEvent e) => Log += e.Type + ";";

    private void Volume() => Log += "volume;";
}
