using Microsoft.CodeAnalysis;
using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>Each diagnostic fires on a minimal bad input, at the right place in the template, and leaves no follow-on compiler errors.</summary>
public class DiagnosticTests
{
    private const string Body =
        "public partial class Comp { [State] public partial int Count { get; set; } [State] public partial string Name { get; set; } " +
        "public string Prop => \"\"; public void Inc() { } public void WithArg(MouseEvent e) { } public void Bad(string s) { } public void Open() { } }";

    private const string Other =
        "public partial class Other { [Param(Required = true)] public partial string Title { get; set; } [Param] public partial int Num { get; set; } }";

    private static (int Line, int Col) Position(string text, int offset)
    {
        int line = 1;
        int col = 1;
        for (int i = 0; i < offset; i++)
        {
            if (text[i] == '\n')
            {
                line++;
                col = 1;
            }
            else
            {
                col++;
            }
        }

        return (line, col);
    }

    private static void ExpectTemplate(string id, string html, string at, string cs = Body, string extra = "", MetadataReference[]? references = null, params (string, string)[] more)
    {
        if (extra.Length > 0 && more.Length == 0)
        {
            more = [("Other", "<i>{Title}</i>")];
        }

        Gen.Result r = Gen.Run(cs, html, extraCs: extra, references: references, more: more);
        Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == id);
        Assert.EndsWith(".html", d.Location.GetLineSpan().Path, StringComparison.Ordinal);
        (int line, int col) = Position(html, html.IndexOf(at, StringComparison.Ordinal));
        Assert.Equal(line - 1, d.Location.GetLineSpan().StartLinePosition.Line);
        Assert.Equal(col - 1, d.Location.GetLineSpan().StartLinePosition.Character);
        Assert.Empty(r.CompileErrors);
    }

    private static void ExpectCss(string id, string css, string at)
    {
        Gen.Result r = Gen.Run(Body, "<p class=\"a\">x</p>", css);
        Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == id);
        Assert.EndsWith(".css", d.Location.GetLineSpan().Path, StringComparison.Ordinal);
        (int line, int col) = Position(css, css.IndexOf(at, StringComparison.Ordinal));
        Assert.Equal(line - 1, d.Location.GetLineSpan().StartLinePosition.Line);
        Assert.Equal(col - 1, d.Location.GetLineSpan().StartLinePosition.Character);
        Assert.Empty(r.CompileErrors);
    }

    private static void ExpectCode(string id, string cs, string html = "<p>x</p>", string name = "Comp", string extra = "")
    {
        Gen.Result r = Gen.Run(cs, html, name: name, extraCs: extra);
        Assert.Contains(r.Diagnostics, x => x.Id == id);
    }

    [Fact]
    public void Oui0001TemplateWithoutClass()
    {
        Gen.Result r = Gen.Run(Body, "<p>x</p>", name: "Nope", strict: true);
        Assert.Contains(r.Diagnostics, x => x.Id == "OUI0001");
    }

    [Fact]
    public void Oui0002AmbiguousClass() => ExpectCode("OUI0002", Body, extra: "namespace B { public partial class Comp { } }");

    [Fact]
    public void Oui0003ClassMustBePartial() => ExpectCode("OUI0003", "public class Comp { }");

    [Fact]
    public void Oui0003NestedClassIsNotReportedAsMissing()
    {
        Gen.Result r = Gen.Run("public static partial class Holder { public partial class Comp { } }", "<p>x</p>");
        Assert.Contains(r.Diagnostics, x => x.Id == "OUI0003");
        Assert.DoesNotContain(r.Diagnostics, x => x.Id == "OUI0001");
    }

    [Fact]
    public void Oui0003ClassWithAForeignBase() => ExpectCode("OUI0003", "public partial class Comp : System.Exception { }");

    [Fact]
    public void Oui0004TemplateSyntax() => ExpectTemplate("OUI0004", "<div>\n  <p>text\n</div>", "</div>");

    [Fact]
    public void Oui0004UnterminatedBrace() => ExpectTemplate("OUI0004", "<p>{Count</p>", "{Count");

    [Fact]
    public void Oui0005StateMustBePartial() =>
        ExpectCode("OUI0005", "public partial class Comp { [State] public int Count { get; set; } }");

    [Fact]
    public void Oui0010UnknownElement() => ExpectTemplate("OUI0010", "<div></div>\n<blink>x</blink>", "<blink");

    [Fact]
    public void Oui0010UnknownComponent() => ExpectTemplate("OUI0010", "<Missing />", "<Missing");

    [Fact]
    public void Oui0011UnknownAttribute() => ExpectTemplate("OUI0011", "<div foo=\"1\"></div>", "foo=");

    [Theory]
    [InlineData("<input type=\"file\" webkitdirectory />")]
    [InlineData("<input type=\"file\" capture=\"environment\" accept=\"image/*\" />")]
    [InlineData("<input type=\"color\" colorspace=\"display-p3\" alpha />")]
    [InlineData("<input type=\"text\" enterkeyhint=\"send\" autocapitalize=\"words\" autocorrect=\"off\" />")]
    [InlineData("<button popovertarget=\"p\" popovertargetaction=\"toggle\">x</button><div id=\"p\" popover>y</div>")]
    [InlineData("<button commandfor=\"d\" command=\"show-modal\">x</button><dialog id=\"d\" closedby=\"any\">y</dialog>")]
    [InlineData("<input type=\"button\" commandfor=\"d\" command=\"close\" />")]
    [InlineData("<img src=\"a.png\" alt=\"\" fetchpriority=\"high\" />")]
    [InlineData("<div inert itemscope itemtype=\"https://schema.org/Thing\" itemprop=\"x\" writingsuggestions=\"false\">y</div>")]
    [InlineData("<video src=\"a.mp4\" controlslist=\"nodownload\" disablepictureinpicture disableremoteplayback></video>")]
    [InlineData("<a href=\"x\" ping=\"y\" referrerpolicy=\"no-referrer\">x</a><area href=\"x\" ping=\"y\" referrerpolicy=\"origin\" />")]
    [InlineData("<div on:animationend=\"Hit\" on:transitionend=\"Hit\" on:suspend=\"Hit\"></div>")]
    [InlineData("<div headingoffset=\"2\" headingreset><h1>x</h1></div>")]
    [InlineData("<audio src=\"a.mp3\" loading=\"lazy\"></audio><video src=\"a.mp4\" loading=\"eager\"></video>")]
    [InlineData("<img src=\"a.png\" alt=\"\" controls /><input type=\"checkbox\" switch />")]
    public void ValidHtmlAttributesBuild(string html)
    {
        const string cs = "public partial class Comp { void Hit(OneUI.Components.DomEvent e) { } }";
        Gen.Result r = Gen.Run(cs, html);
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
    }

    [Theory]
    [InlineData("<div webkitdirectory></div>", "webkitdirectory")]
    [InlineData("<a capture=\"user\">x</a>", "capture")]
    [InlineData("<div fetchpriority=\"high\"></div>", "fetchpriority")]
    [InlineData("<div commandfor=\"d\"></div>", "commandfor")]
    [InlineData("<span closedby=\"any\"></span>", "closedby")]
    [InlineData("<input webkitdirctory />", "webkitdirctory")]
    public void MisplacedHtmlAttributesAreStillErrors(string html, string at) => ExpectTemplate("OUI0011", html, at);

    [Theory]
    [InlineData(".a::before .b { color: red }", " .b")]
    [InlineData(".a::before > .b { color: red }", " > .b")]
    [InlineData(".a::after+.b { color: red }", "+.b")]
    public void NothingFollowsAPseudoElement(string css, string at) => ExpectCssWarning("OUI0103", css, at);

    [Theory]
    [InlineData("cubic-bezier(2, 0, 1, 1)")]
    [InlineData("cubic-bezier(0, 0, -0.1, 1)")]
    [InlineData("steps(0)")]
    [InlineData("steps(1, jump-none)")]
    public void EasingArgumentsOutOfRange(string easing) =>
        ExpectCssWarning("OUI0102", ".a { transition-timing-function: " + easing + " }", easing);

    // 1.6.1 built these, so they warn and the output is what it was.
    private static void ExpectCssWarning(string id, string css, string at)
    {
        ExpectCss(id, css, at);
        Gen.Result r = Gen.Run(Body, "<p class=\"a\">x</p>", css);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(r.Diagnostics).Severity);
        Assert.Contains(css.Contains("easing", StringComparison.Ordinal) || css.Contains("timing", StringComparison.Ordinal) ? "transition-timing-function:" : "color:red", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void AnErrorAfterAPseudoElementStaysAnError()
    {
        Gen.Result r = Gen.Run(Body, "<p class=\"a\">x</p>", ".a::before .b:first-child { color: red }");
        Assert.Contains(r.Diagnostics, d => d.Id == "OUI0103" && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void AnUnclosedRuleIsReportedAtItsBrace() => ExpectCss("OUI0100", ".a { color: red;", "{");

    [Fact]
    public void Oui0012UnknownDirective() => ExpectTemplate("OUI0012", "<div foo:bar=\"1\"></div>", "foo:bar");

    [Fact]
    public void Oui0013UnsupportedElement() => ExpectTemplate("OUI0013", "<script>alert(1)</script>", "<script");

    [Fact]
    public void Oui0014InlineEventAttribute() => ExpectTemplate("OUI0014", "<button onclick=\"Inc\">x</button>", "onclick");

    [Fact]
    public void Oui0015DynamicStyle() => ExpectTemplate("OUI0015", "<div style=\"color: {Name}\"></div>", "style=");

    [Fact]
    public void Oui0020UnknownEvent() => ExpectTemplate("OUI0020", "<button on:clik=\"Inc\">x</button>", "clik");

    [Fact]
    public void Oui0021HandlerNotFound() => ExpectTemplate("OUI0021", "<button on:click=\"Nope\">x</button>", "Nope");

    [Fact]
    public void Oui0022HandlerSignatureMismatch() => ExpectTemplate("OUI0022", "<button on:click=\"Bad\">x</button>", "Bad");

    [Fact]
    public void Oui0030ExpressionSyntax() => ExpectTemplate("OUI0030", "<p>\n  {Count +}\n</p>", "}\n");

    [Fact]
    public void Oui0031UnknownName() => ExpectTemplate("OUI0031", "<p>{Count} and {Missing}</p>", "Missing");

    [Fact]
    public void Oui0031UnknownMember() => ExpectTemplate("OUI0031", "<p>{Name.Nope}</p>", "Nope");

    [Fact]
    public void Oui0032TypeMismatch() => ExpectTemplate("OUI0032", "<template if=\"{Count}\"><p>x</p></template>", "Count");

    [Fact]
    public void Oui0032ParameterTypeMismatch() => ExpectTemplate("OUI0032", "<Other Title=\"t\" Num=\"{Name}\" />", "Name", extra: Other);

    [Fact]
    public void Oui0040BindOnWrongElement() => ExpectTemplate("OUI0040", "<div bind:value=\"Name\"></div>", "bind:value");

    [Fact]
    public void Oui0041BindTargetNotAssignable() => ExpectTemplate("OUI0041", "<input bind:value=\"Prop\" />", "Prop");

    [Fact]
    public void Oui0050ElseWithoutIf() => ExpectTemplate("OUI0050", "<p>x</p><template else><p>y</p></template>", "else");

    [Fact]
    public void Oui0051EachWithoutKey() => ExpectTemplate("OUI0051", "<template each=\"{new[] { 1 }}\" item=\"i\"><p>{i}</p></template>", "<template");

    [Fact]
    public void Oui0052PlainTemplate() => ExpectTemplate("OUI0052", "<template><p>x</p></template>", "<template");

    [Fact]
    public void Oui0060UnknownParameter() => ExpectTemplate("OUI0060", "<Other Title=\"t\" Foo=\"1\" />", "Foo", extra: Other);

    [Fact]
    public void Oui0061MissingRequiredParameter() => ExpectTemplate("OUI0061", "<Other Num=\"1\" />", "<Other", extra: Other);

    [Fact]
    public void Oui0062LiteralNotConvertible() => ExpectTemplate("OUI0062", "<Other Title=\"t\" Num=\"abc\" />", "Num=", extra: Other);

    [Fact]
    public void Oui0063UnknownSlot() =>
        ExpectTemplate("OUI0063", "<Other Title=\"t\"><template slot=\"zzz\">x</template></Other>", "slot=", extra: Other, more: [("Other", "<slot name=\"a\" />")]);

    private static readonly MetadataReference LibA = Gen.Library("LibA",
        "public partial class Fancy { [Param(Required = true)] public partial string Title { get; set; } } public partial class Plain { }",
        ("Fancy", "<div class=\"f\"><slot name=\"head\" /><slot /></div>", ".f { color: red; }"), ("Plain", "<p>x</p>", null));

    private static readonly MetadataReference LibB = Gen.Library("LibB",
        "public partial class Fancy { [Param] public partial string Title { get; set; } }", ("Fancy", "<b>b</b>", null));

    [Fact]
    public void Oui0064ComponentNameInSeveralReferences() =>
        ExpectTemplate("OUI0064", "<p>x</p>\n<Fancy Title=\"t\" />", "<Fancy", references: [LibA, LibB]);

    [Fact]
    public void Oui0064ALocalComponentOfTheSameNameWins() =>
        Assert.DoesNotContain(Gen.Run(Body, "<Fancy />", extraCs: "public partial class Fancy { }", references: [LibA, LibB], more: [("Fancy", "<i>mine</i>")]).Diagnostics, d => d.Id == "OUI0064");

    [Fact]
    public void ANestedClassThatIsNotAComponentDoesNotHideAReferencedComponent()
    {
        const string Cs = "public partial class Comp { private sealed class Fancy { public int N; } private enum Plain { A } }";
        Gen.Result ok = Gen.Run(Cs, "<Fancy Title=\"t\" /><Plain />", references: [LibA]);
        Assert.Empty(ok.Diagnostics);
        Assert.Empty(ok.CompileErrors);
        Assert.Contains("new global::LibA.Fancy()", ok.Source, StringComparison.Ordinal);
    }

    private const string Hand = "Component { protected override void Build(Scope scope, int parent, int before) { } }";

    [Fact]
    public void ANestedComponentOfAnotherClassIsNotVisibleHere()
    {
        Gen.Result ok = Gen.Run(Body, "<Fancy Title=\"t\" />", extraCs: "public class Holder { private sealed class Fancy : " + Hand + " }", references: [LibA]);
        Assert.Empty(ok.Diagnostics);
        Assert.Empty(ok.CompileErrors);
        Assert.Contains("new global::LibA.Fancy()", ok.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ANestedComponentOfThisClassWinsLikeAnyInnerName()
    {
        const string Cs = "public partial class Comp { private sealed class Fancy : " + Hand + " }";
        Gen.Result ok = Gen.Run(Cs, "<Fancy />", references: [LibA]);
        Assert.Empty(ok.Diagnostics);
        Assert.Contains("new global::App.Comp.Fancy()", ok.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ComponentsFromReferencesFollowTheSameParameterAndSlotRules()
    {
        ExpectTemplate("OUI0063", "<Fancy Title=\"t\"><template slot=\"zzz\">x</template></Fancy>", "slot=", references: [LibA]);
        ExpectTemplate("OUI0060", "<Fancy Title=\"t\" Colour=\"x\" />", "Colour", references: [LibA]);
        ExpectTemplate("OUI0061", "<Fancy />", "<Fancy", references: [LibA]);
        ExpectTemplate("OUI0010", "<Missing />", "<Missing", references: [LibA]);
        Gen.Result ok = Gen.Run(Body, "<Fancy Title=\"{Name}\"><template slot=\"head\">h</template>body</Fancy><Plain />", references: [LibA]);
        Assert.Empty(ok.Diagnostics);
        Assert.Empty(ok.CompileErrors);
        Assert.Contains("new global::LibA.Fancy()", ok.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void Oui0088ForwardMarkerWithAValue() => ExpectTemplate("OUI0088", "<div forward-attrs=\"x\"></div>", "forward-attrs");

    [Fact]
    public void Oui0089AttributeThatCannotBeForwarded() =>
        ExpectTemplate("OUI0089", "<Fwd Title=\"t\" href=\"/x\" />", "href", extra: "public partial class Fwd { [Param] public partial string Title { get; set; } }", more: [("Fwd", "<button forward-attrs>{Title}</button>")]);

    [Fact]
    public void Oui0070RefNeedsAnElementRefMemberInBraces()
    {
        ExpectTemplate("OUI0070", "<input ref=\"Count\" />", "ref=");
        ExpectTemplate("OUI0070", "<Plain ref=\"{Count}\" />", "ref=", extra: "public partial class Plain { }", more: [("Plain", "<p>x</p>")]);
        Gen.Result onComponent = Gen.Run(Body + Other, "<Other Title=\"t\" ref=\"{Count}\" />", more: [("Other", "<i>{Title}</i>")]);
        Assert.Contains(onComponent.Diagnostics, d => d.Id == "OUI0070");
        Assert.DoesNotContain(onComponent.Diagnostics, d => d.Id == "OUI0060");
        Gen.Result wrongType = Gen.Run(Body, "<input ref=\"{Count}\" />");
        Assert.Contains(wrongType.Diagnostics, d => d.Id == "OUI0032");
        Gen.Result unknown = Gen.Run(Body, "<input ref=\"{Nope}\" />");
        Assert.Contains(unknown.Diagnostics, d => d.Id == "OUI0031");
    }

    [Fact]
    public void Oui0013SvgContent()
    {
        ExpectTemplate("OUI0013", "<svg><text>hi</text></svg>", "<text");
        ExpectTemplate("OUI0013", "<svg><div></div></svg>", "<div");
        ExpectTemplate("OUI0013", "<svg><Plain /></svg>", "<Plain", extra: "public partial class Plain { }", more: [("Plain", "<p>x</p>")]);
        ExpectTemplate("OUI0013", "<svg><slot /></svg>", "<slot");
    }

    [Fact]
    public void Oui0011SvgAttributesAreCaseSensitiveAndChecked()
    {
        ExpectTemplate("OUI0011", "<svg viewbox=\"0 0 1 1\"></svg>", "viewbox");
        ExpectTemplate("OUI0011", "<svg><circle d=\"M0 0\" /></svg>", "d=");
        ExpectTemplate("OUI0011", "<svg><path cx=\"1\" /></svg>", "cx=");
    }

    [Fact]
    public void Oui0087PageTargetAttributesAndContent() => ExpectTemplate("OUI0087", "<window class=\"x\" />\n<p>x</p>", "class=");

    [Fact]
    public void Oui0100CssSyntax() => ExpectCss("OUI0100", ".a { color red; }", "color red");

    [Fact]
    public void Oui0101UnknownCssProperty() => ExpectCss("OUI0101", ".a {\n  colr: red;\n}", "colr");

    [Fact]
    public void Oui0102InvalidCssValue() => ExpectCss("OUI0102", ".a { flex-direction: sideways; }", "sideways");

    [Fact]
    public void Oui0103UnsupportedCssConstruct() => ExpectCss("OUI0103", "@import url(x.css);\n.a { color: red; }", "@import");

    [Fact]
    public void Oui0103NestedRuleIsCheckedLikeAnyOther() => ExpectCss("OUI0103", ".a { color: red; .b:bogus { color: blue; } }", ":bogus");

    [Fact]
    public void Oui0105InvalidContainerQuery() => ExpectCss("OUI0105", ".a { color: red; }\n@container (min-width: banana) { .a { color: red; } }", "@container");

    [Fact]
    public void Oui0106InvalidPropertyRule() => ExpectCss("OUI0106", "@property accent { syntax: \"<color>\"; inherits: false; initial-value: red; }", "@property");

    [Fact]
    public void FontFaceTakesItsDescriptors()
    {
        Gen.Result r = Gen.Run(Body, "<p class=\"a\">x</p>", "@font-face { font-family: X; src: url(x.woff2); font-display: swap; }");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains("src:url(x.woff2)", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void FontFaceRejectsAnUnknownDescriptor() => ExpectCss("OUI0101", "@font-face { font-family: X; colr: red; }", "colr");

    [Fact]
    public void Oui0103UnsupportedPseudoClass() => ExpectCss("OUI0103", ".a:bogus { color: red; }", ":bogus");

    [Fact]
    public void Oui0103UnknownPseudoElementAndSingleColonSpelling()
    {
        ExpectCss("OUI0103", ".a::bogus { color: red; }", "::bogus");
        ExpectCss("OUI0103", ".a:selection { color: red; }", ":selection");
        ExpectCss("OUI0103", ".a::view-transition { color: red; }", "::view-transition");
        ExpectCss("OUI0103", ".a:host { color: red; }", ":host");
    }

    [Fact]
    public void Oui0103PseudoClassArgumentsAreChecked()
    {
        ExpectCss("OUI0103", ".a:hover(x) { color: red; }", ":hover");
        ExpectCss("OUI0103", ".a:not { color: red; }", ":not");
    }

    [Fact]
    public void Oui0103SelectorsInsideLogicalPseudoClassesAreChecked()
    {
        ExpectCss("OUI0103", ".a:is(.b:bogus, .c) { color: red; }", ":bogus");
        ExpectCss("OUI0103", ".a:where(:not(:wat)) { color: red; }", ":wat");
        ExpectCss("OUI0103", ".a:has(> .b:nope) { color: red; }", ":nope");
        ExpectCss("OUI0103", ".a:nth-child(2n of .b:nope) { color: red; }", ":nope");
        ExpectCss("OUI0103", ".a:is(.b::before) { color: red; }", "::before");
    }

    [Fact]
    public void Oui0103PseudoElementsChainOnlyWhereAllowed()
    {
        ExpectCss("OUI0103", ".a::marker::before { color: red; }", "::before");
        ExpectCss("OUI0103", ".a::selection:first-child { color: red; }", ":first-child");
    }

    [Fact]
    public void Oui0104PropertyNotAllowedInAHighlightPseudoElement()
    {
        ExpectCss("OUI0104", ".a::selection { padding: 4px; }", "padding");
        ExpectCss("OUI0104", ".a::spelling-error { font-size: 20px; }", "font-size");
        ExpectCss("OUI0104", ".a::grammar-error { background: red; }", "background");
    }

    [Fact]
    public void Oui0104PropertyNotAllowedInMarkerPlaceholderAndLetters()
    {
        ExpectCss("OUI0104", ".a::marker { margin-left: 4px; }", "margin-left");
        ExpectCss("OUI0104", ".a::placeholder { padding: 2px; }", "padding");
        ExpectCss("OUI0104", ".a:first-line { margin: 2px; }", "margin");
        ExpectCss("OUI0104", ".a::first-letter { display: block; }", "display");
        ExpectCss("OUI0104", ".a::before::marker { width: 2px; }", "width");
    }

    [Fact]
    public void EveryPseudoClassAndElementTheEngineStylesBuilds()
    {
        const string css = """
            .a:visited { color: red; }
            .a:any-link:hover, .a:link:active, .a:focus-visible, .a:focus-within { color: red; }
            .a:open, .a:modal, .a:popover-open, .a:placeholder-shown, .a:user-invalid { color: red; }
            .a:is(.b, .c:hover):not(.d):where(.e):has(> .f) { color: red; }
            .a:nth-child(2n+1 of .b:hover) { color: red; }
            .a:lang(en), .a:dir(ltr), .a:state(open) { color: red; }
            .a::spelling-error { text-decoration: underline wavy red; color: red; }
            .a::grammar-error { text-decoration-color: green; text-decoration-line: underline; }
            .a::selection { color: white; background-color: blue; text-shadow: 0 0 1px black; --x: 1; }
            .a::marker { color: red; font-size: 12px; content: "x"; white-space: pre; }
            .a::placeholder { color: gray; opacity: 1; font-style: italic; letter-spacing: 1px; text-transform: uppercase; }
            .a::file-selector-button { padding: 2px; border: 1px solid red; }
            .a::backdrop { background: rgb(0 0 0 / 50%); }
            .a:first-line { color: red; }
            .a::first-line { font-weight: bold; }
            .a::first-letter { float: left; margin-right: 2px; font-size: 2em; initial-letter: 2; }
            .a::before { content: ""; display: block; width: 1px; }
            .a::after::marker { color: red; }
            .a::before:hover { color: red; }
            .a::slider-thumb { width: 4px; }
            :global(.x::selection) { color: red; }
            """;
        Gen.Result r = Gen.Run(Body, "<p class=\"a\">x</p>", css);
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".a[", r.Source, StringComparison.Ordinal);
        Assert.Contains("::spelling-error", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void Oui0101InInlineStyleAndStyleDirective()
    {
        Gen.Result r = Gen.Run(Body, "<p style=\"colr: red\" style:wdth=\"{Name}\">x</p>");
        Assert.Equal(2, r.Diagnostics.Count(d => d.Id == "OUI0101"));
        Assert.Empty(r.CompileErrors);
    }

    [Fact]
    public void Oui0085DirectiveOnTheFirstLine() => ExpectTemplate("OUI0085", "@using OneApp.Kit\n<div>x</div>", "@using OneApp.Kit");

    [Fact]
    public void Oui0085DirectiveAfterLeadingWhitespace() => ExpectTemplate("OUI0085", "\n  \t@using OneApp.Kit\n<div>x</div>", "@using OneApp.Kit");

    [Fact]
    public void Oui0085EachDirectiveLineIsReported()
    {
        Gen.Result r = Gen.Run(Body, "@using A\n@inherits B\n<div>x</div>");
        Assert.Equal(2, r.Diagnostics.Count(d => d.Id == "OUI0085"));
    }

    [Theory]
    [InlineData("<p>mail kurt@example.com or @someone</p>")]
    [InlineData("<div>x</div>\n@using in text")]
    [InlineData("@ alone\n<div>x</div>")]
    public void AnAtSignInTextIsPlainText(string html)
    {
        Gen.Result r = Gen.Run(Body, html);
        Assert.Empty(r.Diagnostics);
        Assert.Contains(html.Contains("kurt@example.com") ? "kurt@example.com or @someone" : "@", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void Oui0080AnInvalidCustomElementName() => CustomElementTests.ExpectAt("OUI0080", "<p>a</p><font-face>x</font-face>", "<font-face>x");

    [Fact]
    public void Oui0081AnUnknownPropertyOfAScriptElement() => CustomElementTests.ExpectAt("OUI0081", "<x-player src=\"a\" nope=\"1\"></x-player>", "nope");

    [Fact]
    public void Oui0082AnUnknownEventOfAScriptElement() => CustomElementTests.ExpectAt("OUI0082", "<x-player on:finished=\"Inc\"></x-player>", "finished");

    [Fact]
    public void Oui0083APropertyValueThatIsNotSupported() => CustomElementTests.ExpectAt("OUI0083", "<x-player max-items=\"many\"></x-player>", "max-items");

    [Fact]
    public void Oui0084AnUnknownSlotOfAScriptElementIsAWarning() => CustomElementTests.ExpectAt("OUI0084", "<x-player><i slot=\"nope\">n</i></x-player>", "slot=\"nope\"");

    [Fact]
    public void Oui0086CanvasSizeLiteral() => ExpectTemplate("OUI0086", "<p><canvas width=\"abc\"></canvas></p>", "width=\"abc\"");

    [Fact]
    public void Oui0090IframeValue() => ExpectTemplate("OUI0090", "<iframe loading=\"later\"></iframe>", "loading=");

    [Fact]
    public void HelpLinksPointAtTheDocsOfTheReleaseThatShipsTheGenerator()
    {
        string version = new System.Text.RegularExpressions.Regex(@"<Version>(\d+\.\d+\.\d+)</Version>").Match(File.ReadAllText(Path.Combine(Root(), "Directory.Build.props"))).Groups[1].Value;
        string prefix = "https://github.com/recursive-ai-oss/oneui-csharp/blob/v" + version + "/docs/";
        foreach (System.Reflection.FieldInfo f in typeof(Diag).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
        {
            var d = (DiagnosticDescriptor)f.GetValue(null)!;
            Assert.StartsWith(prefix, d.HelpLinkUri, StringComparison.Ordinal);
            Assert.Matches(@"/docs/(css-support\.md|diagnostics\.md#oui\d{4})$", d.HelpLinkUri);
        }

        Assert.DoesNotContain("/blob/main/", Diag.Docs, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryDiagnosticIdIsDocumentedAndTested()
    {
        string[] ids = typeof(Diag).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Select(f => ((DiagnosticDescriptor)f.GetValue(null)!).Id).Where(i => i != "OUI0110").ToArray();
        string tests = File.ReadAllText(Path.Combine(Root(), "tests/OneUI.Generators.Tests/DiagnosticTests.cs"));
        string docs = File.ReadAllText(Path.Combine(Root(), "docs/diagnostics.md"));
        foreach (string id in ids)
        {
            Assert.Contains(string.Concat("Oui", id.AsSpan(3)), tests, StringComparison.Ordinal);
            Assert.Contains(id, docs, StringComparison.Ordinal);
        }
    }

    internal static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "../.."));
}
