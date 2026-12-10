# Events

Markup binds a DOM event with `on:<type>="Handler"` (a method taking nothing or the payload class) or `on:<type>="{statement}"` (`e` is the payload). The payload
class is fixed by the type, as the table says, and a handler may take any base class of it (`MouseEvent` for a `PointerEvent`, `DomEvent` for anything). A name that is not
in the table is `OUI0020`; the wrong parameter type is `OUI0022`. Events come from the backend through `UiContext.Dispatch`; `DomEvent.PreventDefault()` and
`StopPropagation()` work as in the DOM, and `DomEvents.IsCancelable(type)` says which types a backend should honour `PreventDefault` for.

| Family | Types | Payload | Bubbles | Specification |
|---|---|---|---|---|
| Mouse | `click` `dblclick` `auxclick` `contextmenu` `mousedown` `mouseup` `mousemove` `mouseover` `mouseout` `mouseenter` `mouseleave` | `MouseEvent` | not `mouseenter`, `mouseleave` | UI Events |
| Pointer | `pointerdown` `pointerup` `pointermove` `pointerover` `pointerout` `pointerenter` `pointerleave` `pointercancel` `gotpointercapture` `lostpointercapture` | `PointerEvent` | not `pointerenter`, `pointerleave` | Pointer Events 3 |
| Wheel | `wheel` | `WheelEvent` | yes | UI Events |
| Keyboard | `keydown` `keyup` `keypress` (deprecated in the specification) | `KeyboardEvent` | yes | UI Events |
| Text input | `beforeinput` `input` `change` | `InputEvent` | yes | Input Events 2, HTML |
| Composition | `compositionstart` `compositionupdate` `compositionend` | `CompositionEvent` | yes | UI Events |
| Clipboard | `copy` `cut` `paste` | `ClipboardEvent` | yes | Clipboard API and events |
| Drag and drop | `dragstart` `drag` `dragenter` `dragover` `dragleave` `drop` `dragend` | `DragEvent` | yes | HTML, drag and drop |
| Touch | `touchstart` `touchmove` `touchend` `touchcancel` | `TouchEvent` | yes | Touch Events |
| Focus | `focus` `blur` `focusin` `focusout` | `FocusEvent` | `focusin`, `focusout` | UI Events |
| Selection | `select` `selectstart` `selectionchange` | `DomEvent` | not `selectionchange` | HTML, Selection API |
| Other | `submit` `reset` `scroll` `load` `error` `toggle` | `DomEvent` | not `scroll`, `load`, `error`, `toggle` | HTML |
| Element state | `cancel` `close` `beforetoggle` `slotchange` `cuechange` `formdata` `invalid` `contextlost` `contextrestored` `scrollend` `beforematch` `fullscreenchange` `fullscreenerror` | `DomEvent` | `slotchange`, `formdata`, `fullscreenchange`, `fullscreenerror`, `beforematch` only; `cancel`, `beforetoggle`, `invalid` and `contextlost` are cancelable | HTML: `cancel`/`close` on `dialog` (`cancel` also on `input type=file`), `beforetoggle`/`toggle` on popovers and `details`, `slotchange` on `slot`, `formdata` on `form`, `invalid` on form controls, `cuechange` on `track`, `contextlost`/`contextrestored` on `canvas` |
| Picture-in-picture | `enterpictureinpicture` `leavepictureinpicture` | `DomEvent` | yes | W3C Picture-in-Picture; on `video` (see [media.md](media.md)) |
| Media | `loadstart` `durationchange` `loadedmetadata` `loadeddata` `progress` `canplay` `canplaythrough` `play` `playing` `pause` `waiting` `seeking` `seeked` `timeupdate` `volumechange` `ratechange` `ended` `emptied` `abort` `stalled` | `DomEvent` | no | HTML §4.8.11.8; on `audio` and `video` (see [media.md](media.md)) |

`selectionchange` is delivered to every node that listens for it when the page's or a text control's selection changes (the DOM fires it at the document or the control; a
component has no document node to listen on). Not in the table because the spec's events need machinery a component does not have: `pointerrawupdate`, `beforecopy`, the legacy
`mousewheel` and `DOMMouseScroll`, `textInput`, and `dragexit`.

## Window and document

`<window on:type="Handler" />` and `<document on:type="Handler" />` add a listener to the page's window or document. The element creates no node and takes nothing but `on:` attributes
(anything else is `OUI0087`); it may sit anywhere in the template, including inside `<template if>` and `each` blocks, and the listener lives as long as that part of the template. A type the
target does not carry is `OUI0020`, and a handler is checked like any other (`OUI0021`, `OUI0022`).

| Target | Types of its own | Payload | Specification |
|---|---|---|---|
| `<window>` | `resize` | `ResizeEvent` (`InnerWidth`, `InnerHeight`) | CSSOM View |
| `<window>` | `beforeprint` `afterprint` `online` `offline` `languagechange` `pageshow` `pagehide` | `DomEvent` | HTML |
| `<window>`, `<document>` | `visibilitychange` | `VisibilityChangeEvent` (`Hidden`) | Page Visibility |
| `<document>` | `fullscreenchange` `fullscreenerror` | `DomEvent` | Fullscreen API |

Both also take every type in the table above (`keydown` for a shortcut that works wherever focus is, `paste`, `pointerup` to end a drag outside the element), with that type's payload.
They travel through the change-set protocol as listeners on two reserved node ids (version 5, [change-sets.md](change-sets.md#version-5-window-and-document-listeners)). The reference document
raises them for tests: `RaiseOnWindow(e)` and `RaiseOnDocument(e)` (which also reaches window listeners when the type bubbles), and `WindowListens(type)` / `DocumentListens(type)` say what is registered.

## Payloads

- **`MouseEvent`**: `Button`, `Buttons` (bitmask: 1 main, 2 secondary, 4 auxiliary, 8 back, 16 forward, 32 eraser), `Detail` (click count), `ClientX/Y`, `PageX/Y`, `OffsetX/Y`, `ScreenX/Y` in CSS pixels, `RelatedTarget` (node id or 0), `Modifiers` and `ShiftKey` `CtrlKey` `AltKey` `MetaKey`; `DeltaX/Y` for wheel.
- **`PointerEvent : MouseEvent`**: `PointerId` (mouse 1), `PointerType` (`"mouse"`, `"pen"`, `"touch"`), `IsPrimary`, `Width`, `Height`, `Pressure`, `TangentialPressure`, `TiltX`, `TiltY`, `Twist`, `AltitudeAngle`, `AzimuthAngle`. Defaults describe a mouse.
- **`WheelEvent : MouseEvent`**: `DeltaZ`, `DeltaMode` (`Pixel`, `Line`, `Page`) in addition to `DeltaX/Y` and `Modifiers`.
- **`KeyboardEvent`**: `Key`, `Code`, `Repeat`, `IsComposing`, `Location` (`Standard`, `Left`, `Right`, `Numpad`), `Modifiers`.
- **`InputEvent`**: `Value`, `Checked` (form controls), `InputType` (`insertText`, `insertFromPaste`, `deleteContentBackward`, `insertCompositionText`, ...), `Data`, `IsComposing`, `DataTransfer` (rich pastes and drops). `beforeinput` is cancelable and precedes the edit.
- **`CompositionEvent`**: `Data`.
- **`ClipboardEvent`**: `ClipboardData`. On `paste` it holds the clipboard; on `copy` and `cut` a handler fills it and calls `PreventDefault()` to replace what is copied.
- **`DragEvent : MouseEvent`**: `DataTransfer`, one object for the whole drag. A `dragstart` handler fills it and sets `EffectAllowed`; calling `PreventDefault()` on `dragenter`/`dragover` accepts the drop and `DropEffect` says which operation; `drop` reads it.
- **`DataTransfer`**: `Types`, `GetData`/`SetData`/`ClearData` (`"text"` is `"text/plain"`, `"url"` is `"text/uri-list"`), `Files` (`DataTransferFile`: `Name`, `MimeType`, `Size`, `Open()`, and `Path`, the file's path on this machine where the host has one, `null` in a browser), `EffectAllowed`, `DropEffect` (`DragEffects`: `None`, `Copy`, `Move`, `Link`, `All`).
- **`TouchEvent`**: `Touches`, `TargetTouches`, `ChangedTouches` (`TouchPoint`: `Identifier`, `Target`, `ClientX/Y`, `PageX/Y`, `ScreenX/Y`, `RadiusX/Y`, `RotationAngle`, `Force`), `Modifiers`.

## Who raises what

The reference document (`ReferenceDocument`) raises every family for tests: `Click`, `Press`, `Input` (with `beforeinput`), `RaisePointer`, `Wheel`, `Paste`, `Copy`, `Cut`, `Compose`, `Drag`, `Touch`,
`SelectionChange`, or `Dispatch` with any event. Pointer, wheel, clipboard, drag, touch, composition and selection events from a real window or the browser come from the host that
backs the context; the native engine and the browser bridge fill the fields above, and a host sends the class the table names.

A host written before `PointerEvent` and `WheelEvent` existed, and so sending a plain `MouseEvent` for a pointer type or `wheel`, keeps working: `UiContext.Dispatch` upgrades it before handlers run. A pointer type becomes a `PointerEvent` for a mouse (`PointerId` 1, primary, 1 by 1 contact, `Pressure` 0.5 while `Buttons` is non-zero and 0 otherwise); `wheel` becomes a `WheelEvent` in pixels. Handlers typed `MouseEvent` or the new class both run, and `PreventDefault()` and `StopPropagation()` on the upgraded event reach the event the host sent.
