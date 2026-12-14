using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>Chrome around two embedded documents, one fixed and one that follows state.</summary>
public partial class FramePane
{
    [State]
    public partial string Address { get; set; }

    [State]
    public partial string Html { get; set; }

    public ElementRef Frame { get; } = new();

    public FramePane()
    {
        Address = "data:text/html,one";
        Html = "<p>first</p>";
    }
}
