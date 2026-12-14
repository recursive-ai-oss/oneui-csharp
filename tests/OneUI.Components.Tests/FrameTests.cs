using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class FrameTests
{
    [Fact]
    public void AnIframeCarriesItsAttributesAndFollowsBoundSrcAndSrcdoc()
    {
        var h = new Harness();
        FramePane p = h.Mount(new FramePane());
        Assert.Equal(2, h.Dom.QueryAll("iframe").Count);
        Assert.Equal("data:text/html,one", h.Dom.Require("iframe").GetAttribute("src"));
        Assert.Equal("allow-forms", h.Dom.Require("iframe").GetAttribute("sandbox"));
        Assert.NotNull(h.Dom.Require("iframe").GetAttribute("allowfullscreen"));

        h.Dom.ClearCommits();
        p.Address = "data:text/html,two";
        Assert.Equal(1, Harness.Count(h.Dom.Commits[^1], ChangeKind.SetAttribute, "src"));
        p.Html = "<p>second</p>";
        Assert.Equal(1, Harness.Count(h.Dom.Commits[^1], ChangeKind.SetAttribute, "srcdoc"));
        Assert.Equal("data:text/html,two", h.Dom.Require("iframe").GetAttribute("src"));
        Assert.Equal("<p>second</p>", h.Dom.Require("iframe[srcdoc]").GetAttribute("srcdoc"));
        Assert.Equal(h.Dom.Require("iframe").Id, p.Frame.Node);
        Assert.Equal("<p>second</p>", h.Dom.QueryAll("iframe")[1].GetAttribute("srcdoc"));
    }
}
