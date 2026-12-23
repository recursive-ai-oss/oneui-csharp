namespace OneUI.Components.Tests.Samples;

public partial class Submission
{
    [State]
    public partial string Log { get; set; }

    [State]
    public partial bool Cancel { get; set; }

    [State]
    public partial bool KeepOnReset { get; set; }

    public Submission() => Log = "";

    private void Clearing(DomEvent e)
    {
        Log += "reset ";
        if (KeepOnReset)
        {
            e.PreventDefault();
        }
    }

    private void Sent(DomEvent e)
    {
        Log += "submit ";
        if (Cancel)
        {
            e.PreventDefault();
        }
    }
}
