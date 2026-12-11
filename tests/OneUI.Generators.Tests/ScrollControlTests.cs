using Microsoft.CodeAnalysis;
using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>CSS Overflow 5 scroll controls in component stylesheets: ::scroll-button(), ::scroll-marker, ::scroll-marker-group, :target-current.</summary>
public class ScrollControlTests
{
    private const string Body =
        "public partial class Comp { }";

    private const string Html = "<div class=\"a\"><section id=\"s1\">one</section></div>";

    private static Gen.Result Build(string css) => Gen.Run(Body, Html, css);

    private static void ExpectAt(string id, string css, string at)
    {
        Gen.Result r = Build(css);
        Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == id);
        string[] lines = css.Split('\n');
        int idx = css.IndexOf(at, StringComparison.Ordinal);
        int line = css.Substring(0, idx).Count(c => c == '\n');
        int col = idx - (css.LastIndexOf('\n', Math.Max(0, idx - 1)) + 1);
        if (line == 0)
        {
            col = idx;
        }

        Assert.Equal(line, d.Location.GetLineSpan().StartLinePosition.Line);
        Assert.Equal(col, d.Location.GetLineSpan().StartLinePosition.Character);
        Assert.Empty(r.CompileErrors);
    }

    [Theory]
    [InlineData("up")]
    [InlineData("down")]
    [InlineData("left")]
    [InlineData("right")]
    [InlineData("block-start")]
    [InlineData("block-end")]
    [InlineData("inline-start")]
    [InlineData("inline-end")]
    [InlineData("prev")]
    [InlineData("next")]
    [InlineData("*")]
    [InlineData("UP")]
    [InlineData(" down ")]
    public void EveryScrollButtonDirectionBuilds(string direction)
    {
        Gen.Result r = Build(".a::scroll-button(" + direction + ") { content: \"x\"; }");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains("::scroll-button(" + direction + ")", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ScrollControlsBuildTogetherWithTheirProperties()
    {
        Gen.Result r = Build("""
            .a { overflow: auto; scroll-marker-group: after; scroll-snap-type: x mandatory; }
            .a::scroll-marker-group { display: flex; gap: 4px; padding: 2px; border-radius: 8px; }
            .a section::scroll-marker { content: ""; width: 8px; height: 8px; background: gray; --x: 1; }
            .a section::scroll-marker:target-current { background: black; }
            .a section::scroll-marker:hover, .a section::scroll-marker:focus-visible { outline: 2px solid blue; }
            .a::scroll-button(inline-end) { content: "next"; }
            .a::scroll-button(*):disabled { opacity: .4; }
            .a::scroll-button(left):enabled:hover { color: red; }
            ul { scroll-target-group: auto; }
            """);
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
    }

    [Fact]
    public void TheScopeAttributeGoesBeforeTheFirstPseudoOfTheSubject()
    {
        Gen.Result r = Build(
            ".a > section::scroll-marker:target-current { color: red; } .a::scroll-button( up ):disabled { color: red; } .a::scroll-marker-group { color: red; }");
        Assert.Empty(r.Diagnostics);
        // The scoped rule keeps the pseudo-element and its argument intact and puts the attribute on the element before them.
        Assert.Matches(@"section\[[^\]]+\]::scroll-marker:target-current", r.Source);
        Assert.Matches(@"\.a\[[^\]]+\]::scroll-button\( up \):disabled", r.Source);
        Assert.Matches(@"\.a\[[^\]]+\]::scroll-marker-group", r.Source);
    }

    [Fact]
    public void Oui0103AnUnknownScrollButtonDirection()
    {
        ExpectAt("OUI0103", ".a::scroll-button(sideways) { content: \"x\"; }", "::scroll-button(sideways)");
        ExpectAt("OUI0103", ".a::scroll-button() { content: \"x\"; }", "::scroll-button()");
        ExpectAt("OUI0103", ".a::scroll-button(up down) { content: \"x\"; }", "::scroll-button(up down)");
    }

    [Fact]
    public void Oui0103ScrollButtonWithoutADirectionOrWithOneColon()
    {
        ExpectAt("OUI0103", ".a::scroll-button { content: \"x\"; }", "::scroll-button");
        ExpectAt("OUI0103", ".a:scroll-button(up) { content: \"x\"; }", ":scroll-button");
    }

    [Fact]
    public void Oui0103ScrollMarkerTakesNoArgument()
    {
        ExpectAt("OUI0103", ".a::scroll-marker(up) { content: \"x\"; }", "::scroll-marker");
    }

    [Fact]
    public void Oui0103TargetCurrentOnlyAfterAScrollMarker()
    {
        ExpectAt("OUI0103", ".a:target-current { color: red; }", ":target-current");
        ExpectAt("OUI0103", ".a::before:target-current { color: red; }", ":target-current");
        ExpectAt("OUI0103", ".a::scroll-button(up):target-current { color: red; }", ":target-current");
        ExpectAt("OUI0103", ".a:not(:target-current) { color: red; }", ":target-current");
    }

    [Fact]
    public void Oui0103OnlyScrollButtonsTakeEnabledAndDisabledAfterThePseudoElement()
    {
        ExpectAt("OUI0103", ".a::scroll-marker:disabled { color: red; }", ":disabled");
        ExpectAt("OUI0103", ".a::scroll-marker-group:enabled { color: red; }", ":enabled");
    }

    [Fact]
    public void Oui0103ScrollPseudoElementsDoNotChain()
    {
        ExpectAt("OUI0103", ".a::scroll-marker::before { color: red; }", "::before");
        ExpectAt("OUI0103", ".a::scroll-button(up)::marker { color: red; }", "::marker");
        ExpectAt("OUI0103", ".a::before::scroll-button(up) { color: red; }", "::scroll-button(up)");
        ExpectAt("OUI0103", ".a:is(::scroll-marker) { color: red; }", "::scroll-marker");
    }

    [Fact]
    public void ScrollPseudoElementsTakeAnyPropertyTheEngineKnowsAndNoOthers()
    {
        // CSS Overflow 5 makes each a box, so no per-pseudo-element property list applies; an unknown name is still an error.
        ExpectAt("OUI0101", ".a::scroll-marker { colr: red; }", "colr");
        ExpectAt("OUI0101", ".a::scroll-button(up) { wdth: 1px; }", "wdth");
        ExpectAt("OUI0102", ".a { scroll-marker-group: sideways; }", "sideways");
        ExpectAt("OUI0102", ".a { scroll-target-group: sideways; }", "sideways");
    }
}
