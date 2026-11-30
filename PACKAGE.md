# RecursiveAI.OneUI

A retained UI component tree for .NET. Elements are built with a C# builder, styled with a CSS-model cascade (selectors, custom properties, transitions), laid out with a flexbox engine, and painted to a display list. Pointer, keyboard, text and navigation input is routed through hit testing and focus. A base kit of themed controls (buttons, text input, dropdown, list, table, tabs, scroll view, slider, dialog) sits on top. It also has tweens and easing functions, and a tree inspector that dumps the elements and their computed state.

It depends only on .NET and [RecursiveAI.OneFont](https://www.nuget.org/packages/RecursiveAI.OneFont), and is NativeAOT- and trim-compatible. It draws nothing itself: a host takes the display list and paints it.

```csharp
using OneUI;
using OneUI.Kit;

var tree = new UiTree();
tree.SetViewport(640, 360, 1);
var kit = new KitHost(tree);
tree.Root.Add(kit.AttachTo(Ui.Column(
    Ui.Label("Hello"),
    UiKit.Button("Count", () => Console.WriteLine("clicked"), "count")).Padding(16).Gap(8)));
tree.Frame();
var list = tree.DisplayList; // what to paint
```

Source and issues: <https://github.com/recursive-ai-oss/oneui-csharp>. Licensed under MIT OR Apache-2.0.
