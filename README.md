# RecursiveAI.OneUI

A retained UI component tree for .NET: a C# builder, CSS-model styling, flexbox layout, painting to a display list, input routing, tweens, and a base kit of themed controls. Depends only on .NET and RecursiveAI.OneFont; NativeAOT- and trim-compatible.

Licensed under MIT OR Apache-2.0.

## Layout

- `src/OneUI`: the library. Namespaces `OneUI` (tree, style, layout, paint, input), `OneUI.Tweens` and `OneUI.Kit` (controls, theme tokens, text editing).
- `tests/OneUI.Tests`, `tests/OneUI.Kit.Tests`: xUnit v3 tests. Layout is checked against boxes measured in headless Chrome (`testdata/ui-layout`, regenerated with `tools/ui-layout-reference/generate.py`).
- `tests/OneUI.AotSmoke`: builds a small screen, clicks and types, as a NativeAOT app.

## Build

```
dotnet build OneUI.slnx
dotnet test --solution OneUI.slnx
```

Set `ONEUI_ARTIFACTS` to choose where build output goes; the default is `artifacts/`.
