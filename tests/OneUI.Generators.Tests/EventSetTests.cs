using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>The standard events of UI Events, Pointer Events, Touch Events, Input Events, the Clipboard API, drag and drop and the Selection API bind in markup with the payload class the specification gives them.</summary>
public class EventSetTests
{
    public static TheoryData<string, string> Events() => new()
    {
        { "copy", "ClipboardEvent" }, { "cut", "ClipboardEvent" }, { "paste", "ClipboardEvent" },
        { "beforeinput", "InputEvent" }, { "input", "InputEvent" },
        { "compositionstart", "CompositionEvent" }, { "compositionupdate", "CompositionEvent" }, { "compositionend", "CompositionEvent" },
        { "selectionchange", "DomEvent" }, { "selectstart", "DomEvent" }, { "select", "DomEvent" },
        { "drag", "DragEvent" }, { "dragstart", "DragEvent" }, { "dragend", "DragEvent" }, { "dragenter", "DragEvent" },
        { "dragleave", "DragEvent" }, { "dragover", "DragEvent" }, { "drop", "DragEvent" },
        { "pointerdown", "PointerEvent" }, { "pointerup", "PointerEvent" }, { "pointermove", "PointerEvent" }, { "pointerover", "PointerEvent" },
        { "pointerout", "PointerEvent" }, { "pointerenter", "PointerEvent" }, { "pointerleave", "PointerEvent" }, { "pointercancel", "PointerEvent" },
        { "gotpointercapture", "PointerEvent" }, { "lostpointercapture", "PointerEvent" },
        { "touchstart", "TouchEvent" }, { "touchmove", "TouchEvent" }, { "touchend", "TouchEvent" }, { "touchcancel", "TouchEvent" },
        { "wheel", "WheelEvent" }, { "keypress", "KeyboardEvent" }, { "click", "MouseEvent" },
    };

    [Theory]
    [MemberData(nameof(Events))]
    public void EachEventBindsWithItsPayloadClass(string type, string payload)
    {
        string cs = "public partial class Comp { public void H(" + payload + " e) { } }";
        Gen.Result r = Gen.Run(cs, "<div on:" + type + "=\"H\">x</div>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".Listen<global::OneUI.Components." + payload + ">(", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void AHandlerForABaseClassAcceptsTheSubclass()
    {
        Gen.Result r = Gen.Run("public partial class Comp { public void H(MouseEvent e) { } public void D(DomEvent e) { } }", "<div on:pointerdown=\"H\" on:drop=\"H\" on:paste=\"D\">x</div>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
    }

    [Theory]
    [InlineData("paste", "MouseEvent")]
    [InlineData("drop", "KeyboardEvent")]
    [InlineData("touchstart", "PointerEvent")]
    [InlineData("pointerdown", "WheelEvent")]
    [InlineData("compositionend", "InputEvent")]
    public void AWrongParameterTypeIsOui0022(string type, string wrong)
    {
        Gen.Result r = Gen.Run("public partial class Comp { public void H(" + wrong + " e) { } }", "<div on:" + type + "=\"H\">x</div>");
        Assert.Single(r.Diagnostics, d => d.Id == "OUI0022");
    }

    [Fact]
    public void ExpressionHandlersSeeTheEventAsItsClass()
    {
        Gen.Result r = Gen.Run("public partial class Comp { public string Last = \"\"; }", "<div on:paste='{Last = e.ClipboardData.GetData(\"text\")}' on:dragover=\"{e.PreventDefault()}\">x</div>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
    }

    [Fact]
    public void AnEventOutsideTheSpecsIsStillOui0020()
    {
        Gen.Result r = Gen.Run("public partial class Comp { public void H() { } }", "<div on:pointerrawupdate=\"H\">x</div>");
        Assert.Single(r.Diagnostics, d => d.Id == "OUI0020");
    }
}
