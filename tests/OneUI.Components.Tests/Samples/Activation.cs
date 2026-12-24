namespace OneUI.Components.Tests.Samples;

public partial class Activation
{
    /// <summary>What the next listener does to the button: "disable", "remove" or "retype".</summary>
    public string? OnClick { get; set; }
    public string? OnKeyDown { get; set; }
    public string? OnKeyUp { get; set; }
    public int Submits { get; set; }
    public int Changes { get; set; }
    public int Plays { get; set; }
    public int First { get; set; }
    public int Second { get; set; }

    [State] public partial bool Disabled { get; set; }
    [State] public partial bool Removed { get; set; }
    [State] public partial string? Type { get; set; }
    [State] public partial bool Ticked { get; set; }
    [State] public partial string? For { get; set; }

    public void Apply(string? what)
    {
        switch (what)
        {
            case "disable": Disabled = true; break;
            case "remove": Removed = true; break;
            case "retype": Type = "button"; break;
        }
    }

    private string TypeNow => Type ?? "submit";
    private string ForNow => For ?? "first";

    private void Change() => Apply(OnClick);
    private void KeyDown() => Apply(OnKeyDown);
    private void KeyUp() => Apply(OnKeyUp);
    private void Submitted(DomEvent e)
    {
        Submits++;
        e.PreventDefault();
    }
    private void BoxClicked() => Ticked = true;
    private void Changed() => Changes++;
    private static void Nothing(MouseEvent e) => e.PreventDefault();
    private void Retarget() => For = "second";
    private void ClickedFirst() => First++;
    private void ClickedSecond() => Second++;
    private void Heard() => Plays++;
    private static string Echo(string s) => s;
}
