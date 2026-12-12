using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class KeyedListTests
{
    private static string Html(Harness h) => h.Dom.ToHtml().Replace("\n", string.Empty, StringComparison.Ordinal);

    private static (Harness H, TodoList L) Start(int n)
    {
        var h = new Harness();
        var l = h.Mount(new TodoList());
        l.Set([.. Enumerable.Range(1, n).Select(i => new Todo(i, "T" + i))]);
        h.Dom.ClearCommits();
        return (h, l);
    }

    private static ChangeSet Edit(Harness h, TodoList l, IEnumerable<Todo> items)
    {
        h.Dom.ClearCommits();
        l.Set([.. items]);
        return h.Dom.Commits.Single();
    }

    [Fact]
    public void AppendEmitsOneRowAndNoOtherChangeBesidesTheCount()
    {
        (Harness h, TodoList l) = Start(500);
        ChangeSet set = Edit(h, l, l.Items.Append(new Todo(501, "T501")));
        Assert.Equal(1, Harness.Count(set, ChangeKind.CreateElement, "li"));
        Assert.Equal(0, Harness.Count(set, ChangeKind.Move) + Harness.Count(set, ChangeKind.Remove));
        Assert.Equal(1, Harness.Count(set, ChangeKind.SetAttribute, "data-id"));
    }

    [Fact]
    public void PrependAndMiddleInsertCreateOnlyTheNewRow()
    {
        (Harness h, TodoList l) = Start(300);
        ChangeSet set = Edit(h, l, l.Items.Prepend(new Todo(0, "T0")));
        Assert.Equal(1, Harness.Count(set, ChangeKind.CreateElement, "li"));
        Assert.Equal(0, Harness.Count(set, ChangeKind.Move) + Harness.Count(set, ChangeKind.Remove));

        var mid = l.Items.ToList();
        mid.Insert(150, new Todo(1000, "mid"));
        set = Edit(h, l, mid);
        Assert.Equal(1, Harness.Count(set, ChangeKind.CreateElement, "li"));
        Assert.Equal(0, Harness.Count(set, ChangeKind.Move) + Harness.Count(set, ChangeKind.Remove));
        Assert.Equal("mid", h.Dom.QueryAll("li")[150].TextContent[(h.Dom.QueryAll("li")[150].TextContent.IndexOf(' ', StringComparison.Ordinal) + 1)..]);
    }

    [Fact]
    public void RemoveInTheMiddleRemovesOneRowAndRenumbersOnlyTheRowsAfterIt()
    {
        (Harness h, TodoList l) = Start(300);
        var items = l.Items.ToList();
        items.RemoveAt(100);
        ChangeSet set = Edit(h, l, items);
        Assert.Equal(1, Harness.Count(set, ChangeKind.Remove));
        Assert.Equal(0, Harness.Count(set, ChangeKind.Move) + Harness.Count(set, ChangeKind.CreateElement));
        // 199 renumbered rows and the item count.
        Assert.Equal(200, Harness.Count(set, ChangeKind.SetText, "li"));
    }

    [Fact]
    public void AContiguousBlockMovesAsLittleAsItCan()
    {
        (Harness h, TodoList l) = Start(100);
        var items = l.Items.ToList();
        Todo moved = items[10];
        items.RemoveAt(10);
        items.Insert(60, moved);
        ChangeSet set = Edit(h, l, items);
        Assert.Equal(1, Harness.Count(set, ChangeKind.Move));
        Assert.Equal(0, Harness.Count(set, ChangeKind.Remove) + Harness.Count(set, ChangeKind.CreateElement));
    }

    [Fact]
    public void UnchangedRowsRunNoBindings()
    {
        var h = new Harness();
        var l = h.Mount(new TrackedList());
        l.Items = [.. Enumerable.Range(1, 1000).Select(i => new Tracked(i, "T" + i))];
        h.Dom.ClearCommits();
        Tracked.Reads = 0;

        l.Items = [.. l.Items, new Tracked(1001, "new")];
        Assert.Equal(1, Tracked.Reads);

        Tracked.Reads = 0;
        h.Dom.ClearCommits();
        var items = l.Items.ToList();
        items.RemoveAt(500);
        l.Items = items;
        Assert.Equal(0, Tracked.Reads);
        ChangeSet set = h.Dom.Commits.Single();
        // The second list reads the index: only the 500 rows after the removed one change.
        Assert.Equal(500, Harness.Count(set, ChangeKind.SetText));
    }

    [Fact]
    public void RandomEditsMatchAFreshRenderAndNeverMoveWhatTheyNeedNot()
    {
        var rng = new Random(11);
        var h = new Harness();
        var l = h.Mount(new TodoList());
        var model = new List<Todo>();
        int nextId = 1;
        for (int round = 0; round < 600; round++)
        {
            switch (rng.Next(7))
            {
                case 0:
                    model.Add(new Todo(nextId++, "n"));
                    break;
                case 1:
                    model.Insert(rng.Next(model.Count + 1), new Todo(nextId++, "i"));
                    break;
                case 2 when model.Count > 0:
                    model.RemoveAt(rng.Next(model.Count));
                    break;
                case 3 when model.Count > 1:
                {
                    int from = rng.Next(model.Count);
                    Todo t = model[from];
                    model.RemoveAt(from);
                    model.Insert(rng.Next(model.Count + 1), t);
                    break;
                }

                case 4 when model.Count > 0:
                {
                    int at = rng.Next(model.Count);
                    model[at] = model[at] with { Title = "r" + round, Done = !model[at].Done };
                    break;
                }

                case 5:
                    model = [.. model.OrderBy(_ => rng.Next())];
                    break;
                default:
                    int cut = rng.Next(model.Count + 1);
                    model = [.. model.Take(cut), new Todo(nextId++, "x"), .. model.Skip(cut + rng.Next(3))];
                    break;
            }

            l.Set([.. model]);
            var fresh = new Harness();
            fresh.Mount(new TodoList()).Set([.. model]);
            Assert.Equal(Html(fresh), Html(h));
            Assert.Equal(model.Select(t => t.Id), h.Dom.QueryAll("li").Select(n => int.Parse(n.GetAttribute("data-id")!, System.Globalization.CultureInfo.InvariantCulture)));
        }
    }

    [Fact]
    public void ChangeSetsReplayOnAFreshDocumentToTheSameResult()
    {
        var h = new Harness();
        var l = h.Mount(new TodoList());
        var rng = new Random(3);
        var model = new List<Todo>();
        int id = 1;
        for (int round = 0; round < 80; round++)
        {
            int at = rng.Next(model.Count + 1);
            if (rng.Next(3) == 0 && model.Count > 0)
            {
                model.RemoveAt(rng.Next(model.Count));
            }
            else
            {
                model.Insert(at, new Todo(id++, "t"));
            }

            l.Set([.. model]);
        }

        var replay = new OneUI.Components.Reference.ReferenceDocument();
        foreach (ChangeSet c in h.Dom.Commits)
        {
            replay.Apply(c);
        }

        Assert.Equal(Html(h), replay.ToHtml().Replace("\n", string.Empty, StringComparison.Ordinal));
    }
}
