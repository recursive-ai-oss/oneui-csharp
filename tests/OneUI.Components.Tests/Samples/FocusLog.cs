using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

/// <summary>Two inputs that log the focus events they receive, and a third that can be removed while focused.</summary>
public partial class FocusLog
{
    [State]
    public partial bool Show { get; set; }

    public List<string> Log { get; } = [];

    public ElementRef Second { get; } = new();

    public ElementRef Hidden { get; } = new();

    private void Note(FocusEvent e, string what) => Log.Add(what + ":" + e.Type + (e.RelatedTarget == 0 ? "" : ">" + e.RelatedTarget));
}
