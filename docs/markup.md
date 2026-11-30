# Markup components

A component is a template, an optional stylesheet and a C# class with the same name:

```
Counter.html   <button class="btn" on:click="Increment">Clicked {Count} times</button>
Counter.css    .btn { padding: 4px 12px; }
Counter.cs     public partial class Counter { [State] public partial int Count { get; set; } void Increment() => Count++; }
```

The package ships the markup compiler as an analyzer. Every `.html` file (and the `.css` next to it) in the project is passed to it
(`RecursiveAI.OneUI.targets` adds them as `AdditionalFiles`; set `OneUIMarkupGlob` to `false` to list them yourself). The class must be
a top-level, non-generic `partial class`; the compiler adds `: OneUI.Components.Component`, the state implementations and the `Build`
method. Every name in the template is checked at build time (see `diagnostics.md`).

## State and parameters

`[State] public partial T Name { get; set; }` is state; `[Param]` (optionally `Required = true`) is state a parent sets. Setting a
different value marks it changed; the bindings that read it run before the next commit and write only what differs. At most 63 per
component. `Notify<Name>Changed()` is generated for state that is mutated in place (a list that was added to).

## Template syntax

| | |
|---|---|
| Text | `Hello {Name}!`. `{{` and `}}` are literal braces. Values are formatted with the invariant culture; `bool` is `true`/`false`, null is empty. |
| Attributes | `title="Hi {Name}"`; one `{expr}` alone for booleans (`disabled="{Busy}"`: present or absent) or to remove a null (`href="{Url}"`). Quote the attribute with `'` when the expression contains `"`. |
| Classes, styles | `class:active="{IsActive}"` toggles one class; `style:color="{Color}"` sets one inline property (null removes it). A static `style="a: b; c: d"` is checked and applied property by property. |
| Events | `on:click="Handler"` calls `void Handler()` or `void Handler(MouseEvent e)`; `on:click="{count++}"` runs a statement (`e` is the event). Payloads: `MouseEvent`, `KeyboardEvent`, `InputEvent` (`input`, `change`), `FocusEvent`, `DomEvent`. |
| Two-way | `bind:value="Name"` on `input`, `textarea`, `select` (`input` events); `bind:checked="Agree"` on checkbox and radio inputs (`change` events). The target is any assignable expression. |
| Conditionals | `<template if="{A}">…</template><template else-if="{B}">…</template><template else>…</template>`, siblings. |
| Lists | `<template each="{Items}" item="todo" index="i" key="{todo.Id}">…</template>`. The key is required; rows keep their nodes while their key stays, and only rows outside the longest already-ordered run are moved. |
| Components | `<TodoRow Title="{todo.Title}" Done="{todo.Done}" />`: the tag is the class name (capitalised). A literal (`Count="3"`) converts to string, bool, int, long, float, double. Callbacks are `Action` parameters: `OnDone="{() => Remove(todo.Id)}"`. |
| Slots | In the child: `<slot />` and `<slot name="title">fallback</slot>`. In the parent: the tag's content fills the default slot; `<template slot="title">…</template>` fills a named one. Slot content reads the *declaring* component's state. |
| Lifecycle | `protected override void OnMounted()` runs after the commit that created the nodes, children before parents; `OnDisposed()` runs when the component is removed, parents before children. |

Whitespace: text that touches a tag and spans a line break is dropped; other runs collapse to one space.

## What updates what

Each binding records a bitmask of the state its expression reads (identifiers that name `[State]`/`[Param]` properties; row variables
of an enclosing `each`). A state change runs only the bindings whose mask intersects it, and each writes one mutation only if its
value changed. A binding that reads any other member of the class (a plain property, or a method call) is re-checked after every
change, so computed values stay correct; make constants `const` or `static readonly` to avoid that. A lambda passed whole as a
parameter reads nothing when it is assigned.

## Scoped styles

A component's `.css` applies only to its own elements: the last compound selector of each rule gets a `[data-oui-<id>]` attribute, which the
component's elements carry. `:global(sel)` opts a selector out. `@media`, `@supports`, `@layer`, `@keyframes` and `@font-face` are accepted.
Every property must be one the renderer supports (`css-support.md`).

## Without markup

A component is a class deriving from `Component` whose `Build(Scope, int parent, int before)` calls the same `Scope` methods the
generated code does (`Element`, `Text`, `Attr`, `ClassIf`, `Style`, `Listen`, `BindValue`, `If`, `Each`, `Child`, `Slot`, `Insert`) and
whose state setters call `SetState`. `tests/OneUI.Components.Tests/HandWrittenTests.cs` has one.
