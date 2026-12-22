using OneUI.Components.Reference;
using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class FocusTests
{
    [Fact]
    public void ProtocolVersionIsThreeAndFocusIsARecordedChange()
    {
        Assert.Equal(6, ChangeSetProtocol.Version);
        var h = new Harness();
        Roving c = h.Mount(new Roving());
        h.Dom.ClearCommits();
        c.Second.Focus();
        Change focus = Assert.Single(h.Dom.Commits[^1].Changes);
        Assert.Equal(ChangeKind.Focus, focus.Kind);
        Assert.Equal(h.Dom.Require("#t1").Id, focus.Node);
        Assert.Equal(2, h.Dom.Commits[^1].Version);
    }

    [Fact]
    public void ElementRefIsBoundWhileTheElementExists()
    {
        var h = new Harness();
        var c = new Roving();
        Assert.False(c.First.IsBound);
        Assert.Throws<InvalidOperationException>(() => c.First.Focus());
        h.Mount(c);
        Assert.Equal(h.Dom.Require("#t0").Id, c.First.Node);
        h.Context.Unmount(c);
        Assert.False(c.First.IsBound);
        Assert.Throws<InvalidOperationException>(() => c.First.Focus());
    }

    [Fact]
    public void ActiveElementFollowsFocusRequestsOnlyForFocusableAreas()
    {
        var h = new Harness();
        FocusLog c = h.Mount(new FocusLog());
        Assert.Null(h.Dom.ActiveElement);
        h.Context.Batch(() => c.Second.Focus());
        Assert.Equal("b", h.Dom.ActiveElement?.GetAttribute("id"));

        h.Context.Batch(() => c.Hidden.Focus());
        Assert.Equal("b", h.Dom.ActiveElement?.GetAttribute("id"));
        Assert.False(ReferenceDocument.IsFocusable(h.Dom.Require("#plain")));
        Assert.True(ReferenceDocument.IsFocusable(h.Dom.Require("#stop")));
        Assert.False(ReferenceDocument.IsFocusable(h.Dom.Require("#off")));
        h.Dom.Focus("#plain");
        Assert.True(h.Dom.IsFocused("#b"));
        h.Dom.Focus("#stop");
        Assert.True(h.Dom.IsFocused("#stop"));
    }

    [Fact]
    public void FocusMoveRaisesBlurFocusoutFocusFocusinInOrder()
    {
        var h = new Harness();
        FocusLog c = h.Mount(new FocusLog());
        int a = h.Dom.Require("#a").Id;
        int b = h.Dom.Require("#b").Id;
        h.Dom.Focus("#a");
        Assert.Equal(["a:focus", "a:focusin", "wrap:focusin"], c.Log);
        c.Log.Clear();
        h.Dom.Focus("#b");
        Assert.Equal([$"a:blur>{b}", $"a:focusout>{b}", $"wrap:focusout>{b}", $"b:focus>{a}", $"b:focusin>{a}", $"wrap:focusin>{a}"], c.Log);
        c.Log.Clear();
        h.Dom.Blur("#b");
        Assert.Null(h.Dom.ActiveElement);
        Assert.Equal(["b:blur", "b:focusout", "wrap:focusout"], c.Log);
        c.Log.Clear();
        h.Dom.Focus("#plain");
        Assert.Empty(c.Log);
    }

    [Fact]
    public void RemovingTheFocusedElementClearsActiveElement()
    {
        var h = new Harness();
        FocusLog c = h.Mount(new FocusLog());
        c.Show = true;
        h.Dom.Focus("#c");
        Assert.True(h.Dom.IsFocused("#c"));
        c.Show = false;
        Assert.Null(h.Dom.ActiveElement);
    }

    [Fact]
    public void RovingFocusMovesWithArrowKeysAndOnlyTheSelectedTabIsTabbable()
    {
        var h = new Harness();
        h.Mount(new Roving());
        h.Dom.Click("#t0");
        Assert.True(h.Dom.IsFocused("#t0"));
        Assert.Equal("0", h.Dom.Require("#t0").GetAttribute("tabindex"));
        Assert.Equal("-1", h.Dom.Require("#t1").GetAttribute("tabindex"));

        h.Dom.Press("ArrowRight");
        Assert.True(h.Dom.IsFocused("#t1"));
        Assert.Equal("-1", h.Dom.Require("#t0").GetAttribute("tabindex"));
        Assert.Equal("0", h.Dom.Require("#t1").GetAttribute("tabindex"));

        h.Dom.Press("ArrowRight");
        h.Dom.Press("ArrowRight");
        Assert.True(h.Dom.IsFocused("#t0"));
        h.Dom.Press("ArrowLeft");
        Assert.True(h.Dom.IsFocused("#t2"));

        // Tab leaves the tab list for the next tab stop; the other tabs have tabindex -1 and are skipped.
        h.Dom.Press("Tab");
        Assert.True(h.Dom.IsFocused("#open"));
        h.Dom.Press("Tab", EventModifiers.Shift);
        Assert.True(h.Dom.IsFocused("#t2"));
    }

    [Fact]
    public void DialogTakesFocusTrapsTabAndReturnsFocusOnEscape()
    {
        var h = new Harness();
        var c = h.Mount(new Roving());
        h.Dom.Focus("#open");
        h.Dom.Click("#open");
        Assert.True(c.DialogOpen);
        Assert.True(h.Dom.IsFocused("#close"));

        h.Dom.Press("Tab");
        Assert.True(h.Dom.IsFocused("#close"));
        h.Dom.Press("Tab", EventModifiers.Shift);
        Assert.True(h.Dom.IsFocused("#close"));

        h.Dom.Press("Escape");
        Assert.Null(h.Dom.Query("#dialog"));
        Assert.False(c.DialogOpen);
        Assert.True(h.Dom.IsFocused("#open"));
    }

    [Fact]
    public void LabelClickFocusesAndActivatesItsControl()
    {
        var h = new Harness();
        Labels c = h.Mount(new Labels());
        h.Dom.Click("#l");
        Assert.True(c.Agree);
        Assert.True(h.Dom.IsFocused("#cb"));
        Assert.Equal("true", h.Dom.Require("#cb").GetProperty("checked"));

        h.Dom.Click("#inner");
        Assert.True(c.Wrapped);
        Assert.True(h.Dom.IsFocused("#cb2"));

        // Clicking the control inside the label toggles it once, not twice.
        h.Dom.Click("#cb2");
        Assert.False(c.Wrapped);

        c.Locked = true;
        h.Dom.Click("#lockedLabel");
        Assert.Equal(h.Dom.Require("#cb2").Id, h.Dom.ActiveElement?.Id);
        Assert.Null(h.Dom.Require("#locked").GetProperty("checked"));
    }

    [Fact]
    public void EnterAndSpaceActivateAFocusedButton()
    {
        var h = new Harness();
        Labels c = h.Mount(new Labels());
        h.Dom.Focus("#b");
        h.Dom.Press("Enter");
        Assert.Equal(1, c.Presses);
        h.Dom.Press(" ");
        Assert.Equal(2, c.Presses);
        h.Dom.Press("a");
        Assert.Equal(2, c.Presses);

        // Space on a checkbox toggles it; Enter does not, but submits the form through its default button (#b).
        h.Dom.Focus("#cb");
        h.Dom.Press("Enter");
        Assert.False(c.Agree);
        Assert.Equal(3, c.Presses);
        h.Dom.Press(" ");
        Assert.True(c.Agree);

        // A handler that prevents the default of keydown stops the activation.
        h.Dom.Focus("#swallow");
        h.Dom.Press("Enter");
        h.Dom.Press(" ");
        Assert.Equal(3, c.Presses);
        Assert.Equal("true/false/3", h.Dom.Text("#out"));
    }

    [Fact]
    public void DisabledControlsAreNotActivated()
    {
        var h = new Harness();
        Labels c = h.Mount(new Labels());
        c.Locked = true;
        h.Dom.Click("#locked");
        Assert.Null(h.Dom.Require("#locked").GetProperty("checked"));
        Assert.Null(h.Dom.ActiveElement);
    }
}
