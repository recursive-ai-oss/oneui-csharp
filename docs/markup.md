# Markup components

A component is a template, an optional stylesheet and a C# class with the same name:

```
Counter.html   <button class="btn" on:click="Increment">Clicked {Count} times</button>
Counter.css    .btn { padding: 4px 12px; }
Counter.cs     public partial class Counter { [State] public partial int Count { get; set; } void Increment() => Count++; }
```

The package ships the markup compiler as an analyzer. Every `.html` file (and the `.css` next to it) in the project is passed to it
(`RecursiveAI.OneUI.targets` adds them as `AdditionalFiles`; set `OneUIMarkupGlob` to `false` to list them yourself). An `.html` file is a
template when a class of the same name exists; any other `.html` file (a data file, a document the app loads) is left alone. Set
`OneUIStrictTemplates` to `true` in the project to report such files as `OUI0001`, which catches a misspelled template name. The class must be
a top-level, non-generic `partial class`; the compiler adds `: OneUI.Components.Component`, the state implementations and the `Build`
method. Every name in the template is checked at build time (see `diagnostics.md`). Names resolve as they would in code written in the
class's own `.cs` file: its `using` directives (including `using static` and aliases, at file or namespace level), its namespace and the
namespaces around it, and the project's global usings.

## State and parameters

`[State] public partial T Name { get; set; }` is state; `[Param]` (optionally `Required = true`) is state a parent sets. Setting a
different value marks it changed; the bindings that read it run before the next commit and write only what differs. At most 63 per
component. `Notify<Name>Changed()` is generated for state that is mutated in place (a list that was added to).

## Template syntax

| | |
|---|---|
| Text | `Hello {Name}!`. `{{` and `}}` are literal braces. Values are formatted with the invariant culture; `bool` is `true`/`false`, null is empty. |
| Attributes | `title="Hi {Name}"`; one `{expr}` alone for booleans (`disabled="{Busy}"`: present or absent) or to remove a null (`href="{Url}"`). Quote the attribute with `'` when the expression contains `"`. Interpolated strings work in any binding: `title="{$"{Name} ({Count})"}"`, `{$"{(On ? "yes" : "no")}"}`, and the verbatim and raw forms; a quote or brace inside a hole does not end the binding, and the holes are checked and tracked like any expression (`OUI0030`, `OUI0031`). |
| Classes, styles | `class:active="{IsActive}"` toggles one class; `style:color="{Color}"` sets one inline property (null removes it). A static `style="a: b; c: d"` is checked and applied property by property. |
| Events | `on:click="Handler"` calls `void Handler()` or `void Handler(MouseEvent e)`; `on:click="{count++}"` runs a statement (`e` is the event). Every standard event of UI Events, Pointer Events, Touch Events, Input Events, the Clipboard API, HTML drag and drop and the Selection API is accepted, each with its own payload class: see [events.md](events.md). |
| Window, document | `<window on:resize="OnResize" />`, `<document on:visibilitychange="{Hidden = e.Hidden}" />`: listeners on the page's window or document, with no node of their own ([events.md](events.md#window-and-document)). |
| Two-way | `bind:value="Name"` on `input`, `textarea`, `select` (`input` events); `bind:checked="Agree"` on checkbox and radio inputs (`change` events). The target is any assignable expression. |
| Conditionals | `<template if="{A}">…</template><template else-if="{B}">…</template><template else>…</template>`, siblings. |
| Lists | `<template each="{Items}" item="todo" index="i" key="{todo.Id}">…</template>`. The key is required; rows keep their nodes while their key stays, and only rows outside the longest already-ordered run are moved. |
| Components | `<TodoRow Title="{todo.Title}" Done="{todo.Done}" />`: the tag is the class name (capitalised). A literal (`Count="3"`) converts to string, bool, int, long, float, double. Callbacks are `Action` parameters: `OnDone="{() => Remove(todo.Id)}"`. |
| Slots | In the child: `<slot />` and `<slot name="title">fallback</slot>`. In the parent: the tag's content fills the default slot; `<template slot="title">…</template>` fills a named one. Slot content reads the *declaring* component's state. |
| References | `<input ref="{Search}" />` binds an `ElementRef` member (`ElementRef Search { get; } = new();`) to the element once it is created. `Search.Focus()` asks the document to focus it (see below). The reference is unbound while the element does not exist; in a list row it points at the row created last. `ref` goes on elements, not components (`OUI0070`). |
| Lifecycle | `protected override void OnMounted()` runs after the commit that created the nodes, children before parents; `OnDisposed()` runs when the component is removed, parents before children. |

Whitespace: text that touches a tag and spans a line break is dropped; other runs collapse to one space.

## Components from other assemblies

A tag names a component class declared in the project or in any referenced assembly whose components are written with OneUI (a
`PackageReference` or `ProjectReference` to the library is all a consumer needs): the compiler reads their `[Param]` properties from the
assembly's metadata, and the slot names from `ComponentSlots` attributes that it wrote into the library when it compiled it, so parameters, required
parameters, slots and types are checked exactly as for a component in the project. A library component's scoped stylesheet is part of its
generated code, so it is added to the document the first time the component is created; the consumer does nothing. A component the project
declares wins over a referenced one of the same name; two referenced components of one name are `OUI0064` where used. A component written by
hand (no template) in a library takes any slot name. Only public (or `InternalsVisibleTo`) non-generic classes with a public parameterless
constructor count. Nothing is looked up at run time, so it is trim- and NativeAOT-safe.

A library that turns on `GenerateDocumentationFile` needs no `NoWarn`: generated members carry `<inheritdoc />`.

## Passing attributes through a component

A component that wraps one element can hand the attributes its tag carries to that element, so callers size, place and hook it without a
wrapper. Mark the element in the component's template with the bare attribute `forward-attrs`:

```html
<button class="btn {Variant}" forward-attrs on:click="Pressed"><slot /></button>
```

A caller then writes, on the component tag, anything the component does not declare as a `[Param]`, and it goes to that element:

```html
<Button Variant="primary" id="save" class="wide {Tone}" class:busy="{Saving}" style="margin-left: 4px" style:opacity="{Fade}"
        data-k="{Id}" aria-label="Save" disabled="{Saving}" on:click="Save" on:keydown="{keys++}" />
```

- **`class`** adds to the target's classes (its own, its `class:` toggles, and a bound `class="btn {Variant}"`); a change on either side adds
  and removes only its own classes. **`style`** and `style:prop` set inline declarations on top of the target's; where both set the same
  property, the caller's value wins and the component's own binding of that property stops writing it while the parent passes it.
- **`id`, `data-*`, `aria-*` and every attribute valid on the target's element** are set, bound (`{expr}`, null removes it) or fixed. The target's
  element decides what is valid: `href` on a `<button>` is `OUI0089`, and the message names the component and the element. Where the caller
  and the target set the same attribute, the caller's value replaces the target's when the component is created; do not bind the same
  attribute on both sides.
- **`on:event`** adds a listener on the target for any event the markup accepts, beside the component's own handlers on that element. The handler is a
  method or expression of the *caller*.
- **`bind:value` / `bind:checked`** work when the target is a form control (`<input forward-attrs>`); `bind:checked` needs the target to be an input.
- A name that is a `[Param]` of the component is that parameter and is not forwarded. Without a `forward-attrs` element a component takes
  only its parameters (`OUI0060`).

The marker goes on one plain HTML element per template, with no value, never inside `<svg>`, on a custom element or on a component tag
(`OUI0088`). Components from other assemblies forward too: the compiler writes the target's tag into the library with the slot names, so a
consumer's attributes are checked against it. A caller that passes nothing extra costs the component nothing: no scope or closure is
created. Template reload re-applies forwarded attributes like any other part of the template.

## Custom elements

A tag that is a valid custom element name (HTML Standard 4.13.2: a lower-case ASCII letter, a hyphen somewhere, lower case throughout, not
`annotation-xml`, `color-profile`, `font-face`, `font-face-src`, `font-face-uri`, `font-face-format`, `font-face-name` or `missing-glyph`) is created as
an element of that name, so a page or script runtime that defines it with `customElements.define` upgrades it. A hyphenated name that is not valid is
`OUI0080`; a name without a hyphen is still `OUI0010`. Children go into the element's light DOM in order, and a child's `slot="name"` is written as is.

**Without a typed proxy** nothing about the element is known, so nothing is checked: attributes are strings (a `{expr}` is formatted as for any
attribute, a bare attribute is the empty string, names are lower-cased like HTML's), `class:` and `style:` work, and `on:name="Handler"` accepts any
event name (including hyphenated ones such as `on:value-changed`) with the base `DomEvent` as its argument.

**With a typed proxy** the attributes, events and `ref` are checked at build time. A proxy is a class, in the project or in a referenced assembly,
marked with an attribute whose metadata name is `RecursiveAI.OneWebRuntime.Proxies.JsElementAttribute` and whose constructor takes the tag name; only the
name is matched, so OneUI references nothing and no package of that name is required: a proxy generator, or your own project, declares the attributes. Two more attributes of the same namespace, which a proxy generator emits, are matched the same way:

- `JsNameAttribute(string name)` on a property gives its script-side name (`activeTab`), and on an event the DOM event type (`time-changed`). Without it, a property is sent in camelCase and an event is found by the case- and hyphen-insensitive match below.
- `JsSlotAttribute(string name)`, repeatable on the element class, declares one named slot. The default slot gets none, and a class without any allows every slot name.

```csharp
[JsElement("x-player")]
[JsSlot("header")]
public sealed class PlayerProxy
{
    public string? Src { get; set; }
    public int? Volume { get; set; }
    public event Action<TimeEventArgs>? TimeChanged;
}
```

```html
<x-player ref="{Player}" src="{Source}" volume="{Volume}" muted on:time-changed="OnTime">
  <span slot="header">{Title}</span>
</x-player>
```

- **Properties.** An attribute is looked up among the proxy's public settable properties, case-insensitively and ignoring hyphens (`max-items`,
  `maxItems` and `MaxItems` all find `MaxItems`); no match is `OUI0081`. HTML global attributes (`id`, `class`, `style`, `slot`, `title`, `tabindex`,
  `hidden`, `part`, ...), `data-*` and `aria-*` stay attributes. A property is set with a `SetProperty` change (not an attribute) named by its `JsName` attribute, or
  in camelCase when it has none (`MaxItems` is `maxItems`, `URLValue` is `urlValue`). The change carries the value's type (`Change.ValueKind`, protocol 4):
  `bool` is `Boolean`, every number type is `Number` (a double), strings, chars and enums (by member name) are `Text`, and a `null` value is `Null`;
  `Change.Value` keeps the text form as well. An attribute also finds a property by its `JsName` (`active-tab` finds `ActiveTab` stated as `activeTab`). Only those types can be
  set from markup (`OUI0083` otherwise). A literal such as `max-items="5"` is parsed at build time; `{expr}` is checked against the property type and
  re-sent when the state it reads changes.
- **Events.** `on:time-changed` is matched against the proxy's C# events: first an event whose `JsName` is exactly `time-changed`, and for events without a `JsName` the case- and hyphen-insensitive match (`TimeChanged`). The handler's argument is the event
  delegate's last parameter: `Action<T>`, `EventHandler<T>` and `Action<object, T>` give `T`, `Action` gives none, and a handler method or `{...}`
  statement (where `e` is the argument) is checked against it (`OUI0021`, `OUI0022`). The template subscribes to the proxy object, not to a DOM
  listener, and unsubscribes when the component goes away. A standard DOM event the proxy declares no event for (`on:click`) is a DOM listener as on any
  element; anything else is `OUI0082`.
- **The proxy object.** It comes from the host: `UiContext.ElementProxies` is an `IElementProxyHost` whose `GetProxy(node, tag)` returns the
  same object for the same node. OneUI asks only after the sink has applied the commit that created the element (the same point `Component.OnMounted` runs at), never while the template is being built, so the host can map the node id to the element it made; events are subscribed then too. A sink that applies a commit asynchronously (the browser bridge) must not return from `Apply` before the nodes exist, or the subscriptions will find none. A host that mounts a component using a typed element without providing one gets an `InvalidOperationException` at mount time.
- **`ref`.** On a typed element, `ref="{Player}"` needs a member of type `ElementRef<PlayerProxy>`: `Player.Proxy` is the proxy (it throws `InvalidOperationException` until the element's commit is applied; read it from `OnMounted` or later), `Player.Element` the plain
  `ElementRef` (focus, geometry, scrolling). Any other type is `OUI0032`. On an element without a proxy it is an ordinary `ElementRef`.
- **Slots.** A direct child element whose `slot="x"` is not among the proxy's declared slots is a warning (`OUI0084`); a proxy that declares none allows any.

In a template reload (`TemplateReload.Apply`) a custom element is a change that needs a rebuild. `ComponentRegistry` is the other direction: a table of
top-level components by custom element tag, from which a host defines the elements it hands to a script runtime or a page.

## Focus

`ElementRef.Focus()` moves keyboard focus as the DOM's `focus()` does (a control, a link with `href`, an element with `tabindex`; nothing happens for
anything else, a disabled or hidden element, or one that is not attached). Call it from `OnMounted` for initial focus, from a key handler for
roving focus (give the selected tab `tabindex="0"` and the others `-1`), and on the opener when a dialog closes. It records a `Focus` change, which
every backend applies after the commit's other changes; the focus events come back through `on:focus`, `on:blur`, `on:focusin` and `on:focusout`.
Calling it on an unbound reference throws `InvalidOperationException`. On a `<canvas>`, `ref.GetContext2D()` gives the 2D drawing context (see [canvas.md](canvas.md)). See `change-sets.md` for the contract and for what the reference
document simulates (`ActiveElement`, Tab, Enter and Space activation, label clicks).

## Dialogs and popovers

`ElementRef` drives the HTML dialog and Popover APIs: `ShowModal()`, `Show()`, `Close(returnValue)`, `ReturnValue`, `IsDialogOpen` on a `<dialog>`; `ShowPopover()`, `HidePopover()`, `TogglePopover(force)` and `IsPopoverOpen` on an element with `popover`; `RequestFullscreen()` and `ExitFullscreen()`. The events (`on:close`, `on:cancel`, `on:beforetoggle`, `on:toggle`, `on:fullscreenchange`) are declared in the template, and CSS can use `:modal` and `:popover-open`. A call the HTML Standard makes an error (a modal opened twice non-modally, a popover method on an element with no `popover`) throws `DomException`. See [change-sets.md](change-sets.md#version-6-dialogs-popovers-and-fullscreen).

## Embedded documents

`<iframe>` is allowed beside the rest of a template, with the attributes the HTML Standard gives it: `src`, `srcdoc`, `name`, `sandbox`, `allow`,
`allowfullscreen`, `loading`, `referrerpolicy`, `width` and `height`, plus the global ones (`title`, `class`, `style`, ...). Every attribute can be
bound with `{expr}`, and changing a bound `src` or `srcdoc` loads the new document. `ref="{Frame}"` works as on any element. A fixed value is checked at
build time (`OUI0090`): `loading` is `eager` or `lazy`, `referrerpolicy` one of the Referrer Policy keywords, `sandbox` a list of sandbox keywords,
`width` and `height` a whole number of pixels or a percentage. A bound value is not checked.

In the browser the element is the real `<iframe>` and honours every attribute. The native renderer shows HTML documents from `src` (a `data:` URL,
a file or app resource, or an address the app's document policy allows) and `srcdoc`, laid out and painted inside the frame with its own scrolling.
It has no scripts, no other origin and no navigation inside the frame, so `sandbox`, `allow`, `allowfullscreen`, `loading`, `referrerpolicy` and
`name` are accepted and have no effect there: the frame is always sandboxed in that sense, and loads when it is laid out. Code that relies on one of them
for security must not assume the native renderer enforces a looser setting than the browser does; it never grants more.

## SVG

`<svg>` and these elements inside it are created in the SVG namespace: `g`, `defs`, `symbol`, `use`, `path`, `circle`, `ellipse`, `rect`, `line`,
`polyline`, `polygon`, `linearGradient`, `radialGradient`, `stop`, `clipPath`, `mask`, `title`, `desc`. Their geometry attributes
(`d`, `cx`, `points`, `viewBox`, ...) and the SVG 2 presentation attributes (`fill`, `stroke`, `stroke-width`, `stroke-linecap`, `opacity`,
`transform`, `clip-path`, ...) are checked per element, `class`, `id`, `style`, `data-*` and `aria-*` are always allowed, and every attribute can be
bound with `{expr}` like an HTML one, as can `class:` and `style:` and `on:`. Names are case-sensitive: write `viewBox`, not `viewbox` (`OUI0011`).
`xmlns` is accepted and ignored. Inside `<svg>`, `<template if|each>` works; components, slots, HTML elements, SVG text, animation, filters,
patterns and markers are `OUI0013`. Not supported by the native renderer yet, and so not diagnosed: the page's CSS rules do not reach elements
inside an inline `<svg>` (set presentation attributes on the shapes; `currentColor` follows the `<svg>`'s CSS `color`).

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

## Types for generated code

The markup compiler's output calls a few public types that exist only for it. They live in the `OneUI.GeneratorSupport` namespace, are
hidden from IntelliSense (`[EditorBrowsable(Never)]`) and are not a stable authoring API: they can change in any release, so application
code does not name them.

| Type | Was | Used for |
|---|---|---|
| `OneUI.GeneratorSupport.Fmt` | `OneUI.Components.Fmt` | text of `{expr}` bindings |
| `OneUI.GeneratorSupport.SlotContent` | `OneUI.Components.SlotContent` | markup a parent passes into a slot |
| `OneUI.GeneratorSupport.ComponentSlotsAttribute` | `OneUI.Components.ComponentSlotsAttribute` | slot names written into a library assembly |

Members that only generated code calls stay on their types and are hidden the same way: `Component.SetState`, `Component.SetSlot`,
`Component.TryGetState`, `Component.StateNames`, `Scope.Param`, `Scope.ItemDeps` and `Scope.AllDeps`.

Both authoring and generated code use these, so they stay in `OneUI.Components`: `Component`, `Scope`, `BlockBuilder`, `Row<T>` and
`RowBuilder<T>` (a component written without markup overrides `Build` and calls `Scope`), `StateAttribute`, `ParamAttribute`, `ElementRef`.

## Template reload in development builds

A running development build can take an edited `.html` for a mounted component and rebuild its nodes in place, without restarting:

```csharp
TemplateReloadResult r = TemplateReload.Apply(component, File.ReadAllText(templatePath));
```

Call it on the UI thread. The result's `Status` is one of:

| Status | Meaning | What changed |
|---|---|---|
| `Applied` | The nodes were rebuilt from the new template. State, child components of a tag that stays, focus, typed text and scroll position stay. | the component's nodes |
| `NeedsRebuild` | The template needs something the running build does not have: a member, an expression whose text the build never saw, a handler, a binding target, a list or key, a component tag it did not use. `Causes` names each, with file, line and column. | nothing: restart the app |
| `Rejected` | The template has errors. `Diagnostics` lists them with the ids, messages and positions the markup compiler reports for the same text (`OUI0004`, `OUI0010`, `OUI0011`, `OUI0020`, `OUI0101`, ...). | nothing |
| `Unavailable` | This build was not made for reload, the component is not mounted, or it has no template table. | nothing |

**What can change without a restart:** static markup (elements, text, attributes, inline styles, classes), the order and nesting of
elements, `if`/`else` and `each` blocks over expressions the template already used (the same item and index names), any use of an
expression, condition, handler or parameter the build already contains *by its text and the list-row variables in scope*, literal
parameters of child components, and slot content. **What needs a restart:** a new or changed C# expression (`{Count + 1}` where the
build only had `{Count}`), a new method, state property or component class, and a mix of text and expressions in a component parameter.
The stylesheet is separate: change it with the stylesheet reload your host provides.

**How nodes are kept.** The new template creates its nodes in document order; each takes over an unused old node of the same tag
(or text) when there is one, so the document sees the same nodes with new attributes: focus, typed text and scroll position stay. Nodes
left over are removed, and the changes that position nodes go out once. A child component of a tag that stays is the same object, so its
own state stays; it is mounted again (`OnDisposed` then `OnMounted` run), and its own children are created again.

**Source lines.** A development build records where each element was written: `UiContext.TryGetSource(node, out SourceLocation)`
gives the file, line and column of its opening tag, including after a reload. `Component.TrySetState(name, value)` sets a state
property from a boxed value, for a host that restarts the app and carries state across.

**Switch.** The `OneUIHotReload` MSBuild property is true when `Configuration` is `Debug` and false otherwise (the project can set it).
False generates none of the tables, element lines or `TrySetState`, and sets the `OneUI.HotReload.Enabled` runtime feature switch to
false so the trimmer and NativeAOT remove the reload code; `TemplateReload.Apply` then returns `Unavailable`.
