using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class TodoListTests
{
    private static (Harness H, TodoList L) Start()
    {
        var h = new Harness();
        var l = h.Mount(new TodoList());
        l.Set(new Todo(1, "A"), new Todo(2, "B"), new Todo(3, "C"));
        return (h, l);
    }

    private static int[] Ids(Harness h) => h.Dom.QueryAll("li").Select(n => n.Id).ToArray();

    private static string[] Rows(Harness h) => h.Dom.QueryAll("li").Select(n => n.TextContent).ToArray();

    [Fact]
    public void RowsRenderWithItemAndIndex()
    {
        (Harness h, _) = Start();
        Assert.Equal(["0: A", "1: B", "2: C"], Rows(h));
        Assert.Equal("3 items", h.Dom.Text("#count"));
        Assert.Equal(["1", "2", "3"], h.Dom.QueryAll("li").Select(n => n.GetAttribute("data-id")!).ToArray());
    }

    [Fact]
    public void AppendingCreatesOneRowAndTouchesNoOtherRow()
    {
        (Harness h, TodoList l) = Start();
        int[] before = Ids(h);
        h.Dom.ClearCommits();

        l.Add(new Todo(4, "D"));

        ChangeSet set = h.Dom.Commits.Single();
        Assert.Equal(1, Harness.Count(set, ChangeKind.CreateElement));
        Assert.Equal(0, Harness.Count(set, ChangeKind.Remove));
        Assert.Equal(0, Harness.Count(set, ChangeKind.Move));
        Assert.Equal(before, Ids(h).Take(3).ToArray());
        Assert.Equal(["0: A", "1: B", "2: C", "3: D"], Rows(h));
        Assert.Equal("4 items", h.Dom.Text("#count"));
    }

    [Fact]
    public void RemovingARowRemovesItsNodesAndRenumbersTheRest()
    {
        (Harness h, TodoList l) = Start();
        int[] before = Ids(h);
        h.Dom.ClearCommits();

        l.Remove(2);

        ChangeSet set = h.Dom.Commits.Single();
        Assert.Equal(1, Harness.Count(set, ChangeKind.Remove));
        Assert.Equal(0, Harness.Count(set, ChangeKind.Move));
        Assert.Equal(0, Harness.Count(set, ChangeKind.CreateElement));
        Assert.Equal([before[0], before[2]], Ids(h));
        Assert.Equal(["0: A", "1: C", "2 items"], Rows(h).Append(h.Dom.Text("#count")).ToArray());
    }

    [Fact]
    public void MovingTheLastRowToTheFrontIsOneMove()
    {
        (Harness h, TodoList l) = Start();
        int[] before = Ids(h);
        h.Dom.ClearCommits();

        l.Set(new Todo(3, "C"), new Todo(1, "A"), new Todo(2, "B"));

        ChangeSet set = h.Dom.Commits.Single();
        Assert.Equal(1, Harness.Count(set, ChangeKind.Move));
        Assert.Equal(0, Harness.Count(set, ChangeKind.CreateElement));
        Assert.Equal(0, Harness.Count(set, ChangeKind.Remove));
        Assert.Equal([before[2], before[0], before[1]], Ids(h));
        Assert.Equal(["0: C", "1: A", "2: B"], Rows(h));
    }

    [Fact]
    public void ReversingThreeRowsMovesTwoAndKeepsIdentity()
    {
        (Harness h, TodoList l) = Start();
        int[] before = Ids(h);
        h.Dom.ClearCommits();

        l.Set(new Todo(3, "C"), new Todo(2, "B"), new Todo(1, "A"));

        Assert.Equal(2, Harness.Count(h.Dom.Commits.Single(), ChangeKind.Move));
        Assert.Equal([before[2], before[1], before[0]], Ids(h));
    }

    [Fact]
    public void AnItemThatChangesInPlaceUpdatesOnlyWhatReadsIt()
    {
        (Harness h, TodoList l) = Start();
        int li1 = Ids(h)[0];
        h.Dom.ClearCommits();

        l.Set(new Todo(1, "A", true), new Todo(2, "B"), new Todo(3, "C"));

        Assert.Equal($"+class #{li1} done", h.Last());
        Assert.Equal("done", h.Dom.Require("li[data-id=\"1\"]").GetAttribute("class"));
    }

    [Fact]
    public void ReplacingEverythingWithNewKeysReplacesTheRows()
    {
        (Harness h, TodoList l) = Start();
        h.Dom.ClearCommits();
        l.Set(new Todo(7, "X"));
        ChangeSet set = h.Dom.Commits.Single();
        Assert.Equal(3, Harness.Count(set, ChangeKind.Remove));
        Assert.Equal(1, Harness.Count(set, ChangeKind.CreateElement));
        Assert.Equal(["0: X"], Rows(h));
    }

    [Fact]
    public void DuplicateKeysAreRejectedWithAClearMessage()
    {
        (_, TodoList l) = Start();
        var ex = Assert.Throws<InvalidOperationException>(() => l.Set(new Todo(1, "A"), new Todo(1, "again")));
        Assert.Contains("Duplicate key '1'", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARandomSequenceOfEditsAlwaysMatchesAFreshRender()
    {
        var rng = new Random(7);
        var h = new Harness();
        var l = h.Mount(new TodoList());
        for (int round = 0; round < 200; round++)
        {
            int n = rng.Next(0, 9);
            var ids = Enumerable.Range(1, 12).OrderBy(_ => rng.Next()).Take(n).ToArray();
            l.Set([.. ids.Select(i => new Todo(i, "T" + i, rng.Next(2) == 0))]);
            var fresh = new Harness();
            var fl = fresh.Mount(new TodoList());
            fl.Set([.. l.Items]);
            Assert.Equal(fresh.Dom.ToHtml().Replace("\n", string.Empty, StringComparison.Ordinal), h.Dom.ToHtml().Replace("\n", string.Empty, StringComparison.Ordinal));
        }
    }
}
