using TodoSample;

namespace OneUI.Components.Tests;

/// <summary>Drives the sample app the way a person would, by selector, and checks what each step changed.</summary>
public class TodoSampleTests
{
    private static (Harness H, TodoApp App) Start()
    {
        var h = new Harness();
        return (h, h.Mount(new TodoApp()));
    }

    [Fact]
    public void StartsEmptyWithTheAddButtonDisabled()
    {
        (Harness h, _) = Start();
        Assert.Equal("Todo", h.Dom.Text("h1"));
        Assert.Equal("Nothing to do.", h.Dom.Text(".empty"));
        Assert.NotNull(h.Dom.Require("#add").GetAttribute("disabled"));
        Assert.Null(h.Dom.Query("ul"));
    }

    [Fact]
    public void TypingEnablesTheButtonWithOneAttributeChange()
    {
        (Harness h, TodoApp app) = Start();
        h.Dom.ClearCommits();
        h.Dom.Input("#new-title", "Write the docs");
        Assert.Equal("Write the docs", app.Draft);
        int add = h.Dom.Require("#add").Id;
        Assert.Equal($"unattr #{add} disabled", h.Last());
    }

    [Fact]
    public void EnterAddsARowAndClearsTheField()
    {
        (Harness h, TodoApp app) = Start();
        h.Dom.Input("#new-title", "Write the docs");
        h.Dom.ClearCommits();

        h.Dom.Press("#new-title", "Enter");

        Assert.Single(app.Items);
        Assert.Equal("Write the docs", h.Dom.Text(".row .title"));
        Assert.Equal("1 of 1 left", h.Dom.Text(".summary"));
        Assert.Null(h.Dom.Query(".empty"));
        Assert.Equal("", h.Dom.Require("#new-title").GetProperty("value"));
        Assert.NotNull(h.Dom.Require("#add").GetAttribute("disabled"));
        Assert.Single(h.Dom.Commits);
    }

    [Fact]
    public void TickingARowTogglesOneClassAndUpdatesTheSummary()
    {
        (Harness h, _) = Start();
        h.Dom.Input("#new-title", "A");
        h.Dom.Press("#new-title", "Enter");
        int row = h.Dom.Require(".row").Id;
        int summary = h.Dom.Require(".summary").Children[0].Id;
        h.Dom.ClearCommits();

        h.Dom.Click(".row input");

        ChangeSet set = Assert.Single(h.Dom.Commits);
        Assert.Contains($"+class #{row} done", Harness.Describe(set), StringComparison.Ordinal);
        Assert.Contains($"text #{summary} '0 of 1 left'", Harness.Describe(set), StringComparison.Ordinal);
        Assert.Equal(2, set.Changes.Count);
        Assert.Equal("0 of 1 left", h.Dom.Text(".summary"));
    }

    [Fact]
    public void RemovingTheLastRowShowsTheEmptyMessageAgain()
    {
        (Harness h, TodoApp app) = Start();
        foreach (string t in new[] { "A", "B" })
        {
            h.Dom.Input("#new-title", t);
            h.Dom.Click("#add");
        }

        Assert.Equal(2, h.Dom.QueryAll(".row").Count);
        int firstRow = h.Dom.QueryAll(".row")[0].Id;

        h.Dom.Click(".row:first-child .remove");
        Assert.Single(app.Items);
        Assert.Null(h.Dom.Node(firstRow));
        Assert.Equal("B", h.Dom.Text(".row .title"));

        h.Dom.Click(".row .remove");
        Assert.Equal("Nothing to do.", h.Dom.Text(".empty"));
        Assert.Null(h.Dom.Query("ul"));
        Assert.True(h.Context.TryGetState("TodoApp/Heading", out object? heading));
        Assert.Equal("Todo", heading);
    }
}
