namespace OneUI.Components.Tests.Samples;

public partial class SignUp
{
    [State]
    public partial string Name { get; set; }

    [State]
    public partial bool Agree { get; set; }

    public SignUp() => Name = "";
}
