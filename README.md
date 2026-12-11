# OneUI

**A .NET UI component model: a component is an HTML/CSS template plus a C# class, and a source generator checks every binding, event, element and CSS property and value at build time.** No reflection, no virtual-DOM diff: a state change rewrites only the nodes that read it. Components emit a backend-neutral stream of changes, so the same component draws natively or runs in the browser through [RecursiveAI.OneApp](https://www.nuget.org/packages/RecursiveAI.OneApp). NativeAOT- and trim-clean.

[![NuGet](https://img.shields.io/nuget/v/RecursiveAI.OneUI)](https://www.nuget.org/packages/RecursiveAI.OneUI)
[![CI](https://github.com/recursive-ai-oss/oneui-csharp/actions/workflows/ci.yml/badge.svg)](https://github.com/recursive-ai-oss/oneui-csharp/actions/workflows/ci.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)](#install)
[![License](https://img.shields.io/badge/license-MIT%20OR%20Apache--2.0-blue)](#license)

## A component

Three files with the same name. `Counter.html`:

```html
<div class="counter">
  <button on:click="Increment">Clicked {Count} times</button>
  <p class:warn="{Count > 9}">{Label}</p>
</div>
```

`Counter.css`:

```css
.counter { display: flex; gap: 8px; align-items: center; }
.warn { color: #b91c1c; }
```

`Counter.cs`:

```csharp
using OneUI.Components;

public partial class Counter
{
    [State]
    public partial int Count { get; set; }

    private string Label => Count > 9 ? "That's a lot" : "Keep going";

    private void Increment() => Count++;
}
```

The generator turns these into create and update code. Clicking the button changes `Count`; only the text node and the class toggle that read it are touched.

## A typo is a build error

Misspell a handler and a CSS keyword:

```html
<button on:click="Incremnt">Clicked {Count} times</button>
```

```css
.counter { display: flex; gap: 8px; align-items: centre; }
```

```text
Counter.html(2,21): error OUI0021: Class 'Counter' has no method 'Incremnt'; declare 'void Incremnt()' or 'void Incremnt(MouseEvent e)', or write an expression in braces: on:click="{count++}" (https://github.com/recursive-ai-oss/oneui-csharp/blob/main/docs/diagnostics.md#oui0021)
Counter.css(1,50): error OUI0102: 'centre' is not a valid value for 'align-items'; expected a value matching 'normal | stretch | <baseline-position> | <overflow-position>? <self-position>' (...); did you mean 'center'?
```

Unknown elements, attributes, bindings, events, components and CSS properties or values the renderer cannot draw fail the same way, each with a stable `OUI` id listed in [docs/diagnostics.md](docs/diagnostics.md). Values containing `var()`, `env()`, `attr()` or a binding are not checked.

## Why OneUI

- **Markup you can check.** HTML and CSS are the authoring language, and the compiler validates the template against the same grammars the renderer uses, so "it built" means every name and value resolves. Hot reload of markup and CSS reuses the same parser.
- **Fine-grained updates.** Each binding compiles to a small update that runs when its state changes. There is no tree to diff and nothing to reflect over, so it is trimming- and NativeAOT-friendly.
- **Backend-neutral.** A component writes numbered create, insert, set-attribute and listen changes to an `IChangeSink` ([change sets](docs/change-sets.md)) and gets events back. This package ships an in-memory reference document with selector queries and `Click`/`Input`/`Press` helpers, so a component is tested without a window. [OneApp](https://www.nuget.org/packages/RecursiveAI.OneApp) applies the same stream to a native, GPU-drawn window, or to the real DOM in WebAssembly with components registered as custom elements.
- **Small.** Depends only on .NET and [RecursiveAI.OneFont](https://www.nuget.org/packages/RecursiveAI.OneFont).

### Compared with what you would otherwise use

- **Blazor / Razor components** put C# in the markup and render through a render tree that is diffed; they target the browser (WebAssembly or server) or a web view. OneUI has no C# statements in templates and no diff; it targets a native renderer as well as the browser. Pick Blazor for the ASP.NET ecosystem and the largest component library.
- **.NET MAUI / XAML** maps XAML to each platform's native controls. OneUI draws its own HTML/CSS-model UI identically on every desktop, which you style with CSS rather than XAML styles. Pick MAUI when platform-native controls and mobile reach matter most.
- **Avalonia XAML** also draws its own UI on desktop and browser, with XAML, styles and bindings. OneUI is for teams who would rather write HTML and CSS and have it checked at compile time. Pick Avalonia for its maturity and breadth of controls and tooling.

## Install

```sh
dotnet add package RecursiveAI.OneUI
```

Target framework `net10.0`. The package carries the markup compiler as an analyzer; the template and stylesheet files (`.html`, `.css`) beside each class are picked up automatically.

## Try it without a window

```csharp
using OneUI.Components;
using OneUI.Components.Reference;

var dom = new ReferenceDocument();
var ctx = new UiContext(dom);
dom.Context = ctx;
ctx.Mount(new Counter());

dom.Click("button");
dom.Click("button");
Console.WriteLine(dom.Text("button")); // Clicked 2 times
```

To put a component on screen, use [RecursiveAI.OneApp](https://www.nuget.org/packages/RecursiveAI.OneApp). OneUI alone does not open windows or paint.

## Limits

Templates are an HTML dialect: elements, attributes and CSS must be ones the renderer supports ([markup](docs/markup.md), [CSS support](docs/css-support.md)), and arbitrary JavaScript or HTML in a template is not accepted.

## Documentation

- [Markup components](docs/markup.md): state, parameters, bindings, events, conditionals, lists, slots
- [Diagnostics](docs/diagnostics.md): every `OUI` build error
- [Change sets](docs/change-sets.md), [events](docs/events.md), [CSS support](docs/css-support.md), [CSS properties](docs/css-properties.md)
- [The C# builder](docs/builder.md): the code-built tree and themed controls used by onegame
- [Building this repository](docs/building.md)

## License

MIT OR Apache-2.0. © Recursive AI, LLC.
