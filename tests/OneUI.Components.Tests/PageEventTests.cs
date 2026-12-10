using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

// Listeners on the window and the document ride the change-set protocol as listeners on two reserved node ids.
public class PageEventTests
{
    [Fact]
    public void MarkupListenersOnTheWindowAndDocumentAreAddedWithoutNodes()
    {
        var h = new Harness();
        h.Mount(new PageEvents());
        ChangeSet first = h.Dom.Commits[0];
        Assert.Contains("listen #-1 resize", Harness.Describe(first));
        Assert.Contains("listen #-1 beforeprint", Harness.Describe(first));
        Assert.Contains("listen #-2 visibilitychange", Harness.Describe(first));
        Assert.Contains("listen #-1 keydown", Harness.Describe(first));
        Assert.Equal(5, first.Version);
        Assert.True(h.Dom.WindowListens("online"));
        Assert.True(h.Dom.DocumentListens("visibilitychange"));
        Assert.False(h.Dom.DocumentListens("resize"));
        Assert.DoesNotContain("<window", h.Dom.ToHtml(), StringComparison.Ordinal);
    }

    [Fact]
    public void WindowEventsReachTheHandlersAndUpdateTheBindings()
    {
        var h = new Harness();
        var c = h.Mount(new PageEvents());
        Assert.Equal("online, 0x0, printing=False, hidden=False", h.Dom.Text(".status"));

        h.Dom.RaiseOnWindow(new ResizeEvent { InnerWidth = 800, InnerHeight = 600, Target = ChangeSetProtocol.WindowNode });
        Assert.Equal("online, 800x600, printing=False, hidden=False", h.Dom.Text(".status"));
        Assert.Equal("800x600", h.Dom.Query(".status")!.Attributes["title"]);

        h.Dom.RaiseOnWindow(new DomEvent("beforeprint"));
        Assert.True(c.Printing);
        h.Dom.RaiseOnWindow(new DomEvent("afterprint"));
        Assert.False(c.Printing);

        h.Dom.RaiseOnWindow(new DomEvent("offline"));
        Assert.False(c.Online);
        Assert.Contains("offline", h.Dom.Text(".status"), StringComparison.Ordinal);
        h.Dom.RaiseOnWindow(new DomEvent("online"));
        Assert.True(c.Online);
    }

    [Fact]
    public void VisibilityChangeReachesTheDocumentListener()
    {
        var h = new Harness();
        var c = h.Mount(new PageEvents());
        h.Dom.RaiseOnDocument(new VisibilityChangeEvent { Hidden = true });
        Assert.True(c.Hidden);
        Assert.EndsWith("hidden=True", h.Dom.Text(".status"), StringComparison.Ordinal);
    }

    [Fact]
    public void AListenerInsideABlockIsRemovedWithItAndEventsNoLongerArrive()
    {
        var h = new Harness();
        var c = h.Mount(new PageEvents());
        h.Dom.RaiseOnWindow(new KeyboardEvent("keydown") { Key = "a" });
        Assert.Equal("001", h.Dom.Text(".keys"));

        h.Dom.ClearCommits();
        c.Online = false;
        Assert.Contains("unlisten #-1 keydown", Harness.Describe(h.Dom.Commits[^1]));
        Assert.False(h.Dom.WindowListens("keydown"));
        h.Dom.RaiseOnWindow(new KeyboardEvent("keydown") { Key = "b" });
        Assert.Equal(1, c.Keys);
    }
}
