# Canvas 2D

A component draws on a `<canvas>` from C# with `CanvasContext2D`, shaped after the HTML Standard's `CanvasRenderingContext2D` (§4.12.5.1) with C# names. The same code runs on every backend: OneUI records the calls as a command list and hands it to the backend (`ICanvasHost`), which rasterizes it natively or replays it into the browser's own 2D context. OneUI holds no pixels and references no engine.

```csharp
public partial class Chart
{
    [State] public partial int Width { get; set; }       // <canvas ref="{Surface}" width="{Width}" height="120">
    public ElementRef Surface { get; } = new();

    protected override void OnMounted() => Redraw();

    private void Redraw()
    {
        CanvasContext2D g = Surface.GetContext2D();
        CanvasGradient fill = CanvasGradient.Linear(0, 0, 0, 120);
        fill.AddColorStop(0, "#2563eb");
        fill.AddColorStop(1, "#93c5fd");
        g.FillStyle = fill;
        for (int i = 0; i < Values.Count; i++)
        {
            g.FillRect(10 + i * 24, 110 - Values[i], 18, Values[i]);
        }

        g.Font = "12px sans-serif";
        g.FillText("sales", 10, 14);
    }
}
```

## Getting a context

`ElementRef.GetContext2D()` (or `UiContext.GetCanvas2D(node)`) returns the context of a `canvas` element the component created; every call returns the same object while the element exists. It throws `InvalidOperationException` for an unbound reference, a node that is not a canvas, or a removed canvas. Use it on the UI thread, from `OnMounted` or later.

## Batching

Calls only record. The commands go to the backend with the commit of the batch they were made in: an event handler that draws a thousand shapes sends one frame, and a state change that redraws and updates text commits both together. Outside a batch each call sends its own frame, so wrap bulk drawing in `UiContext.Batch`. Nothing runs on a timer; a canvas nobody draws on costs nothing, and drawing in a component without a host (`UiContext.CanvasHost` null) is dropped at the commit so nothing accumulates. Canvas drawing does not use the change-set protocol: `ChangeSetProtocol.Version` is unchanged.

## The bitmap and its size

The bitmap is `width` × `height` pixels from the element's attributes (300 × 150 when absent or not a non-negative integer, HTML Standard §4.12.5). Setting either attribute — in markup (`width="{W}"`), with `CanvasContext2D.Width`/`Height`, or `SetAttribute` — **replaces the bitmap**: it becomes transparent black, the drawing state returns to its defaults and the path and the state stack are emptied. The spec does this even when the value is the same; so does this. A literal that is not a whole number (`width="abc"`) is a build error, `OUI0086`. The CSS size of the element is the document's business and is independent of the bitmap size.

## The command stream (the backend seam)

`ICanvasHost.SubmitCanvas(CanvasFrame)` is called after the change set that created the canvas or changed its attributes was applied, on the UI thread: once per canvas per commit, except that `DrawImage` or a pattern whose source is a canvas with drawing still waiting first closes the waiting frames. A commit can then send several frames for one canvas; a host replays frames in the order it receives them, and the source holds what was drawn before the call. A `CanvasFrame` is immutable and holds:

| Member | Meaning |
|---|---|
| `Node` | The canvas element's node id. |
| `Width`, `Height` | The bitmap size in pixels. |
| `Reset` | True: (re)create a transparent bitmap of that size with the state at its defaults (identity transform, no clip, empty path and stack), then run the commands. False: continue on the existing bitmap and state. The first frame of a canvas has it set. A reset with nothing drawn is only sent when a bitmap was sent before, to clear it. |
| `Commands` | `CanvasCommand`s in call order. |

A `CanvasCommand` is `Op` plus `A`–`F` (numbers), `Text` (a string or an enumerated name spelled as the specification spells it), `Arg` (an immutable snapshot object) and `Numbers` (a list). The state is part of the stream (setters are commands, `Save`/`Restore` are commands), so a backend replays them onto its own context. `CanvasOp` documents the arguments of each operation in its XML docs; the groups:

- **State and transform:** `Save`, `Restore` (recorded only when the stack is not empty), `Reset`, `Scale`, `Rotate`, `Translate`, `Transform`, `SetTransform`.
- **Styles:** `SetFillStyle`/`SetStrokeStyle` (`Arg` = `CanvasPaint`: a CSS colour string, a `CanvasGradient` (linear, radial, conic) or a `CanvasPattern`), `UpdateGradient`/`UpdatePattern` (see *Live gradients and patterns*), `SetGlobalAlpha`, `SetGlobalCompositeOperation` (all 26 operations), `SetFilter`, `SetImageSmoothingEnabled`/`Quality`.
- **Lines and shadows:** `SetLineWidth`, `SetLineCap`, `SetLineJoin`, `SetMiterLimit`, `SetLineDash`, `SetLineDashOffset`, `SetShadowBlur`/`Color`/`OffsetX`/`OffsetY`.
- **Text:** `SetFont`, `SetTextAlign`, `SetTextBaseline`, `SetDirection`, `SetLetterSpacing`, `SetWordSpacing`, `SetFontKerning`, `SetTextRendering`, `SetFontStretch`, `SetFontVariantCaps`, `SetLang`, `FillText`, `StrokeText`. The same state reaches `MeasureText` in `CanvasTextStyle`.
- **Focus:** `DrawFocusIfNeeded` (see *Focus rings*).
- **Drawing:** `ClearRect`, `FillRect`, `StrokeRect`, `Fill`, `Stroke`, `Clip` (default path), `FillPath`, `StrokePath`, `ClipPath` (`Arg` = `CanvasPath`), `DrawImage` (`Arg` = `CanvasImageSource`, `Numbers` of length 2, 4 or 8 — the three forms of `drawImage`), `PutImageData`.
- **The default path:** `BeginPath`, `ClosePath`, `MoveTo`, `LineTo`, `BezierCurveTo`, `QuadraticCurveTo`, `Arc`, `ArcTo`, `Ellipse`, `Rect`, `RoundRect`. A `CanvasPath` (`Path2D`) holds the same operations in `Segments`.

Colour, `font`, `filter` and shadow-colour values reach the backend as the strings the component wrote, in CSS syntax; the backend parses them, and ignores one it cannot parse as the specification says for the setters. Numbers that are not finite never reach the stream (the specification ignores such calls), nor do values the setters ignore (a negative `LineWidth`, a `GlobalAlpha` outside 0 to 1). Path arguments are copied when used, so a later `LineTo` does not change what was already recorded. Gradients and patterns are live, below.

`ICanvasHost` also answers the two questions OneUI cannot: `MeasureText(node, text, style)` and `GetImageData(node, x, y, w, h)`. Both run after pending changes were committed, and both return `null` for "not available", which the caller sees as `CanvasUnavailableException`. The sink usually implements `ICanvasHost`; `UiContext.CanvasHost` overrides it.

## Live gradients and patterns

As in a browser, `FillStyle`/`StrokeStyle` hold the gradient object itself: a stop added after the assignment (`AddColorStop`), or a transform set on a pattern (`SetTransform`), applies to the draws that follow, and not to the ones before. The stream stays a plain ordered replay. Each `SetFillStyle`/`SetStrokeStyle` carries an immutable snapshot whose `CanvasGradient.Id` or `CanvasPattern.Id` names the object, and every later change is one more command, `UpdateGradient` or `UpdatePattern`, with a new snapshot of the same id. A backend keeps one native gradient per id; on an update it replaces the stops for that id in the current state and in every state on its save stack, since all of them referred to the same object. A gradient used on two canvases sends its update to both. The recorded snapshots throw if changed.

## Stream version and settings

`CanvasProtocol.Version` is 2 and `CanvasFrame.Version` says what a frame may use. Version 1 is everything up to `PutImageData`. Version 2 adds the operations `SetFontKerning`, `SetTextRendering`, `SetFontStretch`, `SetFontVariantCaps`, `SetLang`, `DrawFocusIfNeeded`, `UpdateGradient` and `UpdatePattern` (appended to `CanvasOp`, so version 1 numbers did not move), the gradient and pattern ids, `CanvasFrame.Settings`, and `ICanvasHost.ToDataUrlAsync`/`ToBlobAsync`. A backend written for version 1 keeps drawing and ignores what it does not know.

`getContext("2d", settings)` is `ElementRef.GetContext2D(CanvasContextSettings)` (or `UiContext.GetCanvas2D(node, settings)`): `Alpha` (default true; false makes the bitmap opaque, starting opaque black, after every reset), `ColorSpace` (`Srgb`, `DisplayP3`), `WillReadFrequently` and `Desynchronized` (hints). The first call fixes them, later calls return the same context and ignore theirs, and `GetContextAttributes()` returns them. They reach the backend on every frame as `CanvasFrame.Settings`.

## Text state

`FontKerning`, `TextRendering`, `FontStretch`, `FontVariantCaps`, `Lang`, `Direction`, `LetterSpacing` and `WordSpacing` are state like `Font`: saved, restored and reset with the context. Enumerations ignore undefined values; `LetterSpacing`/`WordSpacing` ignore anything that is not a CSS length and `Lang` anything that is not shaped like a BCP 47 tag (or `inherit`), as the specification says for invalid values.

## Focus rings

`DrawFocusIfNeeded(element)` and `DrawFocusIfNeeded(path, element)` record `DrawFocusIfNeeded` (`A` = element node, `Arg` = the path or null for the default path, `B` = 1/0 for focused or not when the call was made, -1 when the backend answers no focus queries, `Numbers` = the path's bounding box in bitmap coordinates). The backend draws its platform focus ring around the path when the element is focused. When the backend answers document queries, an element that is not inside the canvas is ignored, as the specification says. The bounds are also what the specification reports to accessibility: `GetFocusRingBounds(node)` and `FocusRings` give them in bitmap coordinates (add the canvas's own box to get the viewport). A path with no points records nothing.

## Encoding the bitmap

`ElementRef.ToDataUrlAsync(type, quality)` and `ToBlobAsync(type, quality)` (also on the context) commit what was drawn and ask `ICanvasHost.ToDataUrlAsync`/`ToBlobAsync`, which encode. A bitmap with no pixels answers `data:,` and a null blob without asking. A type other than `image/jpeg` or `image/webp` is `image/png`, and the quality reaches the backend only when it is from 0 to 1. A backend with no encoder (the default, and `ReferenceDocument`) makes the task fail with `CanvasUnavailableException`. Cross-origin tainting does not exist here, so there is no `SecurityError`.

## Filter

`Filter` checks its string against Filter Effects Level 1: `none` or a list of `blur()`, `brightness()`, `contrast()`, `drop-shadow()`, `grayscale()`, `hue-rotate()`, `invert()`, `opacity()`, `saturate()`, `sepia()` and `url()`, each with its argument type (a non-negative length for `blur`, a non-negative number or percentage for the amount functions, an angle or 0 for `hue-rotate`, two or three lengths and an optional colour for `drop-shadow`; `calc()` and friends pass unevaluated). An invalid string is ignored and the old value stays. Colour names and the target of `url()` are not looked up here; the backend ignores a colour it cannot parse. Applying the filter is the backend's.

## Path2D

`CanvasPath` is the builder: `MoveTo`, `LineTo`, `BezierCurveTo`, `QuadraticCurveTo`, `Arc`, `ArcTo`, `Ellipse`, `Rect`, `RoundRect`, `ClosePath`, `AddPath(path, matrix)` and `Contains`. `RoundRect` takes circular radii as numbers or elliptical ones as `CanvasCornerRadius(x, y)` (the `DOMPointInit` form); the command carries all eight values, already scaled to fit. `new CanvasPath("M10 10 h 80 v 80 z")` parses SVG path data (SVG 2 §9.3: every command in both cases, implicit repeats, compact numbers and arc flags); like the browser's `Path2D(d)` it keeps what came before the first error, and `CanvasPath.TryParse` reports whether the whole string was valid. An SVG arc becomes an `Ellipse` operation. `AddPath` with a transform other than the identity writes the copy as lines and cubics.

Arguments the specification turns into exceptions throw `ArgumentOutOfRangeException` (a negative radius, a zero-size `ImageData`, `AddColorStop` outside 0 to 1); arguments it ignores are ignored.

## Answered without the backend

`IsPointInPath` (fill rules `NonZero` and `EvenOdd`, the transform in force when each operation was added, as the specification has it) and `IsPointInStroke` (the stroke's outline: line width, caps, joins with the miter limit, dash pattern and offset, and the current transform, so a non-uniform scale gives an elliptical pen; exact for lines, and curves are flattened finely; a dashed closed subpath starts its pattern at its first point and does not join the last dash to the first), `GetTransform`, `GetLineDash`, every state getter, `CreateImageData` (`new ImageData(w, h)`), and the gradient and pattern factories (`CanvasGradient.Linear/Radial/Conic`, `new CanvasPattern(source, repetition)`).

## The reference document

`ReferenceDocument` implements `ICanvasHost` for tests: `CanvasFrames(node)` returns every frame, `CanvasCommands(node)` the commands since the bitmap was last replaced. `MeasureText` is an approximation (0.6 em per UTF-16 unit, ascent 0.8 em, descent 0.2 em, the em being the first `px` size in the font string, 10 when there is none) and `GetImageData` is not available.
