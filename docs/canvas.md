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

`ICanvasHost.SubmitCanvas(CanvasFrame)` is called after the change set that created the canvas or changed its attributes was applied, once per canvas per commit, on the UI thread. A `CanvasFrame` is immutable and holds:

| Member | Meaning |
|---|---|
| `Node` | The canvas element's node id. |
| `Width`, `Height` | The bitmap size in pixels. |
| `Reset` | True: (re)create a transparent bitmap of that size with the state at its defaults (identity transform, no clip, empty path and stack), then run the commands. False: continue on the existing bitmap and state. The first frame of a canvas has it set. A reset with nothing drawn is only sent when a bitmap was sent before, to clear it. |
| `Commands` | `CanvasCommand`s in call order. |

A `CanvasCommand` is `Op` plus `A`–`F` (numbers), `Text` (a string or an enumerated name spelled as the specification spells it), `Arg` (an immutable snapshot object) and `Numbers` (a list). The state is part of the stream (setters are commands, `Save`/`Restore` are commands), so a backend replays them onto its own context. `CanvasOp` documents the arguments of each operation in its XML docs; the groups:

- **State and transform:** `Save`, `Restore` (recorded only when the stack is not empty), `Reset`, `Scale`, `Rotate`, `Translate`, `Transform`, `SetTransform`.
- **Styles:** `SetFillStyle`/`SetStrokeStyle` (`Arg` = `CanvasPaint`: a CSS colour string, a `CanvasGradient` (linear, radial, conic) or a `CanvasPattern`), `SetGlobalAlpha`, `SetGlobalCompositeOperation` (all 26 operations), `SetFilter`, `SetImageSmoothingEnabled`/`Quality`.
- **Lines and shadows:** `SetLineWidth`, `SetLineCap`, `SetLineJoin`, `SetMiterLimit`, `SetLineDash`, `SetLineDashOffset`, `SetShadowBlur`/`Color`/`OffsetX`/`OffsetY`.
- **Text:** `SetFont`, `SetTextAlign`, `SetTextBaseline`, `SetDirection`, `SetLetterSpacing`, `SetWordSpacing`, `FillText`, `StrokeText`.
- **Drawing:** `ClearRect`, `FillRect`, `StrokeRect`, `Fill`, `Stroke`, `Clip` (default path), `FillPath`, `StrokePath`, `ClipPath` (`Arg` = `CanvasPath`), `DrawImage` (`Arg` = `CanvasImageSource`, `Numbers` of length 2, 4 or 8 — the three forms of `drawImage`), `PutImageData`.
- **The default path:** `BeginPath`, `ClosePath`, `MoveTo`, `LineTo`, `BezierCurveTo`, `QuadraticCurveTo`, `Arc`, `ArcTo`, `Ellipse`, `Rect`, `RoundRect`. A `CanvasPath` (`Path2D`) holds the same operations in `Segments`.

Colour, `font`, `filter` and shadow-colour values reach the backend as the strings the component wrote, in CSS syntax; the backend parses them, and ignores one it cannot parse as the specification says for the setters. Numbers that are not finite never reach the stream (the specification ignores such calls), nor do values the setters ignore (a negative `LineWidth`, a `GlobalAlpha` outside 0 to 1). Gradients, patterns and path arguments are copied when used, so a later `AddColorStop` or `LineTo` does not change what was already recorded: add every stop before assigning the gradient.

`ICanvasHost` also answers the two questions OneUI cannot: `MeasureText(node, text, style)` and `GetImageData(node, x, y, w, h)`. Both run after pending changes were committed, and both return `null` for "not available", which the caller sees as `CanvasUnavailableException`. The sink usually implements `ICanvasHost`; `UiContext.CanvasHost` overrides it.

## Path2D

`CanvasPath` is the builder: `MoveTo`, `LineTo`, `BezierCurveTo`, `QuadraticCurveTo`, `Arc`, `ArcTo`, `Ellipse`, `Rect`, `RoundRect`, `ClosePath`, `AddPath(path, matrix)` and `Contains`. `new CanvasPath("M10 10 h 80 v 80 z")` parses SVG path data (SVG 2 §9.3: every command in both cases, implicit repeats, compact numbers and arc flags); like the browser's `Path2D(d)` it keeps what came before the first error, and `CanvasPath.TryParse` reports whether the whole string was valid. An SVG arc becomes an `Ellipse` operation. `AddPath` with a transform other than the identity writes the copy as lines and cubics.

Arguments the specification turns into exceptions throw `ArgumentOutOfRangeException` (a negative radius, a zero-size `ImageData`, `AddColorStop` outside 0 to 1); arguments it ignores are ignored.

## Answered without the backend

`IsPointInPath` (fill rules `NonZero` and `EvenOdd`, the transform in force when each operation was added, as the specification has it) and `IsPointInStroke` (an approximation: the distance to the flattened path against half the line width scaled by the matrix; caps, joins, miters and dashes are not modelled), `GetTransform`, `GetLineDash`, every state getter, `CreateImageData` (`new ImageData(w, h)`), and the gradient and pattern factories (`CanvasGradient.Linear/Radial/Conic`, `new CanvasPattern(source, repetition)`).

## The reference document

`ReferenceDocument` implements `ICanvasHost` for tests: `CanvasFrames(node)` returns every frame, `CanvasCommands(node)` the commands since the bitmap was last replaced. `MeasureText` is an approximation (0.6 em per UTF-16 unit, ascent 0.8 em, descent 0.2 em, the em being the first `px` size in the font string, 10 when there is none) and `GetImageData` is not available.
