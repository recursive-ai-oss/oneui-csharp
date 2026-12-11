using Microsoft.CodeAnalysis;
using OneUI.Generators.Css;
using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>CSS Nesting, <c>@container</c> and the other at-rules in component stylesheets, and how each is scoped.</summary>
public class CssNestingTests
{
    private const string Body = "public partial class Comp { }";

    private static (string Css, List<CssIssue> Issues) Process(string css)
    {
        var issues = new List<CssIssue>();
        string text = CssProcessor.Process(css, "S", issues);
        return (text, issues);
    }

    private static string Ok(string css)
    {
        (string text, List<CssIssue> issues) = Process(css);
        Assert.Empty(issues.Select(i => i.Descriptor.Id + ": " + string.Join(" | ", i.Args)));
        return text;
    }

    private static string FirstId(string css)
    {
        (_, List<CssIssue> issues) = Process(css);
        return Assert.Single(issues).Descriptor.Id;
    }

    // ---- nesting ----

    [Fact]
    public void ANestedRuleWithoutAnAmpersandIsADescendantAndTheScopeLandsOnTheNestedSubject()
    {
        Assert.Equal(".a[S]{color:red;}.a .b[S]{color:blue;}", Ok(".a { color: red; .b { color: blue; } }"));
    }

    [Fact]
    public void ANestedSelectorThatStartsWithACombinatorKeepsIt()
    {
        Assert.Equal(".a[S]{color:red;}.a > .b[S]{color:blue;}.a + .c[S]{color:green;}", Ok(".a { color: red; > .b { color: blue; } + .c { color: green; } }"));
    }

    [Fact]
    public void AmpersandIsTheParentAndPseudoClassesStayOnTheSubject()
    {
        Assert.Equal(".a[S]{color:red;}.a[S]:hover{color:blue;}.a.on[S]{color:green;}.x .a[S]{color:pink;}",
            Ok(".a { color: red; &:hover { color: blue; } &.on { color: green; } .x & { color: pink; } }"));
    }

    [Fact]
    public void AmpersandInsideAFunctionalPseudoClassIsResolved()
    {
        Assert.Equal(".a[S]{color:red;}.b[S]:not(.a){color:blue;}", Ok(".a { color: red; .b:not(&) { color: blue; } }"));
    }

    [Fact]
    public void ADeclarationAfterANestedRuleBecomesItsOwnRuleInOrder()
    {
        Assert.Equal(".a[S]{color:red;}.a .b[S]{color:blue;}.a[S]{background:white;}", Ok(".a { color: red; .b { color: blue; } background: white; }"));
    }

    [Fact]
    public void ARuleWithOnlyNestedRulesWritesNoEmptyRuleInFrontOfThem()
    {
        Assert.Equal(".a .b[S]{color:blue;}", Ok(".a { .b { color: blue; } }"));
        Assert.Equal(".a[S]{}", Ok(".a { }"));
    }

    [Fact]
    public void ASelectorListParentIsWrappedSoEachNestedRuleMatchesBoth()
    {
        Assert.Equal(".a[S],.b[S]{color:red;}:is(.a, .b) .c[S]{color:blue;}", Ok(".a, .b { color: red; .c { color: blue; } }"));
    }

    [Fact]
    public void ATypeSelectorParentIsWrappedForAmpersandBecauseACompoundCannotStartWithTwoTypes()
    {
        Assert.Equal(".x [S]:is(div){color:red;}", Ok("div { .x & { color: red; } }"));
    }

    [Fact]
    public void AParentWithACombinatorIsWrappedForAmpersand()
    {
        Assert.Equal(".p .q[S]:hover{color:red;}", Ok(".p .q { &:hover { color: red; } }"));
        Assert.Equal(".z > [S]:is(.p .q){color:red;}", Ok(".p .q { .z > & { color: red; } }"));
    }

    [Fact]
    public void NestingGoesSeveralLevelsDeep()
    {
        Assert.Equal(".a .b .c[S]{color:red;}.a .b:hover .d[S]{color:blue;}",
            Ok(".a { .b { .c { color: red; } &:hover .d { color: blue; } } }"));
    }

    [Fact]
    public void ANestedRuleUnderAPseudoElementTakesOnlyTheUserActionPseudoClasses()
    {
        Assert.Equal(".a[S]::before{color:red;}.a[S]::before:hover{color:blue;}", Ok(".a::before { color: red; &:hover { color: blue; } }"));
    }

    [Fact]
    public void ANestedRuleUnderAPseudoElementThatDoesNotUseAmpersandIsRefused()
    {
        Assert.Equal("OUI0103", FirstId(".a::before { color: red; .b { color: blue; } }"));
    }

    [Fact]
    public void AmpersandWithNoParentIsRefused()
    {
        Assert.Equal("OUI0103", FirstId("&:hover { color: red; }"));
    }

    [Fact]
    public void GlobalInsideANestedRuleStaysUnscoped()
    {
        Assert.Equal(".a[S]{color:red;}.a .b{color:blue;}", Ok(".a { color: red; :global(.b) { color: blue; } }"));
    }

    [Fact]
    public void NestedDeclarationsAreCheckedLikeAnyOther()
    {
        (_, List<CssIssue> issues) = Process(".a { .b { colr: red; width: banana; } }");
        Assert.Contains(issues, i => i.Descriptor.Id == "OUI0101");
        Assert.Contains(issues, i => i.Descriptor.Id == "OUI0102");
    }

    [Fact]
    public void NestedSelectorsAreCheckedLikeAnyOther()
    {
        Assert.Equal("OUI0103", FirstId(".a { &:bogus { color: red; } }"));
        Assert.Equal("OUI0103", FirstId(".a { .b::bogus { color: red; } }"));
    }

    [Fact]
    public void ACustomPropertyWithBracesIsADeclarationNotARule()
    {
        Assert.Equal(".a[S]{--x:{ a: b };color:red;}", Ok(".a { --x: { a: b }; color: red; }"));
    }

    [Fact]
    public void ANestedMediaRuleCarriesTheParentSelector()
    {
        Assert.Equal(".a[S]{color:red;}@media (min-width: 600px){.a[S]{color:blue;}.a .b[S]{color:green;}}",
            Ok(".a { color: red; @media (min-width: 600px) { color: blue; .b { color: green; } } }"));
    }

    [Fact]
    public void NestedSupportsContainerAndLayerAreGroups()
    {
        string css = Ok(".a { @supports (display: grid) { display: grid; } @container (min-width: 10px) { gap: 1px; } @layer base { color: red; } }");
        Assert.Contains("@supports (display: grid){.a[S]{display:grid;}}", css, StringComparison.Ordinal);
        Assert.Contains("@container (min-width: 10px){.a[S]{gap:1px;}}", css, StringComparison.Ordinal);
        Assert.Contains("@layer base{.a[S]{color:red;}}", css, StringComparison.Ordinal);
    }

    [Fact]
    public void ANestedGroupRuleChecksItsInsides()
    {
        (_, List<CssIssue> issues) = Process(".a { @media (min-width: 1px) { width: banana; } }");
        Assert.Contains(issues, i => i.Descriptor.Id == "OUI0102");
    }

    [Theory]
    [InlineData("@keyframes")]
    [InlineData("@font-face")]
    [InlineData("@property --x")]
    [InlineData("@scope (.b)")]
    [InlineData("@starting-style")]
    public void AnAtRuleThatCannotNestIsRefused(string at)
    {
        Assert.Equal("OUI0103", FirstId(".a { color: red; " + at + " { color: blue; } }"));
    }

    [Fact]
    public void NestingInsideAKeyframeBlockIsRefused()
    {
        (_, List<CssIssue> issues) = Process("@keyframes k { from { .a { color: red; } } }");
        Assert.NotEmpty(issues);
    }

    [Fact]
    public void ANestedRuleInsideATopLevelGroupIsScopedToo()
    {
        Assert.Equal("@media (min-width: 1px){.a[S]{color:red;}.a .b[S]{color:blue;}}", Ok("@media (min-width: 1px) { .a { color: red; .b { color: blue; } } }"));
    }

    [Fact]
    public void ExistingFlatOutputIsUnchanged()
    {
        Assert.Equal(".a[S]{color:red;width:10px;}.b[S]:hover,.c .d[S]{margin:0;}", Ok(".a { color: red; width: 10px; } .b:hover, .c .d { margin: 0; }"));
    }

    [Fact]
    public void NestingThroughTheGeneratorProducesCompilableCode()
    {
        Gen.Result r = Gen.Run(Body, "<div class=\"a\"><span class=\"b\">x</span></div>", ".a { color: red; .b { color: blue; &:hover { color: green; } } }");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Matches(@"\.a \.b\[data-oui-[A-Za-z0-9]+\]:hover\{color:green;\}", r.Source);
    }

    [Fact]
    public void ANestedRuleIsHotReloadable()
    {
        Gen.Result r = Gen.Run(Body, "<div class=\"a\"><span class=\"b\">x</span></div>", ".a { .b { color: blue; } }", hot: true);
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
    }

    // ---- @container ----

    [Theory]
    [InlineData("@container (min-width: 400px) { .a { color: red; } }")]
    [InlineData("@container (width > 400px) { .a { color: red; } }")]
    [InlineData("@container (400px <= width <= 800px) { .a { color: red; } }")]
    [InlineData("@container sidebar (min-width: 400px) { .a { color: red; } }")]
    [InlineData("@container (min-width: 400px) and (max-height: 20em) { .a { color: red; } }")]
    [InlineData("@container (width < 10px) or (height < 10px) { .a { color: red; } }")]
    [InlineData("@container not (min-width: 400px) { .a { color: red; } }")]
    [InlineData("@container (not (width > 1px)) and (orientation: landscape) { .a { color: red; } }")]
    [InlineData("@container (aspect-ratio > 16 / 9) { .a { color: red; } }")]
    [InlineData("@container (min-inline-size: 30em) { .a { color: red; } }")]
    [InlineData("@container style(--theme: dark) { .a { color: red; } }")]
    [InlineData("@container card (inline-size > calc(10px + 2em)) { .a { color: red; } }")]
    [InlineData("@container (min-width: var(--w)) { .a { color: red; } }")]
    public void AContainerQueryBuildsAndItsRulesAreScoped(string css)
    {
        string text = Ok(css);
        Assert.StartsWith("@container ", text, StringComparison.Ordinal);
        Assert.Contains(".a[S]{color:red;}", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("@container { .a { color: red; } }", "needs a condition")]
    [InlineData("@container sidebar { .a { color: red; } }", "has no condition")]
    [InlineData("@container (min-widht: 400px) { .a { color: red; } }", "did you mean 'width'?")]
    [InlineData("@container (min-width: banana) { .a { color: red; } }", "non-negative length")]
    [InlineData("@container (min-width: -1px) { .a { color: red; } }", "non-negative length")]
    [InlineData("@container (orientation: sideways) { .a { color: red; } }", "'portrait' or 'landscape'")]
    [InlineData("@container (min-orientation: portrait) { .a { color: red; } }", "no 'min-' or 'max-' prefix")]
    [InlineData("@container (min-width: 400px) and (max-width: 1px) or (height: 1px) { .a { color: red; } }", "cannot be mixed")]
    [InlineData("@container scroll-state(stuck: top) { .a { color: red; } }", "scroll-state")]
    [InlineData("@container (min-width: 400px)) { .a { color: red; } }", "Unbalanced")]
    [InlineData("@container none (min-width: 400px) { .a { color: red; } }", "'none' is not a container name")]
    [InlineData("@container (width) and { .a { color: red; } }", "needs a condition")]
    [InlineData("@container foo(1) { .a { color: red; } }", "not a container query")]
    public void ABadContainerQueryIsOui0105(string css, string message)
    {
        (_, List<CssIssue> issues) = Process(css);
        CssIssue issue = Assert.Single(issues);
        Assert.Equal("OUI0105", issue.Descriptor.Id);
        Assert.Contains(message, string.Join(" ", issue.Args), StringComparison.Ordinal);
    }

    [Fact]
    public void ContainerTypeAndNameAreCheckedLikeAnyProperty()
    {
        Ok(".a { container-type: inline-size; container-name: card; } .b { container: card / size; }");
        Assert.Equal("OUI0102", FirstId(".a { container-type: wide; }"));
    }

    [Fact]
    public void ContainerRulesCompileThroughTheGenerator()
    {
        Gen.Result r = Gen.Run(Body, "<div class=\"a\"><span class=\"b\">x</span></div>", ".a { container-type: inline-size; } @container (min-width: 10px) { .b { color: red; } }");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
    }

    [Fact]
    public void ABadContainerQueryReportsAtTheRule()
    {
        Gen.Result r = Gen.Run(Body, "<p class=\"a\">x</p>", "@container (min-widht: 400px) { .a { color: red; } }");
        Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == "OUI0105");
        Assert.Equal(0, d.Location.GetLineSpan().StartLinePosition.Line);
        Assert.Equal(0, d.Location.GetLineSpan().StartLinePosition.Character);
    }

    // ---- the other at-rules ----

    [Fact]
    public void LayerStatementsAndBlocksBuild()
    {
        Assert.Equal("@layer base, theme;@layer base{.a[S]{color:red;}}", Ok("@layer base, theme; @layer base { .a { color: red; } }"));
    }

    [Fact]
    public void SupportsAndMediaBuildAndCheckTheirRules()
    {
        Assert.Equal("@supports (display: grid){.a[S]{display:grid;}}@media (prefers-color-scheme: dark){.a[S]{color:white;}}",
            Ok("@supports (display: grid) { .a { display: grid; } } @media (prefers-color-scheme: dark) { .a { color: white; } }"));
        Assert.Equal("OUI0102", FirstId("@media (min-width: 1px) { .a { display: flexx; } }"));
    }

    [Fact]
    public void KeyframesAndFontFaceStillBuild()
    {
        Assert.Equal("@keyframes k{from{opacity:0;}to{opacity:1;}}@font-face{font-family:X;src:url(x.woff2);}", Ok("@keyframes k { from { opacity: 0 } to { opacity: 1 } } @font-face { font-family: X; src: url(x.woff2) }"));
        Assert.Equal("OUI0102", FirstId("@keyframes k { from { opacity: red } }"));
    }

    [Fact]
    public void PropertyRulesBuildAndAreChecked()
    {
        Ok("@property --accent { syntax: \"<color>\"; inherits: false; initial-value: red; }");
        Ok("@property --any { syntax: '*'; inherits: true; }");
        Assert.Equal("OUI0106", FirstId("@property accent { syntax: \"<color>\"; inherits: false; initial-value: red; }"));
        Assert.Equal("OUI0106", FirstId("@property --a { syntax: <color>; inherits: false; initial-value: red; }"));
        Assert.Equal("OUI0106", FirstId("@property --a { syntax: \"<color>\"; inherits: maybe; initial-value: red; }"));
        Assert.Equal("OUI0106", FirstId("@property --a { syntax: \"<color>\"; initial-value: red; }"));
        Assert.Equal("OUI0106", FirstId("@property --a { syntax: \"<color>\"; inherits: false; }"));
        Assert.Equal("OUI0101", FirstId("@property --a { syntax: \"<color>\"; inherits: false; initial-value: red; colour: x; }"));
    }

    [Fact]
    public void CounterStyleRulesBuildAndAreChecked()
    {
        Ok("@counter-style thumbs { system: cyclic; symbols: \"x\"; suffix: \" \"; }");
        Assert.Equal("OUI0101", FirstId("@counter-style thumbs { systems: cyclic; }"));
        Assert.Equal("OUI0106", FirstId("@counter-style { system: cyclic; symbols: \"x\"; }"));
    }

    [Theory]
    [InlineData("@scope (.a) { .b { color: red; } }", "never applies")]
    [InlineData("@starting-style { .a { opacity: 0; } }", "would never apply")]
    [InlineData("@page { margin: 0; }", "is not supported in a component stylesheet")]
    [InlineData("@namespace svg url(x);", "is not supported in a component stylesheet")]
    [InlineData("@import url(x.css);", "is not supported in a component stylesheet")]
    [InlineData("@position-try --a { top: 0; }", "is not supported in a component stylesheet")]
    public void AnAtRuleTheRendererDoesNotApplyIsOui0103(string css, string message)
    {
        (_, List<CssIssue> issues) = Process(css);
        CssIssue issue = Assert.Single(issues);
        Assert.Equal("OUI0103", issue.Descriptor.Id);
        Assert.Contains(message, string.Join(" ", issue.Args), StringComparison.Ordinal);
    }
}
