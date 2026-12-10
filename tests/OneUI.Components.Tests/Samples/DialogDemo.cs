using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>A component that opens its own modal dialog, shows popovers and takes an element fullscreen.</summary>
public partial class DialogDemo
{
    [State]
    public partial string Log { get; set; }

    public ElementRef Dlg { get; } = new();

    public ElementRef Ok { get; } = new();

    public ElementRef Panel { get; } = new();

    public ElementRef Manual { get; } = new();

    public ElementRef Stage { get; } = new();

    public DialogDemo() => Log = "";

    public void OpenModal() => Dlg.ShowModal();

    public void OpenPlain() => Dlg.Show();

    public void Dismiss(string value) => Dlg.Close(value);

    private void CloseOk() => Dlg.Close("ok");

    private void Closed() => Log += "close;";

    private void Cancelled() => Log += "cancel;";

    private void Before() => Log += "before;";

    private void Toggled() => Log += "toggle;";
}
