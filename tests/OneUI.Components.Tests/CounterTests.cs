using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class CounterTests
{
    [Fact]
    public void MountCreatesTheNodesInOneCommit()
    {
        var h = new Harness();
        h.Mount(new Counter());
        Assert.Single(h.Dom.Commits);
        Assert.Equal(
            "create <button> #2\nattr #2 class='btn'\nlisten #2 click\ncreate text #3 'Clicked 0 times'\ninsert #3 into #2\ninsert #2 into #1",
            h.Last());
        Assert.Equal("<button class=\"btn\">Clicked 0 times</button>", h.Dom.ToHtml());
    }

    [Fact]
    public void AClickChangesExactlyOneTextNode()
    {
        var h = new Harness();
        var c = h.Mount(new Counter());
        h.Dom.ClearCommits();

        h.Dom.Click(".btn");

        Assert.Single(h.Dom.Commits);
        Assert.Equal("text #3 'Clicked 1 times'", h.Last());
        Assert.Equal(1, c.Count);

        h.Dom.Click("button");
        h.Dom.Click("button");
        Assert.Equal("Clicked 3 times", h.Dom.Text("button"));
        Assert.Equal(3, h.Dom.Commits.Count);
    }

    [Fact]
    public void SettingTheSameValueCommitsNothing()
    {
        var h = new Harness();
        var c = h.Mount(new Counter());
        h.Dom.ClearCommits();
        c.Count = 0;
        Assert.Empty(h.Dom.Commits);
    }

    [Fact]
    public void SeveralChangesInABatchAreOneCommitWithTheFinalValue()
    {
        var h = new Harness();
        var c = h.Mount(new Counter());
        h.Dom.ClearCommits();
        h.Context.Batch(() =>
        {
            c.Count = 5;
            c.Count = 7;
            c.Count = 9;
        });
        Assert.Single(h.Dom.Commits);
        Assert.Equal("text #3 'Clicked 9 times'", h.Last());
    }

    [Fact]
    public void StateIsReadableByPath()
    {
        var h = new Harness();
        var c = h.Mount(new Counter { Count = 4 });
        Assert.True(h.Context.TryGetState("Counter/Count", out object? v));
        Assert.Equal(4, v);
        Assert.False(h.Context.TryGetState("Counter/Nope", out _));
        Assert.False(h.Context.TryGetState("Other/Count", out _));
        Assert.Equal(["Count"], c.StateNames);
    }

    [Fact]
    public void AClickOnADisabledOrMissingListenerIsDroppedWithADiagnostic()
    {
        var h = new Harness();
        h.Mount(new Counter());
        var messages = new List<string>();
        h.Context.Diagnostics = messages.Add;
        Assert.False(h.Context.Dispatch(3, new MouseEvent("click")));
        Assert.Single(messages);
    }
}
