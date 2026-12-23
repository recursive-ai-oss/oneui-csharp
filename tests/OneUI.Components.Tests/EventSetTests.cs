using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

/// <summary>The reference document raises each event family with its payload, and PreventDefault reaches what the document does next.</summary>
public class EventSetTests
{
    private static (Harness H, EventSurface S) Mount()
    {
        var h = new Harness();
        return (h, h.Mount(new EventSurface()));
    }

    [Fact]
    public void PointerEventsCarryTheirKindAndPressure()
    {
        (Harness h, EventSurface s) = Mount();
        PointerEvent e = h.Dom.RaisePointer("#field", "pointerdown", pointerType: "pen", pointerId: 7, buttons: 1, pressure: 0.4);
        Assert.False(e.DefaultPrevented);
        Assert.Equal(["pointerdown id=7 pen buttons=1 pressure=0.4 primary=True"], s.Log);
        Assert.True(e is MouseEvent);
    }

    [Fact]
    public void PointerEnterDoesNotBubbleButCancelDoes()
    {
        (Harness h, EventSurface s) = Mount();
        h.Dom.RaisePointer("#field", "pointercancel", pointerType: "touch");
        Assert.Single(s.Log);
        Assert.False(DomEvents.Bubbles("pointerenter"));
        Assert.True(DomEvents.Bubbles("pointercancel"));
    }

    [Fact]
    public void WheelCarriesModeAndModifiers()
    {
        (Harness h, EventSurface s) = Mount();
        h.Dom.Wheel("#field", deltaY: 3, mode: WheelDeltaMode.Line, modifiers: EventModifiers.Control);
        Assert.Equal(["wheel 0,3 Line ctrl=True"], s.Log);
    }

    [Fact]
    public void PasteInsertsThroughBeforeInputAndInput()
    {
        (Harness h, EventSurface s) = Mount();
        h.Dom.Paste("#field", "hello", "<b>hello</b>");
        Assert.Equal(["paste hello|<b>hello</b>", "beforeinput insertFromPaste 'hello' composing=False", "input insertFromPaste 'hello' composing=False"], s.Log);
        Assert.Equal("hello", h.Dom.Require("#field").GetProperty("value"));
    }

    [Fact]
    public void PreventingPasteKeepsTheText()
    {
        (Harness h, EventSurface s) = Mount();
        s.BlockPaste = true;
        ClipboardEvent e = h.Dom.Paste("#field", "nope");
        Assert.True(e.DefaultPrevented);
        Assert.Single(s.Log);
        Assert.NotEqual("nope", h.Dom.Require("#field").GetProperty("value"));
    }

    [Fact]
    public void PreventingBeforeInputBlocksTheEdit()
    {
        (Harness h, EventSurface s) = Mount();
        s.BlockInput = true;
        h.Dom.Input("#field", "x");
        Assert.Equal(["beforeinput insertText 'x' composing=False"], s.Log);
        Assert.NotEqual("x", h.Dom.Require("#field").GetProperty("value"));
    }

    [Fact]
    public void CopyHandlerSuppliesTheClipboardData()
    {
        (Harness h, _) = Mount();
        ClipboardEvent e = h.Dom.Copy("#field");
        Assert.True(e.DefaultPrevented);
        Assert.Equal("custom", e.ClipboardData.GetData("text/plain"));
        Assert.Equal(["text/plain"], e.ClipboardData.Types);
    }

    [Fact]
    public void CompositionRunsThroughTheSessionWithIsComposing()
    {
        (Harness h, EventSurface s) = Mount();
        h.Dom.Compose("#field", ["k", "ka"], "か");
        Assert.Equal(
            [
                "compositionstart ''",
                "compositionupdate 'k'", "beforeinput insertCompositionText 'k' composing=True", "input insertCompositionText 'k' composing=True",
                "compositionupdate 'ka'", "beforeinput insertCompositionText 'ka' composing=True", "input insertCompositionText 'ka' composing=True",
                "compositionend 'か'", "input insertCompositionText 'か' composing=False",
            ],
            s.Log);
        Assert.Equal("か", h.Dom.Require("#field").GetProperty("value"));
    }

    [Fact]
    public void KeyPressCarriesLocationAndComposing()
    {
        (Harness h, EventSurface s) = Mount();
        h.Dom.Dispatch("#field", id => new KeyboardEvent("keypress") { Target = id, Key = "5", Location = KeyLocation.Numpad, IsComposing = false });
        Assert.Equal(["keypress 5 Numpad composing=False"], s.Log);
    }

    [Fact]
    public void DragAndDropRunsTheSequenceAndSharesTheTransfer()
    {
        (Harness h, EventSurface s) = Mount();
        DataTransfer dt = h.Dom.Drag("#src", "#dst");
        Assert.Equal(["dragstart", "dragover", "drop payload Copy", "dragend Copy"], s.Log);
        Assert.Equal(DragEffects.Copy, dt.DropEffect);
    }

    [Fact]
    public void ADragOverThatIsNotPreventedRefusesTheDrop()
    {
        (Harness h, EventSurface s) = Mount();
        s.AcceptDrop = false;
        DataTransfer dt = h.Dom.Drag("#src", "#dst");
        Assert.Equal(["dragstart", "dragover", "dragend None"], s.Log);
        Assert.Equal(DragEffects.None, dt.DropEffect);
    }

    [Fact]
    public void DroppedFilesAreReadable()
    {
        (Harness h, EventSurface s) = Mount();
        var dt = new DataTransfer();
        dt.AddFile(new DataTransferFile("a.txt", "text/plain", 2, () => new MemoryStream([104, 105])));
        h.Dom.Drag("#src", "#dst", dt);
        Assert.Contains("Files", dt.Types);
        using var reader = new StreamReader(dt.Files[0].Open());
        Assert.Equal("hi", reader.ReadToEnd());
        Assert.Contains("dragstart", s.Log);
    }

    [Fact]
    public void ADroppedFileCarriesItsLocalPathOnlyWhereTheHostSetsOne()
    {
        var plain = new DataTransferFile("a.txt", "text/plain", 0, () => new MemoryStream());
        Assert.Null(plain.Path);
        var native = new DataTransferFile("a.txt", "text/plain", 0, () => new MemoryStream()) { Path = "/data/docs/a.txt" };
        Assert.Equal("/data/docs/a.txt", native.Path);
        var dt = new DataTransfer();
        dt.AddFile(native);
        Assert.Equal("/data/docs/a.txt", dt.Files[0].Path);
    }

    [Fact]
    public void TouchEventsListTheirPoints()
    {
        (Harness h, EventSurface s) = Mount();
        h.Dom.Touch("#field", "touchstart", 10, 20);
        h.Dom.Touch("#field", "touchend", 10, 20);
        Assert.Equal(["touchstart touches=1 changed=1 at 10,20", "touchend touches=0 changed=1 at 10,20"], s.Log);
    }

    [Fact]
    public void SelectionChangeReachesTheListeningNodeOnly()
    {
        (Harness h, EventSurface s) = Mount();
        h.Dom.SelectionChange("#zone");
        h.Dom.SelectionChange("#field");
        Assert.Equal(["selectionchange"], s.Log);
    }

    [Fact]
    public void DataTransferNormalisesTextAndUrl()
    {
        var dt = new DataTransfer();
        dt.SetData("TEXT", "a");
        dt.SetData("url", "http://x");
        Assert.Equal("a", dt.GetData("text/plain"));
        Assert.Equal("http://x", dt.GetData("text/uri-list"));
        dt.ClearData("text");
        Assert.Equal(["text/uri-list"], dt.Types);
        Assert.Equal("", dt.GetData("missing"));
    }

    [Fact]
    public void CancelableMatchesTheSpecifications()
    {
        foreach (string t in new[] { "beforeinput", "paste", "dragover", "drop", "touchstart", "pointerdown", "keypress", "wheel" })
        {
            Assert.True(DomEvents.IsCancelable(t), t);
        }

        foreach (string t in new[] { "input", "pointercancel", "dragend", "dragleave", "touchcancel", "selectionchange", "compositionend", "focus" })
        {
            Assert.False(DomEvents.IsCancelable(t), t);
        }
    }

    [Fact]
    public void ABackendThatSendsAPlainMouseEventForAPointerTypeIsUpgraded()
    {
        (Harness h, EventSurface s) = Mount();
        int zone = h.Dom.Require("#zone").Id;
        int plain = h.Dom.Require("#plain").Id;
        var old = new MouseEvent("pointerdown") { Target = plain, Buttons = 1, ClientX = 7, Modifiers = EventModifiers.Shift };

        Assert.True(h.Context.Dispatch(zone, old));
        Assert.Equal(["pointerdown id=1 mouse buttons=1 pressure=0.5 primary=True"], s.Log);

        s.Log.Clear();
        Assert.True(h.Context.Dispatch(plain, old));
        Assert.Equal(["plain pointerdown PointerEvent 7"], s.Log);
        Assert.True(old.DefaultPrevented);
        Assert.True(old.PropagationStopped);
    }

    [Fact]
    public void AMouseEventWithNoButtonsUpgradesToZeroPressure()
    {
        (Harness h, EventSurface s) = Mount();
        h.Context.Dispatch(h.Dom.Require("#zone").Id, new MouseEvent("pointermove") { ClientX = 1 });
        Assert.Equal(["pointermove id=1 mouse buttons=0 pressure=0 primary=True"], s.Log);
    }

    [Fact]
    public void ABackendThatSendsAPlainMouseEventForWheelIsUpgraded()
    {
        (Harness h, EventSurface s) = Mount();
        var old = new MouseEvent("wheel") { DeltaY = 40, DeltaX = -2, Modifiers = EventModifiers.Control };
        h.Context.Dispatch(h.Dom.Require("#zone").Id, old);
        Assert.Equal(["wheel -2,40 Pixel ctrl=True"], s.Log);

        s.Log.Clear();
        h.Context.Dispatch(h.Dom.Require("#plain").Id, old);
        Assert.Equal(["plain wheel WheelEvent 0"], s.Log);
        Assert.True(old.DefaultPrevented);
    }

    [Fact]
    public void ThePointerClassesStillReachMouseEventHandlersAndNothingElseIsDropped()
    {
        (Harness h, EventSurface s) = Mount();
        h.Context.Dispatch(h.Dom.Require("#plain").Id, new PointerEvent("pointerdown") { ClientX = 3, PointerType = "pen" });
        Assert.Equal(["plain pointerdown PointerEvent 3"], s.Log);
        string? dropped = null;
        h.Context.Diagnostics = m => dropped = m;
        h.Context.Dispatch(h.Dom.Require("#zone").Id, new MouseEvent("wheel"));
        Assert.Null(dropped);
    }

    [Fact]
    public void CompositionStartIsCancelableAndResizeDoesNotBubble()
    {
        Assert.True(DomEvents.IsCancelable("compositionstart"));
        foreach (string type in new[] { "resize", "beforeprint", "afterprint", "online", "offline", "languagechange", "pageshow", "pagehide" })
        {
            Assert.False(DomEvents.Bubbles(type), type);
        }
    }


    [Fact]
    public void MediaEventsDoNotBubble()
    {
        foreach (string type in new[] { "play", "pause", "playing", "ended", "timeupdate", "volumechange", "loadedmetadata", "canplay", "seeked", "progress" })
        {
            Assert.False(DomEvents.Bubbles(type), type);
        }
    }

}
