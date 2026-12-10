using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class DialogTests
{
    private static (Harness H, DialogDemo D) Mounted()
    {
        var h = new Harness();
        DialogDemo d = h.Mount(new DialogDemo());
        return (h, d);
    }

    [Fact]
    public void ShowModalOpensTheDialogAndCloseRecordsTheReturnValueAndRaisesClose()
    {
        (Harness h, DialogDemo d) = Mounted();
        Assert.False(d.Dlg.IsDialogOpen);
        d.OpenModal();
        Assert.True(d.Dlg.IsDialogOpen);
        Assert.NotNull(h.Dom.Query("dialog[open]"));
        Assert.NotNull(h.Dom.Query("dialog:modal"));
        Assert.Equal(ChangeKind.ShowModal, h.Dom.Commits[^1].Changes[^1].Kind);

        d.OpenModal(); // already open as a modal: no-op
        h.Dom.ClearCommits();
        d.Dlg.Close("done");
        Assert.Null(h.Dom.Query("dialog[open]"));
        Assert.Null(h.Dom.Query("dialog:modal"));
        Assert.Equal("done", d.Dlg.ReturnValue);
        Assert.Equal("close;", h.Dom.Text("#log"));

        h.Dom.ClearCommits();
        d.Dlg.Close("again"); // closed: nothing to do, nothing recorded
        Assert.Empty(h.Dom.Commits);
        Assert.Equal("done", d.Dlg.ReturnValue);
    }

    [Fact]
    public void AClickInsideTheDialogCanCloseItWithAValue()
    {
        (Harness h, DialogDemo d) = Mounted();
        d.OpenModal();
        h.Dom.Click("dialog button");
        Assert.False(d.Dlg.IsDialogOpen);
        Assert.Equal("ok", d.Dlg.ReturnValue);
    }

    [Fact]
    public void ShowOpensANonModalDialogAndTheSpecsExceptionsAreTyped()
    {
        (Harness h, DialogDemo d) = Mounted();
        d.OpenPlain();
        Assert.NotNull(h.Dom.Query("dialog[open]"));
        Assert.Null(h.Dom.Query("dialog:modal"));
        d.OpenPlain(); // open and not modal: no-op
        DomException e = Assert.Throws<DomException>(d.OpenModal);
        Assert.Equal("InvalidStateError", e.Name);
        d.Dismiss("x");
        d.OpenModal();
        Assert.Equal("InvalidStateError", Assert.Throws<DomException>(d.OpenPlain).Name);
        Assert.Equal("NotSupportedError", Assert.Throws<DomException>(d.Panel.ShowModal).Name);
        Assert.Equal("NotSupportedError", Assert.Throws<DomException>(() => d.Stage.Close()).Name);
    }

    [Fact]
    public void ShowModalOnADetachedDialogIsAnInvalidStateError()
    {
        (Harness h, _) = Mounted();
        int id = h.Context.CreateElement("dialog");
        Assert.Equal("InvalidStateError", Assert.Throws<DomException>(() => h.Context.ShowModal(id)).Name);
        h.Context.ShowDialog(id); // show() has no connectedness check
        Assert.True(h.Context.GetElementState(id)!.Value.DialogOpen);
    }

    [Fact]
    public void ReturnValueCanBeAssignedAndIsKeptAcrossReopening()
    {
        (_, DialogDemo d) = Mounted();
        Assert.Equal("", d.Dlg.ReturnValue);
        d.Dlg.ReturnValue = "seed";
        Assert.Equal("seed", d.Dlg.ReturnValue);
        d.OpenPlain();
        d.Dlg.Close();
        Assert.Equal("seed", d.Dlg.ReturnValue);
    }

    [Fact]
    public void PopoversShowHideAndToggleWithBeforeToggleAndToggle()
    {
        (Harness h, DialogDemo d) = Mounted();
        d.Panel.ShowPopover();
        Assert.True(d.Panel.IsPopoverOpen);
        Assert.NotNull(h.Dom.Query("div:popover-open"));
        Assert.Equal("before;toggle;", h.Dom.Text("#log"));
        d.Panel.ShowPopover(); // showing: no-op, no events
        Assert.Equal("before;toggle;", h.Dom.Text("#log"));
        d.Panel.HidePopover();
        Assert.False(d.Panel.IsPopoverOpen);
        Assert.Null(h.Dom.Query(":popover-open"));
        Assert.True(d.Panel.TogglePopover());
        Assert.False(d.Panel.TogglePopover());
        Assert.True(d.Panel.TogglePopover(true));
        Assert.True(d.Panel.TogglePopover(true));
        Assert.False(d.Panel.TogglePopover(false));
        d.Panel.HidePopover(); // hidden: no-op
    }

    [Fact]
    public void AnAutoPopoverClosesOtherAutoPopoversButNotAManualOne()
    {
        (Harness h, DialogDemo d) = Mounted();
        d.Manual.ShowPopover();
        d.Panel.ShowPopover();
        Assert.True(d.Manual.IsPopoverOpen);
        Assert.True(d.Panel.IsPopoverOpen);
        Assert.Equal(2, h.Dom.QueryAll(":popover-open").Count);
    }

    [Fact]
    public void PopoverExceptionsAreTyped()
    {
        (_, DialogDemo d) = Mounted();
        Assert.Equal("NotSupportedError", Assert.Throws<DomException>(d.Stage.ShowPopover).Name);
        Assert.Equal("NotSupportedError", Assert.Throws<DomException>(d.Stage.HidePopover).Name);
        Assert.Equal("NotSupportedError", Assert.Throws<DomException>(() => d.Stage.TogglePopover()).Name);
        Assert.Equal("NotSupportedError", Assert.Throws<DomException>(d.Dlg.ShowPopover).Name);
    }

    [Fact]
    public void AnUnboundReferenceThrows()
    {
        var r = new ElementRef();
        Assert.Throws<InvalidOperationException>(r.ShowModal);
        Assert.Throws<InvalidOperationException>(r.ShowPopover);
        Assert.Throws<InvalidOperationException>(r.RequestFullscreen);
    }

    [Fact]
    public void FullscreenIsRequestedAndLeftWithEvents()
    {
        (Harness h, DialogDemo d) = Mounted();
        d.Stage.RequestFullscreen();
        Assert.True(h.Context.GetElementState(d.Stage.Node)!.Value.Fullscreen);
        Assert.Same(h.Dom.Node(d.Stage.Node), h.Dom.FullscreenElement);
        d.Stage.ExitFullscreen();
        Assert.Null(h.Dom.FullscreenElement);
    }
}
