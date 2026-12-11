# The C# builder

The second front end is `OneUI.Element`, a retained tree you build and style in code instead of markup. `UiTree` styles it with the CSS model, lays it out with flexbox, handles input and focus, and produces a `DisplayList` for a host to paint. `OneUI.Kit` adds themed controls (buttons, text input, dropdown, list, table, tabs, scroll view, slider, dialog), and `OneUI.Tweens` easing and tweens. It came from [onegame](https://github.com/recursive-ai-oss/onegame), a game engine that also uses this component model; markup components are the path for apps.

```csharp
using OneUI;
using OneUI.Kit;

var tree = new UiTree();
tree.SetViewport(640, 360, 1);
var kit = new KitHost(tree);
tree.Root.Add(kit.AttachTo(Ui.Column(
    Ui.Label("Hello"),
    UiKit.Button("Count", () => log("clicked"), "count")).Padding(16).Gap(8)));
var list = tree.Frame(); // the display list: what to paint
```

Namespaces: `OneUI` (`Element`, `Ui`, `UiTree`, styles, layout, display list), `OneUI.Kit`, `OneUI.Tweens`, and `OneUI.Components` for markup components.
