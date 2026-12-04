using OneUI.Components.Reference;
using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class QueryTests
{
    private sealed class BlindSink : IChangeSink
    {
        public void Apply(ChangeSet changes)
        {
        }
    }

    private static Harness Open(out Popup p)
    {
        var h = new Harness();
        p = h.Mount(new Popup());
        return h;
    }

    [Fact]
    public void ProtocolIsAtVersionThree() => Assert.Equal(3, ChangeSetProtocol.Version);

    [Fact]
    public void BoxIsAvailableRightAfterTheElementIsCreated()
    {
        var h = new Harness();
        h.Dom.BoxResolver = n => n.GetAttribute("id") == "panel" ? new DomRect(10, 20, 200, 100) : null;
        Popup p = h.Mount(new Popup());
        Assert.False(p.Panel.IsBound);
        h.Dom.Click("#anchor");
        Assert.Equal(new DomRect(10, 20, 200, 100), p.PanelBoxRightAfterOpen);
        Assert.Equal(new DomRect(10, 20, 200, 100), p.Panel.GetBoundingClientRect());
    }

    [Fact]
    public void QueryCommitsPendingChangesFirst()
    {
        var h = new Harness();
        Popup p = h.Mount(new Popup());
        h.Dom.BoxResolver = n => n.GetAttribute("id") == "panel" ? new DomRect(1, 2, 3, 4) : null;
        int commits = h.Dom.Commits.Count;
        h.Context.Batch(() =>
        {
            p.Open = true;
            Assert.Equal(commits, h.Dom.Commits.Count);
            Assert.Equal(0, h.Context.GetActiveElement());
            Assert.Equal(commits + 1, h.Dom.Commits.Count);
            Assert.NotNull(p.Panel.GetBoundingClientRect());
        });
        Assert.Equal(commits + 1, h.Dom.Commits.Count);
    }

    [Fact]
    public void BoxFollowsMovesAndResizesTheTestMakes()
    {
        Harness h = Open(out Popup p);
        h.Dom.Click("#anchor");
        h.Dom.SetBox("#panel", new DomRect(0, 0, 50, 50));
        Assert.Equal(new DomRect(0, 0, 50, 50), p.Panel.GetBoundingClientRect());
        h.Dom.SetBox("#panel", new DomRect(300, 40, 80, 60));
        DomRect r = p.Panel.GetBoundingClientRect()!.Value;
        Assert.Equal((380, 100), (r.Right, r.Bottom));
        h.Dom.Viewport = new DomSize(640, 480);
        Assert.Equal(new DomSize(640, 480), h.Context.GetViewportSize());
        Assert.Equal(new DomSize(1024, 768), new ReferenceDocument().GetViewportSize());
    }

    [Fact]
    public void NoBoxForRemovedHiddenOrUnboxedElements()
    {
        Harness h = Open(out Popup p);
        h.Dom.Click("#anchor");
        int panel = p.Panel.Node;
        h.Dom.SetBox("#panel", new DomRect(1, 1, 1, 1));
        Assert.Null(h.Context.GetBoundingClientRect(h.Dom.Require("#plain").Id));
        h.Dom.SetBox("#gone", new DomRect(1, 1, 1, 1));
        Assert.Null(h.Context.GetBoundingClientRect(h.Dom.Require("#gone").Id));
        Assert.Null(h.Context.GetBoundingClientRect(9999));
        h.Dom.Click("#anchor");
        Assert.Null(h.Context.GetBoundingClientRect(panel));
        Assert.Null(h.Context.GetScrollMetrics(panel));
    }

    [Fact]
    public void ScrollMetricsDefaultToTheBoxAndCanBeSet()
    {
        Harness h = Open(out Popup p);
        h.Dom.Click("#anchor");
        h.Dom.SetBox("#panel", new DomRect(0, 0, 100, 40));
        Assert.Equal(new ScrollMetrics(0, 0, 100, 40, 100, 40), p.Panel.GetScrollMetrics());
        h.Dom.SetScrollMetrics("#panel", new ScrollMetrics(0, 30, 100, 400, 100, 40));
        Assert.Equal(30, p.Panel.GetScrollMetrics()!.Value.ScrollTop);
    }

    [Fact]
    public void QueriesNeedABackendThatAnswersThem()
    {
        var ctx = new UiContext(new BlindSink());
        Assert.False(ctx.HasQueries);
        Assert.Throws<InvalidOperationException>(() => ctx.GetViewportSize());
        ctx.Queries = new ReferenceDocument();
        Assert.True(ctx.HasQueries);
        Assert.Equal(1024, ctx.GetViewportSize().Width);
    }

    [Fact]
    public void TabbableOrderFollowsTabindexThenTreeOrderAndSkipsUnreachable()
    {
        Harness h = Open(out Popup p);
        h.Dom.Click("#anchor");
        string[] ids = [.. p.Panel.GetTabbableNodes().Select(n => h.Dom.Node(n)!.GetAttribute("id")!)];
        Assert.Equal(["second", "third", "link", "zero", "ok"], ids);
        // Not reachable: negative tabindex, disabled, hidden, inert (and the plain span).
        Assert.DoesNotContain("minus", ids);
        Assert.DoesNotContain("off", ids);
        Assert.DoesNotContain("hb", ids);
        Assert.DoesNotContain("ib", ids);
        Assert.Empty(h.Context.GetTabbableNodes(h.Dom.Require("#plain").Id));
        Assert.Empty(h.Context.GetTabbableNodes(9999));
    }

    [Fact]
    public void FocusFirstTabbableMovesFocusAndReportsWhetherThereWasOne()
    {
        Harness h = Open(out Popup p);
        h.Dom.Click("#anchor");
        Assert.True(p.Panel.FocusFirstTabbable());
        Assert.True(h.Dom.IsFocused("#second"));
        Assert.Equal(h.Dom.Require("#second").Id, h.Context.GetActiveElement());
        Assert.False(h.Context.FocusFirstTabbable(h.Dom.Require("#gone").Id));
        Assert.True(h.Dom.IsFocused("#second"));
    }

    [Fact]
    public void ContainsAndInert()
    {
        Harness h = Open(out Popup p);
        h.Dom.Click("#anchor");
        int ok = h.Dom.Require("#ok").Id;
        Assert.True(p.Panel.Contains(ok));
        Assert.True(p.Panel.Contains(p.Panel.Node));
        Assert.False(p.Panel.Contains(p.Anchor.Node));
        Assert.False(h.Context.Contains(p.Anchor.Node, ok));
        Assert.False(h.Context.Contains(9999, ok));
        Assert.True(h.Context.IsInert(h.Dom.Require("#ib").Id));
        Assert.True(h.Context.IsInert(h.Dom.Require("#quiet").Id));
        Assert.False(h.Context.IsInert(ok));
        Assert.False(p.Panel.IsInert());
    }

    [Fact]
    public void InertAncestorRemovesEverythingFromTheOrder()
    {
        Harness h = Open(out Popup p);
        h.Dom.Click("#anchor");
        int panel = p.Panel.Node;
        h.Context.Batch(() => h.Context.SetAttribute(panel, "inert", ""));
        Assert.Empty(p.Panel.GetTabbableNodes());
        Assert.True(p.Panel.IsInert());
        Assert.False(p.Panel.FocusFirstTabbable());
    }
}

public class TimerTests
{
    private static (Harness H, ManualScheduler Clock) Setup()
    {
        var h = new Harness();
        var clock = new ManualScheduler();
        h.Context.Scheduler = clock;
        return (h, clock);
    }

    [Fact]
    public void TimeoutFiresOnceAsOneBatch()
    {
        (Harness h, ManualScheduler clock) = Setup();
        Ticker t = h.Mount(new Ticker());
        t.StartTimeout(TimeSpan.FromMilliseconds(500));
        int commits = h.Dom.Commits.Count;
        clock.Advance(TimeSpan.FromMilliseconds(499));
        Assert.Equal("0 ", h.Dom.Text("#out"));
        clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal("0 done", h.Dom.Text("#out"));
        Assert.Equal(commits + 1, h.Dom.Commits.Count);
        Assert.Equal(0, clock.PendingCount);
    }

    [Fact]
    public void IntervalRepeatsUntilCancelled()
    {
        (Harness h, ManualScheduler clock) = Setup();
        Ticker t = h.Mount(new Ticker());
        t.StartInterval(TimeSpan.FromSeconds(1));
        clock.Advance(TimeSpan.FromMilliseconds(3500));
        Assert.Equal("3 tick3", h.Dom.Text("#out"));
        t.Handle!.Dispose();
        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal("3 tick3", h.Dom.Text("#out"));
        Assert.Equal(0, clock.PendingCount);
    }

    [Fact]
    public void CancelBeforeItFiresRunsNothing()
    {
        (Harness h, ManualScheduler clock) = Setup();
        Ticker t = h.Mount(new Ticker());
        t.StartTimeout(TimeSpan.FromSeconds(1));
        t.Handle!.Dispose();
        t.Handle.Dispose();
        clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal("0 ", h.Dom.Text("#out"));
    }

    [Fact]
    public void TimersAreDisposedWithTheComponent()
    {
        (Harness h, ManualScheduler clock) = Setup();
        Ticker t = h.Mount(new Ticker());
        t.StartInterval(TimeSpan.FromSeconds(1));
        t.StartTimeout(TimeSpan.FromSeconds(2));
        Assert.Equal(2, clock.PendingCount);
        h.Context.Unmount(t);
        Assert.Equal(0, clock.PendingCount);
        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(0, t.Ticks);
    }

    [Fact]
    public void ContextTimerRunsInsideABatchAndOutlivesNoOne()
    {
        (Harness h, ManualScheduler clock) = Setup();
        bool inBatch = false;
        using IDisposable d = h.Context.SetTimeout(TimeSpan.FromSeconds(1), () => inBatch = h.Context.InBatch);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(inBatch);
    }

    [Fact]
    public void IntervalCanStopItselfFromItsCallback()
    {
        (Harness h, ManualScheduler clock) = Setup();
        int runs = 0;
        IDisposable? self = null;
        self = h.Context.SetInterval(TimeSpan.FromSeconds(1), () =>
        {
            runs++;
            if (runs == 2)
            {
                self!.Dispose();
            }
        });
        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(2, runs);
        Assert.Equal(0, clock.PendingCount);
    }

    [Fact]
    public void NoSchedulerAndBadArgumentsThrow()
    {
        var h = new Harness();
        Assert.False(h.Context.HasScheduler);
        Assert.Throws<InvalidOperationException>(() => h.Context.SetTimeout(TimeSpan.Zero, () => { }));
        h.Context.Scheduler = new ManualScheduler();
        Assert.Throws<ArgumentOutOfRangeException>(() => h.Context.SetInterval(TimeSpan.Zero, () => { }));
        Assert.Throws<ArgumentOutOfRangeException>(() => h.Context.SetTimeout(TimeSpan.FromSeconds(-1), () => { }));
        Assert.Throws<ArgumentNullException>(() => h.Context.SetTimeout(TimeSpan.Zero, null!));
    }

    [Fact]
    public void ManualSchedulerRunsInDueOrderAtEachDueTime()
    {
        var clock = new ManualScheduler();
        var log = new List<string>();
        clock.Schedule(TimeSpan.FromSeconds(2), () => log.Add("b@" + clock.Now.TotalSeconds));
        clock.Schedule(TimeSpan.FromSeconds(1), () => { log.Add("a@" + clock.Now.TotalSeconds); clock.Schedule(TimeSpan.FromSeconds(0.5), () => log.Add("c@" + clock.Now.TotalSeconds)); });
        clock.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(["a@1", "c@1.5", "b@2"], log);
        Assert.Equal(3, clock.Now.TotalSeconds);
    }
}
