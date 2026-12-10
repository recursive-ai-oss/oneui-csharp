using OneUI.Components;

namespace OneUI.Components.Tests.Samples;

public partial class EventSurface
{
    public List<string> Log { get; } = [];

    public bool BlockPaste { get; set; }

    public bool BlockInput { get; set; }

    public bool AcceptDrop { get; set; } = true;

    private void OnPointer(PointerEvent e) => Log.Add($"{e.Type} id={e.PointerId} {e.PointerType} buttons={e.Buttons} pressure={e.Pressure} primary={e.IsPrimary}");

    private void OnWheel(WheelEvent e) => Log.Add($"wheel {e.DeltaX},{e.DeltaY} {e.DeltaMode} ctrl={e.CtrlKey}");

    private void OnPaste(ClipboardEvent e)
    {
        Log.Add("paste " + e.ClipboardData.GetData("text/plain") + "|" + e.ClipboardData.GetData("text/html"));
        if (BlockPaste)
        {
            e.PreventDefault();
        }
    }

    private static void OnCopy(ClipboardEvent e)
    {
        e.ClipboardData.SetData("text/plain", "custom");
        e.PreventDefault();
    }

    private void OnBefore(InputEvent e)
    {
        Log.Add($"beforeinput {e.InputType} '{e.Data}' composing={e.IsComposing}");
        if (BlockInput)
        {
            e.PreventDefault();
        }
    }

    private void OnInput(InputEvent e) => Log.Add($"input {e.InputType} '{e.Value}' composing={e.IsComposing}");

    private void OnComposition(CompositionEvent e) => Log.Add($"{e.Type} '{e.Data}'");

    private void OnKeyPress(KeyboardEvent e) => Log.Add($"keypress {e.Key} {e.Location} composing={e.IsComposing}");

    private void OnDragStart(DragEvent e)
    {
        e.DataTransfer.SetData("text", "payload");
        e.DataTransfer.EffectAllowed = DragEffects.Copy | DragEffects.Move;
        Log.Add("dragstart");
    }

    private void OnDragOver(DragEvent e)
    {
        if (AcceptDrop)
        {
            e.PreventDefault();
        }

        Log.Add("dragover");
    }

    private void OnDrop(DragEvent e) => Log.Add($"drop {e.DataTransfer.GetData("text/plain")} {e.DataTransfer.DropEffect}");

    private void OnDragEnd(DragEvent e) => Log.Add($"dragend {e.DataTransfer.DropEffect}");

    private void OnTouch(TouchEvent e) => Log.Add($"{e.Type} touches={e.Touches.Count} changed={e.ChangedTouches.Count} at {e.ChangedTouches[0].ClientX},{e.ChangedTouches[0].ClientY}");

    private void OnPlain(MouseEvent e)
    {
        e.PreventDefault();
        e.StopPropagation();
        Log.Add($"plain {e.Type} {e.GetType().Name} {e.ClientX}");
    }

    private void OnSelection() => Log.Add("selectionchange");
}
