using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class NestedTests
{
    [Fact]
    public void SlotsAndParametersRenderThroughNestedComponents()
    {
        var h = new Harness();
        h.Mount(new Page { Count = 2 });
        Assert.Equal(
            "<section class=\"card\"><header><b>Hello</b></header><div class=\"body\"><p>Count is 2</p><span class=\"badge info\">2</span></div></section>",
            h.Dom.ToHtml());
    }

    [Fact]
    public void AChangeInTheParentUpdatesSlotContentAndChildParametersOnly()
    {
        var h = new Harness();
        var p = h.Mount(new Page());
        h.Dom.ClearCommits();

        p.Count = 5;

        ChangeSet set = h.Dom.Commits.Single();
        Assert.Equal(2, set.Changes.Count);
        Assert.All(set.Changes, c => Assert.Equal(ChangeKind.SetText, c.Kind));
        Assert.Equal("Count is 5", h.Dom.Text("p"));
        Assert.Equal("5", h.Dom.Text(".badge"));
    }

    [Fact]
    public void NamedSlotContentFollowsTheDeclaringComponentsState()
    {
        var h = new Harness();
        var p = h.Mount(new Page());
        h.Dom.ClearCommits();
        p.Heading = "Bye";
        Assert.Equal("Bye", h.Dom.Text("header"));
        Assert.Single(h.Dom.Commits.Single().Changes);
    }

    [Fact]
    public void AnUnfilledSlotShowsItsFallback()
    {
        var h = new Harness();
        h.Mount(new Card());
        Assert.Equal("Untitled", h.Dom.Text("header"));
    }

    [Fact]
    public void ChildrenAreListedForStatePaths()
    {
        var h = new Harness();
        var p = h.Mount(new Page { Count = 3 });
        Assert.Contains(p.Children, c => c is Card);
        Assert.True(h.Context.TryGetState("Page/Badge/Kind", out object? kind));
        Assert.NotNull(kind);
    }

    [Fact]
    public void ScopedStylesApplyToTheComponentsOwnElementsOnly()
    {
        var h = new Harness();
        h.Mount(new Styled());
        (string key, string css) = Assert.Single(h.Dom.StyleSheets);
        Assert.StartsWith("data-oui-", key, StringComparison.Ordinal);
        Assert.Contains($".note[{key}]{{color:red;padding:4px 8px;}}", css, StringComparison.Ordinal);
        Assert.Contains($".note[{key}]:hover{{color:blue;}}", css, StringComparison.Ordinal);
        Assert.Contains($"@media (min-width: 600px){{.note[{key}]{{display:block;}}}}", css, StringComparison.Ordinal);
        Assert.True(h.Dom.Require("#note").Attributes.ContainsKey(key));

        // A second component without styles carries no scope attribute, and the sheet is added once per component.
        h.Mount(new Counter());
        Assert.False(h.Dom.Require("button").Attributes.ContainsKey(key));
        h.Mount(new Styled());
        Assert.Single(h.Dom.StyleSheets);
    }
}
