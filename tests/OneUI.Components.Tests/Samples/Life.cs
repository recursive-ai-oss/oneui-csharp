using System.Collections.Generic;

namespace OneUI.Components.Tests.Samples;

public partial class Life
{
    public static List<string> Log { get; } = [];

    [State]
    public partial bool Show { get; set; }

    protected override void OnMounted() => Log.Add("Life.mounted");

    protected override void OnDisposed() => Log.Add("Life.disposed");
}

public partial class LifeChild
{
    [Param]
    public partial string Name { get; set; }

    public LifeChild() => Name = "";

    protected override void OnMounted() => Life.Log.Add($"{Name}.mounted");

    protected override void OnDisposed() => Life.Log.Add($"{Name}.disposed");
}
