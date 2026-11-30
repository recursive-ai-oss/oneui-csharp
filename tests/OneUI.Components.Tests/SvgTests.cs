using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

public class SvgTests
{
    private const string Svg = ChangeSetProtocol.SvgNamespace;

    [Fact]
    public void SvgElementsAreCreatedInTheSvgNamespaceAndHtmlOnesAreNot()
    {
        var h = new Harness();
        h.Mount(new Chart());
        Assert.Equal(Svg, h.Dom.Require("#chart").Namespace);
        Assert.Equal(Svg, h.Dom.Require("#chart g").Namespace);
        Assert.Equal(Svg, h.Dom.Require("polyline").Namespace);
        Assert.Equal(ChangeSetProtocol.HtmlNamespace, h.Dom.Require("#chartbox").Namespace);
        Assert.True(h.Dom.Require("rect").IsSvg);

        Change[] creates = [.. h.Dom.Commits.SelectMany(c => c.Changes).Where(c => c.Kind == ChangeKind.CreateElementNS)];
        Assert.Contains(creates, c => c.Name == "linearGradient" && c.Value == Svg);
        Assert.DoesNotContain(creates, c => c.Name == "div");
        Assert.DoesNotContain(h.Dom.Commits.SelectMany(c => c.Changes), c => c.Kind == ChangeKind.CreateElement && c.Name is "svg" or "rect" or "path");
    }

    [Fact]
    public void AttributeNamesKeepTheirCaseAndSelectorsMatchCaseSensitiveNames()
    {
        var h = new Harness();
        h.Mount(new Chart());
        Assert.Equal("0 0 100 20", h.Dom.Require("svg").GetAttribute("viewBox"));
        Assert.NotNull(h.Dom.Query("linearGradient stop"));
        Assert.Null(h.Dom.Query("lineargradient"));
        Assert.NotNull(h.Dom.Query("svg[viewBox]"));
        Assert.Equal("red", h.Dom.Require("stop").GetAttribute("stop-color"));
        Assert.Contains("<svg ", h.Dom.ToHtml(), StringComparison.Ordinal);
    }

    [Fact]
    public void BoundAttributesClassesAndListRowsUpdateInPlace()
    {
        var h = new Harness();
        Chart c = h.Mount(new Chart());
        Assert.Equal("0,15 10,8 20,12", h.Dom.Require("polyline").GetAttribute("points"));
        Assert.Equal(["8", "8", "8"], h.Dom.QueryAll("rect").Select(r => r.GetAttribute("width")!));
        Assert.Equal(["15", "36", "24"], h.Dom.QueryAll("rect").Select(r => r.GetAttribute("x")!).Select(x => x));
        Assert.Single(h.Dom.QueryAll("rect.hot"));

        h.Dom.ClearCommits();
        c.Stroke = "orange";
        Assert.Equal("orange", h.Dom.Require("polyline").GetAttribute("stroke"));
        Assert.Equal("orange", h.Dom.Require("#chartbox > svg:last-child").GetAttribute("stroke"));
        Assert.DoesNotContain(h.Dom.Commits.SelectMany(x => x.Changes), x => x.Kind is ChangeKind.CreateElement or ChangeKind.CreateElementNS);

        c.Values = [5, 12, 8, 20];
        Assert.Equal(4, h.Dom.QueryAll("rect").Count);
        Assert.Equal("0,15 10,8 20,12 30,0", h.Dom.Require("polyline").GetAttribute("points"));
        Assert.Equal(Svg, h.Dom.QueryAll("rect")[3].Namespace);
    }

    [Fact]
    public void InlineStyleOnAnSvgElementIsApplied()
    {
        var h = new Harness();
        h.Mount(new Chart());
        Assert.Equal("0.5", h.Dom.Require("circle").Style["opacity"]);
    }

    [Fact]
    public void ALibraryIconIsSvgToo()
    {
        var h = new Harness();
        h.Mount(new Chart());
        DomNodeAssert(h.Dom.Require("svg.lib-icon"));
    }

    private static void DomNodeAssert(Reference.DomNode n)
    {
        Assert.True(n.IsSvg);
        Assert.Equal("24", n.GetAttribute("width"));
        Assert.Equal("round", n.GetAttribute("stroke-linecap"));
        Assert.Equal("path", Assert.Single(n.Children, c => c.IsElement).Tag);
    }
}
