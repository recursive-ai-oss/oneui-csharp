using OneUI.Components.Reference;
using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

// Expected numbers are worked out by hand from the CSSOM View algorithm ("scroll an element into view": align the element's edges with
// the scrolling box's, innermost container first, each position clamped to the scrollable range).
public class ScrollTests
{
    // Laid out at scroll 0: outer shows y 0..200 of 1000; inner sits at y 300..400 (below the outer's window) and shows 100 of 500; the item is 200 into the inner's content.
    private static (Harness H, ScrollPane P) Nested(DomRect? item = null)
    {
        var h = new Harness();
        ScrollPane p = h.Mount(new ScrollPane());
        h.Dom.SetBox("#outer", new DomRect(0, 0, 300, 200));
        h.Dom.SetScrollMetrics("#outer", new ScrollMetrics(0, 0, 300, 1000, 300, 200));
        h.Dom.SetBox("#inner", new DomRect(0, 300, 300, 100));
        h.Dom.SetScrollMetrics("#inner", new ScrollMetrics(0, 0, 300, 500, 300, 100));
        h.Dom.SetBox("#item", item ?? new DomRect(0, 500, 100, 40));
        h.Dom.SetBox("#plain", new DomRect(0, 0, 10, 10));
        h.Dom.SetBox("#clipped", new DomRect(0, 0, 100, 100));
        h.Dom.SetScrollMetrics("#clipped", new ScrollMetrics(0, 0, 500, 500, 100, 100));
        return (h, p);
    }

    private static (double Inner, double Outer, double ItemTop) After(ScrollPane p) =>
        (p.Inner.ScrollTop, p.Outer.ScrollTop, p.Item.GetBoundingClientRect()!.Value.Top);

    [Fact]
    public void ProtocolIsThreeAndScrollsAreRecordedChanges()
    {
        Assert.Equal(3, ChangeSetProtocol.Version);
        var (h, p) = Nested();
        h.Dom.ClearCommits();
        h.Context.Batch(() =>
        {
            p.Item.ScrollIntoView(ScrollAlignment.End, ScrollAlignment.Center, ScrollBehavior.Smooth);
            p.Outer.ScrollTo(12.5, null, ScrollBehavior.Instant);
            p.Outer.ScrollBy(-1, 2);
        });
        Change[] c = [.. h.Dom.Commits[^1].Changes];
        Assert.Equal(3, h.Dom.Commits[^1].Version);
        Assert.Equal(new Change(ChangeKind.ScrollIntoView, p.Item.Node, Other: 2, Name: "end", Value: "center"), c[0]);
        Assert.Equal(new Change(ChangeKind.ScrollTo, p.Outer.Node, Other: 1, Name: "12.5", Value: null), c[1]);
        Assert.Equal(new Change(ChangeKind.ScrollBy, p.Outer.Node, Other: 0, Name: "-1", Value: "2"), c[2]);
    }

    [Fact]
    public void BlockStartAlignsTheItemWithEachContainersTopEdge()
    {
        var (_, p) = Nested();
        p.Item.ScrollIntoView(ScrollAlignment.Start);
        Assert.Equal((200, 300, 0), After(p));
    }

    [Fact]
    public void BlockEndAlignsBottomEdges()
    {
        var (_, p) = Nested();
        p.Item.ScrollIntoView(ScrollAlignment.End);
        Assert.Equal((140, 200, 160), After(p));
        Assert.Equal(200, p.Item.GetBoundingClientRect()!.Value.Bottom);
    }

    [Fact]
    public void BlockCenterAlignsMiddles()
    {
        var (_, p) = Nested();
        p.Item.ScrollIntoView(ScrollAlignment.Center);
        Assert.Equal((170, 250, 80), After(p));
    }

    [Fact]
    public void BlockNearestScrollsTheShortWayAndLeavesVisibleThingsAlone()
    {
        var (_, p) = Nested();
        p.Item.ScrollIntoView(ScrollAlignment.Nearest);
        Assert.Equal((140, 200, 160), After(p)); // below both windows: end edges meet

        var (_, q) = Nested(new DomRect(0, 320, 100, 40)); // already inside the inner window, below the outer's
        q.Item.ScrollIntoView(ScrollAlignment.Nearest);
        Assert.Equal(0, q.Inner.ScrollTop);
        Assert.Equal(160, q.Outer.ScrollTop);
    }

    [Fact]
    public void NearestWithAnItemTallerThanTheContainerAndCoveringItDoesNothing()
    {
        var (_, p) = Nested(new DomRect(0, 290, 100, 150));
        p.Item.ScrollIntoView(ScrollAlignment.Nearest);
        Assert.Equal(0, p.Inner.ScrollTop);
    }

    [Fact]
    public void NearestWithATallItemPartlyBelowAlignsItsEndEdge()
    {
        // Item 150 tall in a 100 tall window, its top edge inside and its bottom edge outside: spec aligns the start edges.
        var (_, p) = Nested(new DomRect(0, 350, 100, 150));
        p.Item.ScrollIntoView(ScrollAlignment.Nearest);
        Assert.Equal(50, p.Inner.ScrollTop);
    }

    [Fact]
    public void InlineAlignmentsOnTheHorizontalAxis()
    {
        foreach ((ScrollAlignment a, double want) in new[] { (ScrollAlignment.Start, 500.0), (ScrollAlignment.End, 350), (ScrollAlignment.Center, 425), (ScrollAlignment.Nearest, 350) })
        {
            var (h, p) = Nested();
            h.Dom.SetBox("#clipped", new DomRect(0, 0, 200, 100));
            h.Dom.SetScrollMetrics("#clipped", new ScrollMetrics(0, 0, 1000, 100, 200, 100));
            // Put the item in the horizontally scrolling box: it is a child of #inner, so make #inner the wide one instead.
            h.Dom.SetBox("#inner", new DomRect(0, 0, 200, 100));
            h.Dom.SetScrollMetrics("#inner", new ScrollMetrics(0, 0, 1000, 100, 200, 100));
            h.Dom.SetBox("#outer", new DomRect(0, 0, 200, 100));
            h.Dom.SetScrollMetrics("#outer", new ScrollMetrics(0, 0, 200, 100, 200, 100));
            h.Dom.SetBox("#item", new DomRect(500, 10, 50, 20));
            p.Item.ScrollIntoView(ScrollAlignment.Nearest, a);
            Assert.Equal(want, p.Inner.ScrollLeft);
        }
    }

    [Fact]
    public void ScrollIntoViewClampsToTheScrollableRange()
    {
        var (h, p) = Nested(new DomRect(0, 780, 100, 40));
        p.Item.ScrollIntoView(ScrollAlignment.Start);
        Assert.Equal(400, p.Inner.ScrollTop); // 480 wanted, 500 - 100 allowed
        Assert.Equal(380, p.Outer.ScrollTop); // what is left once the inner box is at its end
        _ = h;
    }

    [Fact]
    public void ScrollIntoViewOfAnElementWithoutABoxDoesNothing()
    {
        var (h, p) = Nested();
        h.Dom.BoxResolver = null;
        h.Context.Batch(() => { });
        p.Plain.ScrollIntoView(); // not inside a scroller
        Assert.Equal(0, p.Outer.ScrollTop);
    }

    [Fact]
    public void ScrollToSetsClampsAndKeepsTheOtherAxis()
    {
        var (h, p) = Nested();
        h.Dom.SetScrollMetrics("#inner", new ScrollMetrics(0, 0, 900, 500, 300, 100));
        p.Inner.ScrollTo(100, 50);
        Assert.Equal((100, 50), (p.Inner.ScrollLeft, p.Inner.ScrollTop));
        p.Inner.ScrollTo(null, 9999);
        Assert.Equal((100, 400), (p.Inner.ScrollLeft, p.Inner.ScrollTop));
        p.Inner.ScrollTo(-5, double.NaN);
        Assert.Equal((0, 0), (p.Inner.ScrollLeft, p.Inner.ScrollTop));
    }

    [Fact]
    public void ScrollByAddsAndClamps()
    {
        var (_, p) = Nested();
        p.Outer.ScrollBy(0, 150);
        p.Outer.ScrollBy(0, 100);
        Assert.Equal(250, p.Outer.ScrollTop);
        p.Outer.ScrollBy(0, 5000);
        Assert.Equal(800, p.Outer.ScrollTop);
        p.Outer.ScrollBy(0, -5000);
        Assert.Equal(0, p.Outer.ScrollTop);
    }

    [Fact]
    public void AssigningScrollTopAndLeftScrollsLikeScrollTo()
    {
        var (h, p) = Nested();
        h.Dom.SetScrollMetrics("#outer", new ScrollMetrics(0, 0, 900, 1000, 300, 200));
        p.Outer.ScrollTop = 120;
        p.Outer.ScrollLeft = 40;
        Assert.Equal((40, 120), (p.Outer.ScrollLeft, p.Outer.ScrollTop));
        Assert.Equal(new ScrollMetrics(40, 120, 900, 1000, 300, 200), p.Outer.GetScrollMetrics());
    }

    [Fact]
    public void ScrollingMovesWhatIsInsideAndNotTheContainer()
    {
        var (_, p) = Nested();
        p.Outer.ScrollTo(null, 100);
        Assert.Equal(new DomRect(0, 0, 300, 200), p.Outer.GetBoundingClientRect());
        Assert.Equal(new DomRect(0, 200, 300, 100), p.Inner.GetBoundingClientRect());
        Assert.Equal(new DomRect(0, 400, 100, 40), p.Item.GetBoundingClientRect());
    }

    [Fact]
    public void OnlyScrollContainersScroll()
    {
        var (_, p) = Nested();
        p.Plain.ScrollTo(0, 50);
        Assert.Equal(0, p.Plain.ScrollTop);
        p.Clipped.ScrollTo(0, 50); // overflow: hidden scrolls programmatically
        Assert.Equal(50, p.Clipped.ScrollTop);
    }

    [Fact]
    public void SmoothIsAppliedAtOnceByTheReferenceDocument()
    {
        var (_, p) = Nested();
        p.Outer.ScrollTo(null, 30, ScrollBehavior.Smooth);
        Assert.Equal(30, p.Outer.ScrollTop);
    }
}
