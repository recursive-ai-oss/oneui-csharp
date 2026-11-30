using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class FormTests
{
    [Fact]
    public void TypingUpdatesStateWithoutWritingTheValueBack()
    {
        var h = new Harness();
        var f = h.Mount(new SignUp());
        h.Dom.ClearCommits();

        h.Dom.Input("#name", "Ada");

        Assert.Equal("Ada", f.Name);
        ChangeSet set = h.Dom.Commits.Single();
        Assert.Equal(0, Harness.Count(set, ChangeKind.SetProperty));
        Assert.Equal("3", h.Dom.Text("#len"));
        Assert.Equal("3 chars", h.Dom.Require("#len").GetAttribute("title"));
    }

    [Fact]
    public void StateSetInCodeIsWrittenToTheControl()
    {
        var h = new Harness();
        var f = h.Mount(new SignUp());
        h.Dom.ClearCommits();
        f.Name = "Grace";
        Assert.Contains("prop #", h.Last(), StringComparison.Ordinal);
        Assert.Equal("Grace", h.Dom.Require("#name").GetProperty("value"));
    }

    [Fact]
    public void TheCheckboxBindsCheckedAndTheConditionalSwitchesBranch()
    {
        var h = new Harness();
        var f = h.Mount(new SignUp());
        Assert.NotNull(h.Dom.Query("#hint"));
        Assert.Null(h.Dom.Query("#thanks"));

        h.Dom.Input("#name", "Ada");
        Assert.Null(h.Dom.Query("#hint"));
        Assert.Equal("Almost there, Ada", h.Dom.Text("#almost"));

        h.Dom.ClearCommits();
        h.Dom.Click("#agree");

        Assert.True(f.Agree);
        Assert.Null(h.Dom.Query("#almost"));
        Assert.Equal("Thanks, Ada!", h.Dom.Text("#thanks"));
        Assert.Equal("green", h.Dom.Require("#len").Style["color"]);
        ChangeSet set = h.Dom.Commits.Single();
        Assert.Equal(1, Harness.Count(set, ChangeKind.Remove));
        Assert.Equal(0, Harness.Count(set, ChangeKind.SetProperty));

        h.Dom.Click("#agree");
        Assert.False(f.Agree);
        Assert.False(h.Dom.Require("#len").Style.ContainsKey("color"));
        Assert.NotNull(h.Dom.Query("#almost"));
    }

    [Fact]
    public void WhileABranchIsShownAChangeInsideItIsOneTextMutation()
    {
        var h = new Harness();
        var f = h.Mount(new SignUp());
        f.Agree = true;
        h.Dom.ClearCommits();
        h.Dom.Input("#name", "Bo");
        Assert.Equal("Thanks, Bo!", h.Dom.Text("#thanks"));
        Assert.Equal(3, h.Dom.Commits.Single().Changes.Count);
        Assert.Equal(2, Harness.Count(h.Dom.Commits.Single(), ChangeKind.SetText));
        Assert.Equal(1, Harness.Count(h.Dom.Commits.Single(), ChangeKind.SetAttribute));
    }
}
