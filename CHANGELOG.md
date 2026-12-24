# Changelog

All notable changes to this project are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [1.6.3] - 2026-12-25

### Before you upgrade

- **Component tests.** `ReferenceDocument` now applies each listener's changes before the next one runs. A test that counts `Commits` may see more of them, and a test whose handler disables or removes a submit button now sees the submission stop.

### Fixed

- `ReferenceDocument` applies what a listener changes before the next listener and before the default action, as a browser does: a `click`, `keydown` or `keyup` listener that disables, removes or retypes a submit button stops the submission, a `label` uses the `for` it has after its listeners ran, and a checkbox or radio button is already changed when its `click` listener runs (and changes back if the event is canceled). A test that counts `Commits` may now see one for each listener.
- In `ReferenceDocument`, clicking a radio button that is already checked no longer raises `input` and `change`.
- In `ReferenceDocument`, an event named like a media event (`play`, `ended`, …) raised on an element that is not `<audio>` or `<video>`, such as a custom element's own event, bubbles again.
- Character references inside a `{expression}`, such as `&quot;` in a quoted attribute, are decoded. The text of a C# string or character literal is left as written.
- `ReferenceDocument`: `Load()` on a media element puts `PlaybackRate` back to `DefaultPlaybackRate`.

### Changed

- Needs OneFont 1.10.1, which limits the work a small hostile font can cause.

## [1.6.2] - 2026-12-24

### Fixed

- `ReferenceDocument` submits forms. Clicking a submit button (or Enter or Space on it), and Enter in a field, checkbox or radio button, now dispatch `submit` as a browser does, including the `form` attribute, labels, `required` and the other constraints (with `invalid` events), `novalidate`, `formnovalidate` and `method="dialog"`. Existing component tests behave differently: a `<button>` without a `type` inside a `<form>` now runs the form's `on:submit` handler, an invalid form gets `invalid` events instead, and a `method="dialog"` form closes its dialog. Add `type="button"` to a button that must not submit.
- In `ReferenceDocument`, clicking a checkbox that has the `checked` attribute unchecks it (it used to stay checked), and clicking a radio button unchecks the others with the same name and form. A component test that relied on either behaves differently.
- `ReferenceDocument` reset buttons raise `reset` and, unless it is prevented, restore the form's controls to their defaults. They used to do nothing.
- Media events (`play`, `pause`, `ended`, `timeupdate` and the rest) no longer bubble: an `on:play` on an element around a `<video>` or `<audio>` no longer runs, as in a browser. Put it on the media element.
- `DrawImage` and patterns whose source is a canvas drawn in the same handler now show that drawing. They drew nothing when the destination canvas had been used first. A commit can now send more than one frame for a canvas, in the order they are to be replayed.
- `headingoffset` and `headingreset` on any element, `loading` on `<audio>` and `<video>`, `controls` on `<img>` and `switch` on `<input>` no longer fail with `OUI0011`.
- `DomEvents.IsCancelable("compositionstart")` is true.
- `resize`, `beforeprint`, `afterprint`, `online`, `offline`, `languagechange`, `pageshow` and `pagehide` no longer bubble: one raised on the document with `ReferenceDocument.RaiseOnDocument` no longer reaches `<window>` handlers.
- A popover with an unknown `popover` value is `manual`, not `auto`: opening another popover no longer closes it.
- An unclosed block of a style rule (`OUI0100`) is reported at its `{` again, not at the start of the selector.
- A selector that continues after a pseudo-element, such as `.a::before .b`, now gets an `OUI0103` warning: it matches nothing. It is a warning, not an error, so a build that worked still works.
- `cubic-bezier()` with an x coordinate outside 0 to 1, and `steps()` with too few steps, now get an `OUI0102` warning: the browser drops those declarations. It is a warning, not an error, and the package keeps it one in projects that treat warnings as errors.

## [1.6.1] - 2026-12-14

### Changed

- The help link of each markup diagnostic points at the docs of the release that ships the compiler (`blob/v<version>/docs/...`), not at `main`.

### Added

- `<iframe>` in component templates, with `src`, `srcdoc`, `name`, `sandbox`, `allow`, `allowfullscreen`, `loading`, `referrerpolicy`, `width`, `height` and the global attributes. Attributes can be bound with `{expr}`, `ElementRef` works on it, and a fixed value is checked at build time (`OUI0090`). It was `OUI0013`; `script`, `style`, `object`, `embed` and the others stay `OUI0013`. See `docs/markup.md`.

## [1.6.0] - 2026-12-13

### Fixed

- A template's expressions see the `using` directives of the component's own `.cs` file (plain, `using static` and aliases, at file or namespace level), its namespace and the namespaces around it, as code written in that file would. `<Chart Kind="{ChartKind.Line}" />` no longer needs a project-wide global using.
- An `.html` file with no class of its name is not a template and no longer fails with `OUI0001`, so a plain HTML data file can sit in the project. Set `OneUIStrictTemplates` to `true` to get `OUI0001` for such files again (it catches a misspelled template name).
- Template reload accepts `style:property="{expr}"` on a property whose value is only keywords or a colour, as the build does; it used to reject the edit with `OUI0102`.
- Removing the focused element makes the document fire `blur` and `focusout` at it once the removal is applied. The handlers of a removed node used to be gone by then, so a component never saw them. `UiContext` now keeps a removed node's `blur` and `focusout` handlers until the backend calls the new `ReleaseRemovedListeners()` after it has delivered the events.
- `style:property="{expr}"` on a property whose value is only keywords (`app-region`, `display`, `user-select` and the rest) no longer fails with `OUI0102`: a bound value is not checked at build time, only a fixed one is.

### Changed

- A keyed list (`<template each key>`) costs what changed: rows are matched from both ends, so an append, prepend, insert or removal creates or removes only the rows involved and touches no other row, and a reordered stretch is matched by key and moved with a longest-increasing-run plan. A list of 100,000 rows takes about 1.5 ms to append to (it was 27 ms). `Row.Index` bindings re-run only for rows whose position shifted, and a state change no longer walks rows whose bindings do not read that state.

- The accepted CSS properties follow OneRender 1.8.0 and OneHtml 1.10.0: the flow-relative longhands the engine resolves to their physical partners now build instead of failing `OUI0101` (`border-start-start-radius` and the other three corner radii, `border-{block,inline}-{start,end}-{width,style,color}`, `margin-`/`padding-`/`inset-`/`scroll-margin-`/`scroll-padding-{block,inline}-{start,end}`, `inline-size`, `block-size`, `min-`/`max-` forms, `contain-intrinsic-{block,inline}-size`, `overflow-{block,inline}`, `background-position-{block,inline}` and the four `corner-*-shape`). Flow-relative names whose physical partner the engine does not compute (`overscroll-behavior-block`, `border-*-clip` and similar) stay `OUI0101`. Value grammars follow the newer table (`column-rule-*` lists, SVG geometry numbers). `tools/css-table` reads the logical longhands from OneHtml's table.

### Added

- Components pass attributes through: mark one element of a template `forward-attrs` and a caller can write on the component tag `class` (merged with the element's classes), `style` and `style:prop` (the caller's declaration wins), `id`, `data-*`, `aria-*` and every attribute valid on that element, bound or fixed, plus `on:event` for any event and `bind:value`/`bind:checked` on a form control. All of it is checked at build time against the element, including for components from other assemblies: `OUI0089` for an attribute the element does not have, `OUI0088` for a misplaced marker. A component without the marker takes only its parameters as before. New `Scope.ClassList`, `ClassTokens`, `StyleFixed`, `Forward` and `Component.SetForward` are for generated code. See `docs/markup.md`.
- The markup compiler accepts every attribute the HTML Standard's attribute index lists for an element, plus the ones browsers ship beyond it: `webkitdirectory` (File and Directory Entries), `capture`, `colorspace` and `alpha` on `<input>`; `command` and `commandfor` on buttons and inputs (Invoker Commands); `popovertarget` on inputs; `closedby` on `<dialog>`; `fetchpriority` on `<img>`; `autocapitalize`, `autocorrect`, `writingsuggestions` and the microdata attributes (`itemscope`, `itemtype`, `itemprop`, `itemid`, `itemref`) everywhere; `ping` and `referrerpolicy` on `<area>`; `controlslist`, `disableremoteplayback` and `disablepictureinpicture` on media. A valid attribute on the wrong element is still `OUI0011`. `on:` also takes `suspend`, `command` and the CSS animation and transition events.
- Component CSS values are checked at build time, not only property names: `position: stickyy`, `width: banana`, `color: #xyz`, `display: flexx` and `margin: 10pxx` are `OUI0102` with the grammar the property takes and, for a misspelt keyword, the nearest one. Each value is matched against the property's specification grammar from the engine's property table; `var()`, `env()`, other substitution functions, bound values and math and colour function arguments pass. `css-table --diff` runs the checker against the engine over a corpus. See `docs/css-support.md`.
- CSS Nesting in component CSS: nested style rules (`&`, relative selectors) and nested `@media`, `@supports`, `@container` and `@layer`, flattened by the compiler and scoped on the resolved selector, so the scope attribute lands on the element a nested rule styles. Previously `OUI0103`.
- `@container` (with `container-name`, which the engine reads from the cascade by name, and `container-type`): the query is checked (`OUI0105`) and its rules scoped. `@property` and `@counter-style` rules are checked (`OUI0106`); `@layer a, b;` statements build. `@scope` and `@starting-style`, which the renderer never applies, are `OUI0103` with the reason.
- `docs/css-properties.md`, the generated list of accepted properties. Every diagnostic links to its docs page: `OUI0101`'s message names that list and its help link is `docs/css-support.md` (it used to point at a page that does not exist).
- Component CSS takes the CSS Overflow 5 scroll controls: `::scroll-button(<direction>)` (the ten directions and `*`), `::scroll-marker`, `::scroll-marker-group`, `:enabled`/`:disabled` after a scroll button and `:target-current` on elements and scroll markers, plus the `scroll-target-group` property. A wrong direction or a misplaced pseudo is `OUI0103`; see `docs/css-support.md`. The generated table moved to the engine versions that draw them, and only gained entries.

- Tests that pin `app-region` (and `-webkit-app-region`) in component CSS, inline `style` and `style:` directives: `drag`, `no-drag` and `none` build, any other value is `OUI0102`, a misspelt name `OUI0101`. The property reaches the page as written, so a host that reads the engine's `app-region` needs no custom-property spelling (`docs/css-support.md`).
- Canvas 2D reaches the rest of the HTML Standard's canvas interface, additively (`CanvasProtocol.Version` 2; `docs/canvas.md`). Gradients and patterns are live: a stop or pattern transform added after assignment applies to later draws, recorded as `CanvasOp.UpdateGradient`/`UpdatePattern` with `CanvasGradient.Id`/`CanvasPattern.Id`. Text state `FontKerning`, `TextRendering`, `FontStretch`, `FontVariantCaps` and `Lang` (and `CanvasTextStyle` carries them to `MeasureText`); `LetterSpacing`/`WordSpacing` now ignore invalid lengths. `RoundRect` with elliptical `CanvasCornerRadius` radii. `IsPointInStroke` uses the stroke outline (caps, joins, miter limit, dashes, transform) instead of an approximation. `DrawFocusIfNeeded(element)` and `(path, element)` with `GetFocusRingBounds`. `GetContextAttributes()` and `GetContext2D(CanvasContextSettings)` (`alpha`, `colorSpace`, `willReadFrequently`, `desynchronized`, on `CanvasFrame.Settings`). `ElementRef.ToDataUrlAsync`/`ToBlobAsync` through the new default members `ICanvasHost.ToDataUrlAsync`/`ToBlobAsync`. `Filter` ignores strings that are not valid filter lists. Changed: a `CanvasPaint` now holds the live gradient or pattern; the copy in a command is the immutable snapshot.

- Component CSS accepts the pseudo-classes and pseudo-elements the engine styles, derived from OneHtml's selector parser by `tools/css-table` instead of a hand-kept list: `:visited`, `:link`, `:any-link`, `:open`, `:user-valid`, `:user-invalid`, `:in-range`, `:default`, `:indeterminate`, `:only-of-type`, `:nth-of-type()`, `:has()`, `:lang()`, `:dir()`, `:state()` and the rest (`docs/css-support.md`); and `::spelling-error`, `::grammar-error`, `::backdrop`, `::marker`, `::file-selector-button`, `::slider-thumb`, `::slider-track` and `::slider-fill`, besides `::before`, `::after`, `::first-line`, `::first-letter`, `::placeholder` and `::selection`. `CssSupport.PseudoClasses`, `FunctionalPseudoClasses` and `PseudoElements` are generated with the property table.
- `OUI0104`: a property that does not apply to the pseudo-element a rule styles, from CSS Pseudo-Elements 4 (highlight pseudo-elements, `::first-line`, `::first-letter`, `::placeholder`) and CSS Lists 3 (`::marker`).
- Selectors inside `:not()`, `:is()`, `:where()`, `:has()` and `:nth-child(... of S)` get the same `OUI0103` checks, a pseudo-element inside them is an error, and `::before::marker` and `::after::marker` are the only chains accepted.

- Dialogs, popovers and fullscreen from components: `ElementRef.ShowModal()`, `Show()`, `Close(returnValue)`, `ReturnValue`, `IsDialogOpen`, `ShowPopover()`, `HidePopover()`, `TogglePopover(force)`, `IsPopoverOpen`, `RequestFullscreen()` and `ExitFullscreen()`, with the same on `UiContext`. The HTML Standard's error cases throw the new `DomException` (`NotSupportedError`, `InvalidStateError`). Change-set protocol version 6 adds the kinds `ShowModal`, `ShowDialog`, `CloseDialog`, `ShowPopover`, `HidePopover`, `TogglePopover`, `RequestFullscreen` and `ExitFullscreen`; a set that holds none stays at its old version. `IDocumentQueries.GetElementState` (a default member, so existing sinks compile) reports `ElementState`. Component CSS accepts `:modal` and `:popover-open`; `ReferenceDocument` models all of it (`DomNode.IsPopoverOpen`, `IsModal`, `FullscreenElement`). See `docs/change-sets.md`.
- Picture-in-picture from components: `MediaElement.RequestPictureInPicture()`, `ExitPictureInPicture()`, `PictureInPicture` and `DisablePictureInPicture`, with `on:enterpictureinpicture` and `on:leavepictureinpicture` in markup. More of the media API: `DefaultPlaybackRate`, `PreservesPitch`, `FastSeek`, `NetworkState`, `CurrentSrc`, `Buffered`, `Seekable`, `Played` (`TimeRange`) and `CanPlayType`. `MediaCommand` gains `RequestPictureInPicture`, `ExitPictureInPicture`, `SetDefaultPlaybackRate`, `SetPreservesPitch`, `SetDisablePictureInPicture` and `FastSeek`; `MediaState` gains optional trailing members and `IMediaHost.CanPlayType` has a default, so existing hosts still compile. The change-set protocol is unchanged. See `docs/media.md`.
- Markup binds more of the HTML event index: `cancel`, `close`, `beforetoggle`, `slotchange`, `cuechange`, `formdata`, `invalid`, `contextlost`, `contextrestored`, `scrollend`, `beforematch`, and `fullscreenchange`/`fullscreenerror` on elements; they were `OUI0020`. All carry a `DomEvent`. `DomEvents.IsCancelable` and `Bubbles` know them.
- Markup listens on the window and the document: `<window on:resize="OnResize" />`, `<document on:visibilitychange="OnVisibility" />` (`resize`, `beforeprint`, `afterprint`, `online`, `offline`, `languagechange`, `pageshow`, `pagehide`, `visibilitychange`, `fullscreenchange`, `fullscreenerror`, and every standard event of the element table). New payloads `ResizeEvent` and `VisibilityChangeEvent`; `OUI0087` for a `<window>` or `<document>` with anything but `on:` handlers. Change-set protocol version 5: `AddListener`/`RemoveListener` may name `ChangeSetProtocol.WindowNode` or `DocumentNode`. A host that does not know them refuses only the sets that use them. `ReferenceDocument.RaiseOnWindow`, `RaiseOnDocument`, `WindowListens`, `DocumentListens`. See `docs/events.md` and `docs/change-sets.md`.
- Interpolated strings (`$"..."`, `$@"..."`, raw `$"""..."""`) work in bindings, with quotes and braces inside their holes; the holes are checked and tracked like any expression.
- `DataTransferFile.Path`: the local path of a dropped or pasted file where the host has one, `null` in a browser.
- Component CSS accepts `app-region` and `-webkit-app-region`, and the table is regenerated from OneRender 1.8 and OneHtml 1.10 (`touch-action` and the `scroll-snap-*` properties were already computed and are now listed; the table grew from 219 to 347 longhands). `resize` was `OUI0101` until the engine computed it; it is accepted now (table from OneRender 1.8: 348 longhands).
- Media elements from components: `ElementRef.Media` returns a `MediaElement` with `Play`, `Pause`, `Load`, `CurrentTime`, `Duration`, `Paused`, `Ended`, `Volume`, `Muted`, `PlaybackRate`, `Loop`, `EnterFullscreen`, `ExitFullscreen` and `State` (`MediaState`). Backends implement `IMediaHost` (the sink, or `UiContext.MediaHost`). Markup binds the media events (`on:timeupdate`, `on:ended`, `on:canplay`, ... all `DomEvent`). `ReferenceDocument` models media elements for tests. See `docs/media.md`. Additive.
- A canvas 2D drawing API: `ElementRef.GetContext2D()` returns a `CanvasContext2D` shaped after the HTML Standard's `CanvasRenderingContext2D` (state stack, transforms, compositing, colour, gradient and pattern styles, line styles and dashes, shadows, filter, rectangles, paths, `CanvasPath` (`Path2D`) with SVG path data, clipping, text, `drawImage`, `ImageData`, `isPointInPath`). Drawing is recorded as `CanvasCommand`s and sent to the backend (`ICanvasHost`) with the commit of the batch it was made in; setting `width` or `height` replaces the bitmap as the specification says. `ReferenceDocument` implements `ICanvasHost` for tests. See `docs/canvas.md`. Additive; the change-set protocol is unchanged.
- `OUI0086`: a `<canvas>` with a literal `width` or `height` that is not a non-negative whole number.
- Markup binds the standard events of UI Events, Pointer Events Level 3, Touch Events, Input Events Level 2, the Clipboard API, HTML drag and drop and the Selection API, each with the payload class its specification gives it (`docs/events.md`). New names: `copy`, `cut`, `paste`, `beforeinput`, `compositionstart`/`compositionupdate`/`compositionend`, `selectionchange`, `selectstart`, `drag`, `dragstart`, `dragend`, `dragenter`, `dragleave`, `dragover`, `drop`, `pointerover`, `pointerout`, `pointerenter`, `pointerleave`, `pointercancel`, `gotpointercapture`, `lostpointercapture`, `touchstart`, `touchmove`, `touchend`, `touchcancel` and `keypress`. Other names stay `OUI0020`.
- New payload classes `PointerEvent` (pointer id and type, pressure, tilt, twist, size, `IsPrimary`), `WheelEvent` (`DeltaZ`, `DeltaMode`), `CompositionEvent`, `ClipboardEvent`, `DragEvent` and `TouchEvent` with `TouchPoint`; `DataTransfer` (types, text and HTML data, files as `DataTransferFile`, `EffectAllowed`, `DropEffect` as `DragEffects`); `WheelDeltaMode` and `KeyLocation`.
- `MouseEvent` gains `Buttons`, `Detail`, `PageX/Y`, `OffsetX/Y`, `ScreenX/Y`, `RelatedTarget` and `ShiftKey`/`CtrlKey`/`AltKey`/`MetaKey`; `KeyboardEvent` gains `IsComposing`, `Location` and the same key flags; `InputEvent` gains `InputType`, `Data`, `IsComposing` and `DataTransfer`.
- `DomEvents.IsCancelable(type)` tells a backend whether `PreventDefault` on an event of that type means anything.
- The reference document raises the new families for tests: `RaisePointer`, `Wheel`, `Paste`, `Copy`, `Cut`, `Compose`, `Drag`, `Touch` and `SelectionChange`.

### Changed

- Single-colon `:selection` and `:placeholder` are `OUI0103` (the one-colon spelling is legacy for `before`, `after`, `first-line` and `first-letter` only); `::first-letter { display: ... }`-style declarations outside a pseudo-element's property list are `OUI0104`.
- `pointerdown`, `pointerup` and `pointermove` events carry a `PointerEvent` (a `MouseEvent` subclass, so handlers that take `MouseEvent` still compile) and `wheel` carries a `WheelEvent`. A backend that still sends a plain `MouseEvent` for these types keeps working: `UiContext.Dispatch` upgrades it (mouse pointer, id 1, `Pressure` 0.5 while a button is down; wheel in pixels) and passes `PreventDefault` and `StopPropagation` back to the original.
- `ReferenceDocument.Input` sends a cancelable `beforeinput` first and leaves the value alone when a handler prevents it.
- `DomEvents.Bubbles` is false for `pointerenter`, `pointerleave` and `selectionchange` too.

## [1.5.0] - 2026-12-09

### Added

- A component stylesheet, a `style` attribute and a `style:` directive accept `user-select` and `-webkit-user-select`, which the renderer now computes. The values `auto`, `text`, `none`, `contain` and `all` are checked (`OUI0102` for another identifier). The generated property table is extended by these two entries only; the rest of the table is as in 1.4.0.

## [1.4.0] - 2026-12-07

### Added

- `CursorShape` covers every keyword of CSS Basic User Interface Module Level 4, section 5.1 (`Auto`, `None`, `ContextMenu`, `Help`, `Progress`, `Wait`, `Cell`, `Crosshair`, `VerticalText`, `Alias`, `Copy`, `Move`, `NoDrop`, `Grabbing`, `AllScroll`, `ColResize`, `RowResize`, the eight edge resizes, `EwResize`, `NsResize`, `NeswResize`, `NwseResize`, `ZoomIn`, `ZoomOut`); `Hand` (value 1) is the `pointer` keyword, and `hand` and `pointer` both parse. Existing members keep their numbers.
- A component stylesheet's `cursor` is checked: any CSS UI 4 keyword (and `hand`), `url()` images with fallbacks and the CSS-wide keywords pass; another identifier is `OUI0102`. It was accepted unchecked before.

### Changed

- The initial `cursor` is `auto`, not `default`. `UiTree.Cursor` resolves it and never returns `Auto`: the text beam when the hovered element or an ancestor takes typed text (`Element.AcceptsText`), the arrow elsewhere. Apps' cursors are unchanged except over editable text without an explicit cursor, which now shows the beam. A computed `cursor` reads back as `auto` rather than `default`.

## [1.3.0] - 2026-12-06

### Fixed

- `OUI0080` (a hyphenated tag that is not a valid custom element name) is reported at the element's `<`, like every other element diagnostic, instead of one column later at the tag name. `docs/diagnostics.md` states the rule.
- A template that starts with a Razor-style directive line (`@using OneApp.Kit`) is the new error `OUI0085` instead of compiling with the line shown as page text. Templates take no `@` directives; component namespaces come from the C# class's `using` directives. An `@` inside text (an email address) is unchanged.

## [1.2.1] - 2026-12-05

### Fixed

- `ChangeSet.Version` names the lowest protocol version that can express the set's changes, not the highest this library speaks. Version 1.2.0 stamped every set with 4, so a host that speaks protocol 3 or lower (RecursiveAI.OneApp 1.1 and 1.0) refused every commit at launch. Now a set is 4 only when a `SetProperty` carries a boolean or number (`PropertyKind.Boolean`, `PropertyKind.Number`: typed script properties of custom elements), 3 when it scrolls, 2 when it creates a namespaced element or moves focus, and 1 otherwise, so those hosts keep working with this version unless the app uses typed script properties. A host that implements protocol 3 still refuses a protocol 4 set. `ChangeSetProtocol.Version` stays 4. The reference document accepts every version up to 4.
- Corrected wording: the compiler matches proxy attributes by their metadata name (`RecursiveAI.OneWebRuntime.Proxies.JsElementAttribute`, `JsNameAttribute`, `JsSlotAttribute`), which a proxy generator or the app itself declares; no package of that name is required.
- Diagnostic help links point at the published diagnostics page.

## [1.2.0] - 2026-12-05

### Added

- Custom elements in templates. Any valid custom element name (`<x-chart>`) is created as an element of that name, with its children in the light DOM and `slot` attributes kept; attributes are unchecked strings and `on:` takes any event name. Invalid hyphenated names (upper case, reserved such as `font-face`) are `OUI0080`.
- Typed script-element proxies. A class marked with an attribute whose metadata name is `RecursiveAI.OneWebRuntime.Proxies.JsElementAttribute` (and optionally `JsSlotAttribute`; declared by a proxy generator or by the app, no package is required) makes the compiler check the element: properties against the class's public settable properties and types (`OUI0081`, `OUI0083`), sent as `SetProperty` changes; `on:` against its C# events (`OUI0082`), subscribed on the proxy object; `ref` as `ElementRef<TProxy>`; unknown slots as the warning `OUI0084`. New public API: `IElementProxyHost`, `UiContext.ElementProxies`, `ElementRef<TProxy>`, `Scope.Prop`, `Scope.WithProxy`, `Scope.Ref<TProxy>`. A proxy is requested only after the commit that created the element has been applied (events are subscribed then; `ElementRef<TProxy>.Proxy` throws before). See `docs/markup.md`.
- `ComponentRegistry`: top-level components by custom element tag, for a host that defines the elements itself.
- `slot` is accepted as an attribute on any element.
- Change-set protocol 4: `SetProperty` carries the value's type, `Change.ValueKind` (`PropertyKind`: `None`, `Null`, `Text`, `Boolean`, `Number`) and `Change.Number` (a double), so a script host sets `false`, `3` or `null` rather than text. `Change.Value` stays the text form. New public API: `PropertyKind`, the two new optional `Change` members, `UiContext.SetProperty(int, string, string?, PropertyKind)`, `Scope.Prop(int, string, PropertyKind, ulong, Func<string?>)`. See `docs/change-sets.md`.
- An attribute named `RecursiveAI.OneWebRuntime.Proxies.JsNameAttribute` (matched by metadata name only; any generator or the app can declare it) states names: the script property name for `SetProperty`, and the DOM event type an `on:` handler matches. `JsSlotAttribute` is documented in `docs/markup.md`.

### Changed

- `UiContext.SetProperty` takes a nullable value (null sets the property to `null`; `SetProperty` changes carry it as a null `Value`). Warnings no longer stop a component from being generated.

### Fixed

- Tests pin that generated code names every library type (state, parameter, proxy property and event types, enum members, generics, nested types, nullable, arrays, tuples) with `global::`, so a component's file needs no `using` for them. The compiler already did; no change to generated code.
- Markup compiler: a component tag resolves by C# lookup among component classes only. A class nested in another class is a candidate only inside that class (and classes nested in it or derived from it), so a private nested class or component named like a library component (`Tabs`) no longer hides it in other templates.
- Markup compiler: a component class nested in another type is reported as `OUI0003` (it was `OUI0001`); `ref` on a component tag is reported once, as `OUI0070`, without a second `OUI0060`; a nested rule inside a rule block is `OUI0103` (it was `OUI0100`); `@font-face` accepts its descriptors (`src`, `font-display`, `unicode-range` and the rest of CSS Fonts 4 section 4) instead of rejecting them as unknown properties.
- Reference document selectors follow Selectors Level 4: an attribute selector needs a name, a matcher from `=`, `~=`, `|=`, `^=`, `$=`, `*=` and a value that is an identifier or a string (`[a=1]`, `[a!=b]`, `[a=]` and `[=1]` are syntax errors), accepts the `i` and `s` flags, and is closed at the end of the input (`[a` is `[a]`, `:not(.x` is `:not(.x)`); a pseudo-element such as `li::before` is valid and matches no element; `:checked` honours the `checked` attribute of an `input` until the property is set.
- `Element.ScrollTo` and the scroll offset setters leave an axis alone when its `overflow` is `visible`, as documented.
- `Color.Hex` throws `FormatException` when the text has no leading `#`, as documented.

## [1.1.0] - 2026-12-04

### Added

- Programmatic scrolling. `ElementRef.ScrollIntoView(block, inline, behavior)`, `ScrollTo`, `ScrollBy` and the `ScrollTop`/`ScrollLeft` properties, and the same on `UiContext` by node id, with the `ScrollAlignment` and `ScrollBehavior` enums. They record three new change kinds, `ScrollIntoView`, `ScrollTo` and `ScrollBy`, so `ChangeSetProtocol.Version` is now 3 (versions 1 and 2 change nothing); the reference document implements the CSSOM View algorithm and reads the result back through its queries. See `docs/change-sets.md`.
- Template reload for development builds. `TemplateReload.Apply(component, templateText)` (namespace `OneUI.HotReload`) rebuilds a mounted component's nodes from an edited `.html` in place: the component's state, child components of a tag that stays (their state too), focus, typed text and scroll position stay. The new template is read with the compiler's own parser and checks, so a mistake comes back as the same `OUI` diagnostics with file, line and column; a template that needs something the running build does not have (a member, a changed expression, a handler or component it did not use) comes back as `NeedsRebuild` naming each cause and changes nothing. See `docs/markup.md`.
- With the `OneUIHotReload` MSBuild property (true when `Configuration` is `Debug`, false otherwise) the markup compiler also writes a table of each template's expressions, handlers and child components by their text, the line of every element (`UiContext.TryGetSource`, `SourceLocation`) and `Component.TrySetState(name, value)`. With it false none of this is generated, and the `OneUI.HotReload.Enabled` feature switch lets the trimmer and NativeAOT remove the code that reads it; generated Release code is unchanged.
- New hidden members for generated code: `Component.RegisterHotTable`, `Scope.Source`, `OneUI.GeneratorSupport.HotTable`, `EachBridge`, `HotSupport`.

### Changed

- A component's scoped CSS is generated as a static method (`__Css()`) instead of a `const`, so saving only the stylesheet under `dotnet watch` is a supported hot reload edit instead of a rude edit that restarts the app. Generated Release code differs only by the method wrapper around the same literal.

## [1.0.0] - 2026-12-01

### Changed
- The CSS table tool pins the stable OneHtml 1.7.0 and OneRender 1.5.0.
- The tools project pins OneHtml 1.7.0-preview.3 (fixes an AccessViolation and memory corruption on Apple silicon and arm64 Linux).
- The CSS table is regenerated against OneRender 1.5.0-preview.4: `cursor`, `text-overflow`, `scrollbar-width`, `scrollbar-color` and `scrollbar-gutter` are accepted in component stylesheets. The tool pins match the versions OneApp uses.
- The markup build (`RecursiveAI.OneUI.targets`: the `.html` and `.css` component items) is packed under `buildTransitive/` instead of `build/`, so a project that references only a package built on OneUI gets it, and the generator, without referencing OneUI itself.

### Changed (API)

- Types that only generated code uses moved to the new `OneUI.GeneratorSupport` namespace and are hidden from IntelliSense (`EditorBrowsable(Never)`, documented as not a stable authoring API): `OneUI.Components.Fmt` → `OneUI.GeneratorSupport.Fmt`, `OneUI.Components.SlotContent` → `OneUI.GeneratorSupport.SlotContent`, `OneUI.Components.ComponentSlotsAttribute` → `OneUI.GeneratorSupport.ComponentSlotsAttribute`. `Component.SetState`, `SetSlot`, `TryGetState`, `StateNames`, `Scope.Param`, `Scope.ItemDeps` and `Scope.AllDeps` are hidden the same way. The compiler emits the new names; rebuild assemblies generated by an earlier version (an old library's `ComponentSlots` attribute is no longer read). `Scope`, `BlockBuilder`, `Row<T>` and `RowBuilder<T>` stay in `OneUI.Components` because components written without markup use them. See `docs/markup.md`.

- `UiKit.SetTreeClipboard(UiTree, IClipboard)` is public. A host calls it once per tree to connect text fields to the system clipboard; a second call replaces the first (it used to throw) and a null argument throws `ArgumentNullException`.
- `ChangeSetException` derives from `InvalidOperationException` (it was `Exception`), like `UiTreeException` and `TweenException`.
- `SelectorSyntaxException` and `UiStyleException` derive from `FormatException` (they were `Exception`), and `UiStyleException` is sealed.
- Documentation comments, README and PACKAGE.md describe OneUI as an application UI library; examples in them are checked by tests.

### Added

- CSS table regenerated from OneHtml 1.7.0-preview.2 and OneRender 1.5.0-preview.2. The engine's SVG renderer now takes presentation properties from the page cascade, so these pass instead of `OUI0101`: `fill`, `fill-opacity`, `fill-rule`, `clip-rule`, `stroke`, `stroke-width`, `stroke-opacity`, `stroke-linecap`, `stroke-linejoin`, `stroke-miterlimit`, `stroke-dasharray`, `stroke-dashoffset`, `paint-order`, `vector-effect`, `shape-rendering`, `text-rendering`, `text-anchor`, `dominant-baseline`, `writing-mode`, `color-interpolation`, `flood-color`, `flood-opacity`, `lighting-color`, `stop-color`, `stop-opacity`, `marker-start`, `marker-mid`, `marker-end`, `font-variant`. Keyword values of nine of them are checked (`OUI0102`). `color-rendering` stays rejected (`cursor`, `text-overflow`, `scrollbar-width` and `scrollbar-color` were accepted by the 1.0.0 table, below).
- Layout and focus queries for components: `IDocumentQueries` (implemented by a sink, defaulting through `UiContext.Queries`) with `GetBoundingClientRect`, `GetViewportSize`, `GetScrollMetrics`, `GetTabbableNodes`, `FocusFirstTabbable`, `GetActiveElement`, `Contains` and `IsInert` on `UiContext`, the same on `ElementRef`, and `UiContext.Commit()`. Every query commits pending changes first. The reference document answers from test-set boxes (`SetBox`, `BoxResolver`, `Viewport`, `SetScrollMetrics`). The change-set protocol stays at version 2.
- Timers: `IUiScheduler` set on `UiContext.Scheduler`, `UiContext.SetTimeout`/`SetInterval`, and protected `Component.SetTimeout`/`SetInterval` that cancel with the component; `ManualScheduler` for deterministic tests.
- Components from referenced assemblies: a template tag resolves component classes declared in any referenced assembly that uses OneUI, with parameters, slots (written into the library as `ComponentSlots` attributes) and scoped styles checked and applied as for local components; `OUI0064` for a name two references both declare.
- `ElementRef`, the `ref="{Member}"` markup attribute (`OUI0070`) and `ElementRef.Focus()`; change-set protocol version 2 adds `ChangeKind.Focus` and `ChangeKind.CreateElementNS` (existing kinds unchanged). The reference document tracks `ActiveElement` per the HTML focus rules, raises focus events, moves focus on Tab and implements label, Enter and Space activation for `Click` and `Press`.
- Inline `<svg>` in templates (shapes, gradients, clip paths and masks; presentation attributes; bound attributes) created in the SVG namespace.
- Generated members carry `<inheritdoc />`, so a library with `GenerateDocumentationFile` needs no `NoWarn`.
- The retained UI tree with its C# builder, CSS-model styling, flexbox layout, display-list painting, input routing, inspection and tweens, and the base kit of themed controls.
- Markup components: a template (`.html`), an optional scoped stylesheet (`.css`) and a partial class, compiled by a source generator that ships in the package into create code and fine-grained update code, with every binding, event, element, attribute and CSS property checked at build time (`OUI` diagnostics).
- The change-set protocol that every document backend consumes, and a reference document with selector queries and event dispatch for tests and the harness. See `docs/markup.md`, `docs/change-sets.md`, `docs/diagnostics.md`, `docs/css-support.md`.
