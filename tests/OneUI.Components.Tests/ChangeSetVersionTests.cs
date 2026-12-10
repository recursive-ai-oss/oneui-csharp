using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

// A set names the lowest protocol its changes need, so a host that speaks an older protocol keeps working until the app uses something newer.
public class ChangeSetVersionTests
{
    private static int Last(Harness h) => h.Dom.Commits[^1].Version;

    [Fact]
    public void TextAttributeAndStructuralChangesAreVersionOne()
    {
        var h = new Harness();
        Counter c = h.Mount(new Counter());
        Assert.Equal(1, Last(h));
        h.Context.SetProperty(1, "value", "x");
        Assert.Equal(1, Last(h));
        Assert.Equal(6, ChangeSetProtocol.Version);
    }

    [Fact]
    public void FocusIsVersionTwo()
    {
        var h = new Harness();
        Roving c = h.Mount(new Roving());
        c.Second.Focus();
        Assert.Equal(2, Last(h));
    }

    [Fact]
    public void AScrollIsVersionThree()
    {
        var h = new Harness();
        ScrollPane p = h.Mount(new ScrollPane());
        h.Context.Batch(() => p.Outer.ScrollBy(0, 1));
        Assert.Equal(3, Last(h));
    }

    [Fact]
    public void ATextOrNullPropertyStaysBelowFourAndATypedBooleanOrNumberIsFour()
    {
        var h = new Harness();
        h.Context.SetProperty(1, "p", "a", PropertyKind.Text);
        Assert.True(Last(h) <= 3);
        h.Context.SetProperty(1, "p", null, PropertyKind.Text);
        Assert.True(Last(h) <= 3);
        h.Context.SetProperty(1, "p", "true", PropertyKind.Boolean);
        Assert.Equal(4, Last(h));
        h.Context.SetProperty(1, "p", "3", PropertyKind.Number);
        Assert.Equal(4, Last(h));
    }

    [Fact]
    public void ASetThatMixesKindsTakesTheHighest()
    {
        var h = new Harness();
        Roving c = h.Mount(new Roving());
        h.Context.Batch(() =>
        {
            c.Second.Focus();
            h.Context.SetProperty(1, "p", "1", PropertyKind.Number);
        });
        Assert.Equal(4, Last(h));
    }

    [Fact]
    public void AWindowOrDocumentListenerIsVersionFiveAndAnElementListenerIsNot()
    {
        var h = new Harness();
        h.Context.AddListener(ChangeSetProtocol.WindowNode, "resize", _ => { });
        Assert.Equal(5, Last(h));
        h.Context.AddListener(ChangeSetProtocol.DocumentNode, "visibilitychange", _ => { });
        Assert.Equal(5, Last(h));
        h.Mount(new Counter());
        Assert.Equal(1, Last(h));
    }

    [Fact]
    public void ADialogPopoverOrFullscreenCommandIsVersionSix()
    {
        var h = new Harness();
        DialogDemo d = h.Mount(new DialogDemo());
        h.Dom.ClearCommits();
        d.Panel.ShowPopover();
        // The toggle handlers' own text update lands in a later commit; the command's set is the one that needs 6.
        Assert.Equal(6, h.Dom.Commits.Single(c => c.Changes.Any(x => x.Kind == ChangeKind.ShowPopover)).Version);
    }
}
