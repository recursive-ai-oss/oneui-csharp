# Change sets

The seam between components and whatever shows them. A `UiContext` collects the mutations that components make and hands them to an
`IChangeSink` as one `ChangeSet` per batch; the sink is a document: the reference document in this package, and the native and
browser backends in RecursiveAI.OneApp. Version `ChangeSetProtocol.Version` = 6 (see [Version 2](#version-2-svg-elements-and-focus), [Version 3](#version-3-programmatic-scrolling), [Version 4](#version-4-typed-property-values), [Version 5](#version-5-window-and-document-listeners) and [Version 6](#version-6-dialogs-popovers-and-fullscreen)).

## Nodes and ids

Ids are integers allocated by the context, starting at 2; id `ChangeSetProtocol.RootNode` (1) is the container the sink owns, and top-level
components are inserted into it. A node is created detached (`CreateElement`, `CreateText`) before anything else mentions its id. Ids are never reused,
so a sink can keep a plain array or dictionary indexed by id, and a bridge can send ids over a boundary without tracking lifetimes.

## Changes

`Change(Kind, Node, Other, Before, Name, Value)`:

| Kind | Fields |
|---|---|
| `CreateElement` | `Node` new id, `Name` lower-case tag |
| `CreateText` | `Node` new id, `Value` data |
| `Insert` | `Node` parent, `Other` detached child, `Before` sibling or 0 to append |
| `Move` | as `Insert`, for a node already in the tree (identity and listeners kept) |
| `Remove` | `Node`; the subtree is destroyed, its listeners with it |
| `SetAttribute` / `RemoveAttribute` | `Node`, `Name`, `Value`. `class` replaces the whole class list |
| `SetText` | `Node`, `Value` |
| `AddClass` / `RemoveClass` | `Node`, `Name` |
| `SetStyle` / `RemoveStyle` | `Node`, `Name` property (or `--custom`), `Value` |
| `SetProperty` | `Node`, `Name` (`value`, `checked`, or a custom element's property in camelCase), `Value` as text (`"true"`/`"false"` for booleans), or `null` for a custom element property set to `null`; from version 4 also `ValueKind` and `Number` ([Version 4](#version-4-typed-property-values)) |
| `AddListener` / `RemoveListener` | `Node`, `Name` DOM event type |
| `AddStyleSheet` | `Name` key (added once), `Value` CSS text for the whole document |
| `CreateElementNS` (2) | `Node` new id, `Name` local name with its case kept, `Value` namespace URI |
| `Focus` (2) | `Node` the element to focus |

A `ChangeSet` carries `Version`, the lowest protocol version that can express its changes (6 for a dialog, popover or fullscreen command, 5 for a window or document listener, 4 for a typed boolean or number property, 3 for a scroll, 2 for `CreateElementNS` or `Focus`, otherwise 1; `ChangeSetProtocol.Version` is the highest the library speaks), so a backend of an older version keeps working until the app uses something newer, a `Sequence` (1, 2, 3, … per context) and the ordered changes. The sink applies a set atomically and may
throw `ChangeSetException` for a change that names a missing node, a cycle, or an element where text is expected. Within a set, an
`Insert` of a subtree always comes after the creation of every node in it.

## Version 2: SVG elements and focus

Version 2 adds two kinds, `CreateElementNS` (numeric value 16) and `Focus` (17), and changes nothing else; every version 1 change keeps its
meaning and encoding. A sink that implements version 2 also accepts version 1 sets, and refuses any version above 2.

**Namespaces.** `CreateElement` creates an HTML element, as before. `CreateElementNS` creates a detached element in the namespace `Value`;
the producer uses it for every element inside an `<svg>` template, with `Value` = `ChangeSetProtocol.SvgNamespace`
(`http://www.w3.org/2000/svg`) and `Name` = the local name exactly as written (`svg`, `path`, `linearGradient`). A DOM backend calls
`document.createElementNS(Value, Name)`. The namespace is carried only by this change; there is no prefix in names and no namespaced
attribute change. Everything after creation uses the ordinary kinds: `SetAttribute` / `RemoveAttribute` with the name as given (`viewBox`,
`stroke-width`; a DOM backend calls `setAttribute(name, value)`, which keeps the case on an SVG element), `AddClass` / `RemoveClass` and
`SetAttribute("class")` (a backend must not assume `className` is a string on SVG; use `classList` or `setAttribute`), `SetStyle` (`element.style`),
`AddListener` and `Insert` into HTML or SVG parents alike. References between SVG parts use `href`, never `xlink:href`.

**Focus.** `Focus` asks the document to do what the DOM's `element.focus()` does to `Node`, once the whole set has been applied (so a node
created and inserted in the same set can be focused). If the node is not a focusable area, is disabled, hidden or detached, nothing happens and
nothing is reported; there is no failure to handle. A DOM backend calls `element.focus()`; a native backend follows the HTML focusing steps.
Focus moves produce `blur`, `focusout`, `focus` and `focusin` for the elements involved, which reach the producer through the listeners the
producer added (`AddListener`) like any other event. A backend must deliver events that the browser raises *during* `element.focus()` after
the set has finished applying, never from inside `Apply`, because a sink is not re-entered. `focus` and `blur` do not bubble: deliver them to the target
node only; `focusin` and `focusout` bubble, so deliver them to each node on the path that listens. Removing the focused element leaves no
element focused and raises no event. There is no `Blur` change; focus leaves an element when another gets it or when it is removed.

In markup, `ref="{Member}"` binds an `ElementRef` to an element and `ElementRef.Focus()` records the change (`UiContext.Focus(node)` is the low-level call).

## Version 3: programmatic scrolling

Version 3 adds three kinds, `ScrollIntoView` (18), `ScrollTo` (19) and `ScrollBy` (20), and changes nothing else. A sink that implements version 3 also accepts versions 1 and 2, and refuses any version above 3. Scrolls are ordered with the other changes of the set: a sink applies each one against the layout as the changes before it left it (laying out first if it must), so a node created and inserted earlier in the set can be scrolled to.

| Kind | `Node` | `Name` | `Value` | `Other` |
|---|---|---|---|---|
| `ScrollIntoView` | the element | block alignment | inline alignment | behavior |
| `ScrollTo` | the scroll container | left, CSS px, or `null` | top, CSS px, or `null` | behavior |
| `ScrollBy` | the scroll container | horizontal offset, CSS px, or `null` (0) | vertical offset, CSS px, or `null` (0) | behavior |

- Alignments are the text `start`, `center`, `end` or `nearest`. Behavior is a number: 0 `auto`, 1 `instant`, 2 `smooth` (`ScrollBehavior`). Numbers are invariant-culture decimal text with a `.` separator (`"120"`, `"-0.5"`); `null` on `ScrollTo` leaves that axis where it is. A DOM backend parses them with `Number()`; a non-finite number counts as 0, as CSSOM View's `ScrollToOptions` normalisation does. A sink may refuse text it cannot parse with `ChangeSetException`.
- `ScrollIntoView` is `element.scrollIntoView({ block, inline, behavior })` (CSSOM View, "scroll an element into view"). For each scroll container above the element, innermost first, the element's border box edges are aligned with the container's visible padding box on each axis, then the position is clamped to the container's scrollable range; the next container up is handled with the element's box as it now is. `nearest` scrolls the shorter way: nothing when the element's edges are both inside, or its edges are on both sides of the container's; otherwise it aligns the start edges when the element starts outside and is narrower than the container (or ends outside and is wider), and the end edges in the other two cases. The DOM default is `block: start`, `inline: nearest`, which `UiContext.ScrollIntoView` and `ElementRef.ScrollIntoView` use. Nothing happens for an element that has no box (`display: none`, detached). A DOM backend calls `element.scrollIntoView({ block, inline, behavior })` with the behavior mapped to `"auto"`, `"instant"` or `"smooth"`.
- `ScrollTo` is `element.scrollTo({ left, top, behavior })`, and assigning `scrollLeft` or `scrollTop` (`ElementRef.ScrollLeft`/`ScrollTop`) is a `ScrollTo` with the other axis `null`. `ScrollBy` is `element.scrollBy({ left, top, behavior })`. The target position is clamped to `0 … scrollWidth − clientWidth` (and the height equivalent). An element that is not a scroll container is left alone. The reference document treats `overflow` of `auto`, `scroll` or `hidden` (inline style) as a container, since `hidden` boxes scroll programmatically.
- Behavior `auto` follows the container's CSS `scroll-behavior`; `instant` jumps; `smooth` animates where the backend can, and a backend that does not animate jumps, as the reference document does. The result of a scroll is read back through the queries below (`GetScrollMetrics` and `GetBoundingClientRect` after a commit); a smooth scroll that is still running is reported as the backend sees it.
- Not covered: `scroll-padding`, `scroll-margin`, scroll snapping and scrolling the viewport itself (a document-level scroll is the backend's own business). The reference document implements none of them.

## Version 4: typed property values

Version 4 adds two fields to `Change`, used by `SetProperty` only, and changes nothing else. A sink that implements version 4 also accepts versions 1 to 3 and refuses any version above 4. Text alone loses the type that a script host needs (`el.muted = "false"` is truthy, `el.volume = "3"` is a string), so a custom element's property carries its kind:

| `ValueKind` | `Value` | `Number` | A script host sets |
|---|---|---|---|
| `None` (0) | the text | 0 | text, `null` if `Value` is `null` (producers before version 4, and the form properties `value` and `checked`, which sinks treat by name) |
| `Null` | `null` | 0 | `null` |
| `Text` | the string | 0 | that string (enums by member name, a `char` as a one-character string) |
| `Boolean` | `"true"` or `"false"` | 1 or 0 | `true` or `false` |
| `Number` | invariant-culture text | the value as a double | that number (every integer up to 2^53 exactly; `NaN` and the infinities as such) |

`Value` is always the text form, so a sink that ignores the new fields (the reference document) behaves as before. `UiContext.SetProperty(node, name, value, kind)` records one; the three-argument overload records `None`.

## Version 5: window and document listeners

Version 5 changes no field. `AddListener` and `RemoveListener` may name two reserved node ids instead of an element: `ChangeSetProtocol.WindowNode` (-1) and `ChangeSetProtocol.DocumentNode` (-2). Negative ids are never allocated to nodes. A sink that implements version 5 also accepts versions 1 to 4 and refuses any version above 5; `ChangeSet.Version` is 5 only for a set that adds or removes such a listener.

- The backend adds the listener to the page's `window` or `document` (in a browser, `window.addEventListener(type, ...)`; natively, to the window it draws into) and calls `UiContext.Dispatch(WindowNode or DocumentNode, e)` for each event. A `visibilitychange` on the document also goes to a window listener, as in the DOM (the backend reports it to both ids when both listen).
- Payloads: `resize` carries `ResizeEvent` (`InnerWidth`, `InnerHeight` in CSS pixels), `visibilitychange` carries `VisibilityChangeEvent` (`Hidden`), and `beforeprint`, `afterprint`, `online`, `offline`, `languagechange`, `pageshow`, `pagehide`, `fullscreenchange` and `fullscreenerror` carry `DomEvent`. A window or document listener for any other standard event type (`keydown`, `paste`, ...) takes that type's usual payload.
- The listener is removed (a recorded `RemoveListener`) when the part of the template that holds it goes away, even when the elements around it are removed in the same commit.

Markup writes them as `<window on:resize="Handler" />` and `<document on:visibilitychange="Handler" />` ([events.md](events.md)).

## Version 6: dialogs, popovers and fullscreen

Version 6 adds eight kinds and changes nothing else; a sink that implements it also accepts versions 1 to 5 and refuses any above 6. `ChangeSet.Version` is 6 only for a set that holds one of them.

| Kind | `Node` | `Value` | DOM call |
|---|---|---|---|
| `ShowModal` (21) | the `dialog` | | `dialog.showModal()` |
| `ShowDialog` (22) | the `dialog` | | `dialog.show()` |
| `CloseDialog` (23) | the `dialog` | the return value, or `null` to leave `returnValue` | `dialog.close(returnValue)` |
| `ShowPopover` (24) | the element with `popover` | | `showPopover()` |
| `HidePopover` (25) | the element | | `hidePopover()` |
| `TogglePopover` (26) | the element | `"true"` or `"false"` for `force`, or `null` | `togglePopover(force)` |
| `RequestFullscreen` (27) | the element | | `requestFullscreen()` |
| `ExitFullscreen` (28) | 0 | | `document.exitFullscreen()` |

- The producer decides the exceptions the HTML Standard lists before it records a command, from `IDocumentQueries.GetElementState` (below), so a sink may assume a valid command and never throws for one. `UiContext` and `ElementRef` throw `DomException` (`Name` is the DOMException name): `NotSupportedError` for a dialog method on a non-dialog or a popover method on an element without `popover`; `InvalidStateError` for `showModal()` on a dialog that is open but not modal, not in the document, or a showing popover, for `show()` on an open modal or a showing popover, and for showing a popover that is not in the document or is an open dialog. Already in the wanted state (`showModal()` on an open modal, `show()` on an open dialog, `close()` on a closed one, showing a showing popover) is a no-op and records nothing. A backend that answers no `GetElementState` gets every command unchecked.
- `showModal`: sets `open`, makes the dialog `:modal`, puts it in the top layer with a backdrop and makes the rest of the document inert; focus moves into the dialog. `close`: removes `open`, sets `returnValue` when given, restores focus to where it was before the modal, and queues a `close` event on the dialog. `returnValue` is assigned with a `SetProperty` of that name.
- Popovers: the element matches `:popover-open` while showing; `beforetoggle` then `toggle` are raised on it; showing an `auto` popover hides the other `auto` popovers that do not contain it; `manual` ones are left alone. Light dismiss (a click outside, Esc) and the `popovertarget` attributes are the backend's.
- Fullscreen: the outcome is a `fullscreenchange` on the element (entering, and leaving), or `fullscreenerror` when the request fails.
- The events carry a plain `DomEvent`; `ToggleEvent`'s `oldState` and `newState` are not modelled.

## Layout and focus queries, and timers

None of these travel through the change-set protocol.

**Queries.** A sink that can answer questions about the document it holds also implements `IDocumentQueries`; `UiContext.Queries` defaults to
the sink (assign it to supply them separately, and check `HasQueries`). Component code asks the context, or an `ElementRef`:

| Call | Answer (CSS pixels, CSSOM View names) |
|---|---|
| `GetBoundingClientRect(node)` / `ElementRef.GetBoundingClientRect()` | the border box in viewport coordinates (`DomRect`: `X Y Width Height Left Top Right Bottom`), or `null` for an element with no box (unknown, detached, `display: none`) |
| `GetViewportSize()` | `DomSize` (`innerWidth`, `innerHeight`) |
| `GetScrollMetrics(node)` | `ScrollMetrics`: `ScrollLeft ScrollTop ScrollWidth ScrollHeight ClientWidth ClientHeight`, or `null` |
| `GetTabbableNodes(root)` | the elements inside `root` that Tab reaches, in sequential focus order (positive `tabindex` ascending, then tree order); no negative `tabindex`, disabled, `hidden`, `display: none` or inert elements |
| `FocusFirstTabbable(root)` | records a `Focus` for the first of those; `false` when there is none |
| `GetElementState(node)` / `UiContext.GetElementState` | `ElementState`: `Connected IsDialog DialogOpen Modal Popover PopoverOpen ReturnValue Fullscreen`, or `null` when unknown. A default interface member answering `null`, so existing sinks still compile; `ElementRef.IsDialogOpen`, `IsPopoverOpen` and `ReturnValue` read it |
| `GetActiveElement()`, `Contains(ancestor, node)`, `IsInert(node)` | `document.activeElement` (0 for none), `Node.contains` (inclusive), and whether the element or an ancestor has `inert` |

Rule: every query first commits what has been recorded (recomputing dirty bindings), exactly like a forced synchronous layout, so an element created
or moved earlier in the same batch or handler has its box. `UiContext.Commit()` does the same without asking anything, for code that needs a fresh
`ElementRef` bound before it uses it. Queries throw `InvalidOperationException` from inside a binding expression or while a sink is applying a commit
(including events a sink delivers from inside `Apply`), and when the backend answers none. A sink implements the interface by answering from its
document as of the last commit, running layout first if it is stale; an unknown node id gets the "none" answer, never an exception.

The reference document answers from boxes a test chooses: `SetBox(selector, rect)`, `BoxResolver` (a function for tests that move things),
`Viewport`, `SetScrollMetrics`. An element with neither has no box. Focus answers use the same HTML rules as `Press`/`Focus`. Scroll offsets are
read-only; setting them is not part of the interface yet.

**Timers.** The host sets `UiContext.Scheduler` (`IUiScheduler.Schedule(delay, callback)`: run once on the UI thread, return a handle that cancels).
`UiContext.SetTimeout` and `SetInterval` run their callback as one batch, like an event handler, and return an `IDisposable` that cancels (also from
inside the callback). A component's protected `SetTimeout`/`SetInterval` do the same and cancel when the component is removed. Intervals are
re-armed when they fire, so a slow callback never queues extra runs. Tests use `ManualScheduler`: `Advance(span)` runs what is due, in order, each
at its own due time; `Now` and `PendingCount` show the state.

## Events back

The sink reports events through `UiContext.Dispatch(nodeId, DomEvent)` for each node on the path that has a listener (the listeners
it was told about by `AddListener`). `DomEvent` has `Type`, `Target`, `StopPropagation()` and `PreventDefault()`; the subclass for the type is
`DomEvents.PayloadOf(type)`: `MouseEvent`, `PointerEvent`, `WheelEvent`, `KeyboardEvent`, `InputEvent`, `CompositionEvent`, `ClipboardEvent`, `DragEvent`, `TouchEvent`, `FocusEvent`, `DomEvent` (the table and payload fields are in [events.md](events.md)). Events travel from the sink to the producer only, so adding payload fields or event types changes no protocol version. An event with the wrong payload class or no
listener is dropped and reported to `UiContext.Diagnostics`. One call runs that node's handlers as one batch: the state changes they make are one commit. An event with listeners on several nodes of its path is dispatched once for each of them, so a sink that receives a commit applies it at once, in the middle of the event: the next node's handlers find the document already changed, and so does the default action (a listener that disables or removes a submit button stops the submission).

## Batches

Outside a batch every state change commits immediately. `UiContext.Batch(action)` (and every `Dispatch`) defers: the dirty bindings run
once when the outermost batch ends, and the result is one `ChangeSet`. Lifecycle callbacks (`OnMounted`) run after the commit.

## For sinks

- The reference document (`OneUI.Components.Reference.ReferenceDocument`) is the model: it validates, keeps the commits, answers selector queries
  (`Query`, `QueryAll`, `Text`, `ToHtml`) and drives events for tests (`Click`, `Input`, `Press`, `Focus`, `Blur`, `Dispatch`). It also follows the
  HTML rules for focus and default actions, so component tests need no helpers:
  - `ActiveElement` and `IsFocused(selector)` mirror `document.activeElement`; `ReferenceDocument.IsFocusable(node)` is the focusable-area test
    (controls, links with `href`, `contenteditable`, any integer `tabindex`; not disabled, `hidden`, `inert` or `display: none` inline).
  - `Focus(selector)` and `Blur(selector)` move focus and raise `blur`, `focusout`, `focus`, `focusin` (with `RelatedTarget`) to listeners.
  - `Click(selector)` focuses the nearest focusable ancestor-or-self, then clicks. A checkbox toggles and a radio button selects (unless a handler called
    `PreventDefault`); a click on a `label` (or inside one, outside other interactive content) focuses its control (`for` or first labelable
    descendant) and clicks it; disabled controls ignore clicks.
  - `Press(key)` presses on the focused element, `Press(selector, key)` on a chosen one. Unless `keydown` is prevented: Tab moves focus along the
    tab order (positive `tabindex` first, then document order, Shift+Tab backwards, wrapping, `tabindex="-1"` skipped); Enter clicks a button,
    button-type input or link with `href`; Space (`" "`) clicks a button, button-type input, checkbox or radio button when released.
  - Elements are `DomNode`s with `Namespace` and `IsSvg`; selectors match type names case-sensitively on SVG elements.
- A backend that keeps its own tree needs (version 3) `CreateElementNS`, `Focus` and the three scroll kinds, and `Insert`/`Move` with a `Before` sibling, `Remove` of a subtree, and per-node attribute, class,
  inline-style, text and property setters. Nothing else is required to apply commits; queries are a separate, optional interface (below).
- Moves are minimal: a keyed list update moves only the rows outside the longest run that is already in order.

## Script-element proxies

A typed proxy for a custom element (`IElementProxyHost.GetProxy(node, tag)`) is requested only after `IChangeSink.Apply` has returned for the commit that created the element, in the same flush as `Component.OnMounted`. A sink must therefore have created its nodes by the time `Apply` returns, including a sink that bridges to another thread or runtime; the host then maps the node id to the element it holds. Subscriptions to the proxy's events are made at that point and removed when the owning block is disposed; a block disposed before its commit is applied never asks.
