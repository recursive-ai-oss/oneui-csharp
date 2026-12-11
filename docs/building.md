# Building this repository

- `src/OneUI`: the library. `src/OneUI.Generators`: the markup compiler, shipped inside the package as an analyzer.
- `samples/Todo`: an app built from markup and run against the reference document.
- `tests/OneUI.Tests`, `OneUI.Kit.Tests`, `OneUI.Components.Tests`, `OneUI.Generators.Tests`: xUnit v3 tests. Layout is checked against boxes measured in headless Chrome (`testdata/ui-layout`, regenerated with `tools/ui-layout-reference/generate.py`).
- `tests/OneUI.AotSmoke`: a NativeAOT app that mounts a component, builds a screen, clicks and types.
- `tools/css-table`: regenerates the table of CSS properties the compiler accepts.

```
dotnet build OneUI.slnx
dotnet test --solution OneUI.slnx
dotnet test --project tests/OneUI.Components.Tests
```

The test projects use the Microsoft.Testing.Platform runner, selected in `global.json`; run `dotnet test` from inside the repository so that file is found. Set `ONEUI_ARTIFACTS` to choose where build output goes; the default is `artifacts/`.
