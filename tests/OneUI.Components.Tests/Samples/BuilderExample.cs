using OneUI.Kit;

namespace OneUI.Components.Tests.Samples;

/// <summary>The C# builder example the README shows; <c>ReadmeTests</c> checks that the README text is this code.</summary>
public static class BuilderExample
{
    public static DisplayList Run(Action<string> log)
    {
        // snippet:begin
        var tree = new UiTree();
        tree.SetViewport(640, 360, 1);
        var kit = new KitHost(tree);
        tree.Root.Add(kit.AttachTo(Ui.Column(
            Ui.Label("Hello"),
            UiKit.Button("Count", () => log("clicked"), "count")).Padding(16).Gap(8)));
        var list = tree.Frame(); // the display list: what to paint
        // snippet:end
        return list;
    }
}
