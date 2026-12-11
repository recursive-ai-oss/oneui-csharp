using Microsoft.CodeAnalysis;
using OneUI.Generators.Css;
using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>Values in component CSS are checked against the property's value definition, not only its name.</summary>
public class CssValueTests
{
    private const string Body = "public partial class Comp { }";

    private static Gen.Result Build(string css) => Gen.Run(Body, "<p class=\"a\">x</p>", css);

    private static List<CssIssue> Issues(string css)
    {
        var issues = new List<CssIssue>();
        CssProcessor.Process(css, "S", issues);
        return issues;
    }

    // The a7 audit's probe values: each used to build clean.
    [Theory]
    [InlineData("position: stickyy", "sticky")]
    [InlineData("display: flexx", "flex")]
    [InlineData("width: banana", null)]
    [InlineData("color: #xyz", "hex colour")]
    [InlineData("margin: 10pxx", "not a CSS unit")]
    [InlineData("opacity: red", null)]
    [InlineData("font-size: banana", null)]
    [InlineData("border: 1px solidd red", "solid")]
    [InlineData("height: 10 px", null)]
    [InlineData("z-index: 1.5", null)]
    [InlineData("flex: 1 1 banana", null)]
    [InlineData("background: 10pxx", "not a CSS unit")]
    [InlineData("transition: opacity 1s eaze", "ease")]
    [InlineData("align-items: centre", "center")]
    [InlineData("font-weight: boldd", "bold")]
    [InlineData("overflow: hiden", "hidden")]
    [InlineData("box-shadow: 0 0 banana red", null)]
    [InlineData("transform: rotate(10)", null)]
    [InlineData("grid-template-columns: 1fr banana", null)]
    [InlineData("line-height: 1.5x", null)]
    [InlineData("padding: -", null)]
    [InlineData("gap: 1 2 3", null)]
    public void ABadValueIsOui0102WithAHint(string declaration, string? hint)
    {
        string css = ".a { " + declaration + "; }";
        Gen.Result r = Build(css);
        Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == "OUI0102");
        Assert.Empty(r.CompileErrors);
        string prop = declaration.Substring(0, declaration.IndexOf(':'));
        Assert.Contains("'" + prop + "'", d.GetMessage(), StringComparison.Ordinal);
        if (hint is not null)
        {
            Assert.Contains(hint, d.GetMessage(), StringComparison.Ordinal);
        }

        // The squiggle sits on the value (or the misspelt keyword), not on the property.
        int valueAt = css.IndexOf(':') + 1;
        Assert.True(d.Location.SourceSpan.Start >= valueAt, "span starts in the value");
    }

    [Fact]
    public void TheHintNamesTheNearestKeyword()
    {
        Diagnostic d = Assert.Single(Build(".a { position: stickyy; }").Diagnostics, x => x.Id == "OUI0102");
        Assert.Contains("did you mean 'sticky'?", d.GetMessage(), StringComparison.Ordinal);
        Diagnostic e = Assert.Single(Build(".a { display: flexx; }").Diagnostics, x => x.Id == "OUI0102");
        Assert.Contains("did you mean 'flex'?", e.GetMessage(), StringComparison.Ordinal);
    }

    [Theory]
    // keywords
    [InlineData("position: sticky")]
    [InlineData("display: flex")]
    [InlineData("display: inline-flex")]
    [InlineData("display: grid")]
    [InlineData("display: none")]
    [InlineData("display: block flow")]
    [InlineData("display: inline flow-root")]
    [InlineData("display: list-item")]
    [InlineData("display: contents")]
    [InlineData("display: table-cell")]
    [InlineData("display: -webkit-box")]
    [InlineData("align-items: center")]
    [InlineData("align-items: safe center")]
    [InlineData("align-items: first baseline")]
    [InlineData("justify-content: space-between")]
    [InlineData("overflow: hidden auto")]
    [InlineData("cursor: pointer")]
    [InlineData("cursor: url(a.png) 2 2, auto")]
    // lengths, percentages, numbers, integers
    [InlineData("width: 10px")]
    [InlineData("width: 50%")]
    [InlineData("width: auto")]
    [InlineData("width: fit-content")]
    [InlineData("width: fit-content(20em)")]
    [InlineData("width: 0")]
    [InlineData("width: 100dvh")]
    [InlineData("width: 10cqw")]
    [InlineData("width: 1.5REM")]
    [InlineData("margin: 0 auto")]
    [InlineData("margin: -4px 8px 0 1em")]
    [InlineData("padding: 1px 2px 3px 4px")]
    [InlineData("opacity: .5")]
    [InlineData("opacity: 50%")]
    [InlineData("z-index: -1")]
    [InlineData("z-index: auto")]
    [InlineData("flex: 1")]
    [InlineData("flex: 1 1 0%")]
    [InlineData("flex: 0 0 200px")]
    [InlineData("flex: none")]
    [InlineData("line-height: 1.5")]
    [InlineData("line-height: 24px")]
    [InlineData("font-weight: 600")]
    [InlineData("font-weight: bold")]
    [InlineData("font-size: 14px")]
    [InlineData("font-size: 1.25rem")]
    [InlineData("font-size: large")]
    [InlineData("font-size: smaller")]
    [InlineData("order: -2")]
    [InlineData("aspect-ratio: 16 / 9")]
    [InlineData("aspect-ratio: 1")]
    [InlineData("aspect-ratio: auto 4 / 3")]
    [InlineData("gap: 8px")]
    [InlineData("gap: 8px 16px")]
    [InlineData("inset: 0")]
    [InlineData("inset: 0 auto auto 4px")]
    [InlineData("border-radius: 4px")]
    [InlineData("border-radius: 4px 8px / 2px")]
    [InlineData("border-radius: 9999px")]
    [InlineData("border-width: thin")]
    // colours
    [InlineData("color: red")]
    [InlineData("color: #fff")]
    [InlineData("color: #FFFFFF80")]
    [InlineData("color: rgb(0 0 0 / 50%)")]
    [InlineData("color: rgba(0, 0, 0, .5)")]
    [InlineData("color: hsl(210 40% 98%)")]
    [InlineData("color: oklch(0.7 0.1 200)")]
    [InlineData("color: color-mix(in srgb, red 40%, blue)")]
    [InlineData("color: light-dark(#000, #fff)")]
    [InlineData("color: currentColor")]
    [InlineData("color: transparent")]
    [InlineData("color: CanvasText")]
    [InlineData("background-color: Highlight")]
    [InlineData("border-color: red blue")]
    [InlineData("accent-color: auto")]
    // functions
    [InlineData("width: calc(100% - 2 * 8px)")]
    [InlineData("width: min(100%, 40rem)")]
    [InlineData("width: clamp(10px, 5vw, 20px)")]
    [InlineData("margin: max(1px, 2px) calc(1em + 2px)")]
    [InlineData("opacity: calc(1 / 3)")]
    [InlineData("z-index: calc(1 + 2)")]
    [InlineData("width: var(--w)")]
    [InlineData("width: var(--w, 10px)")]
    [InlineData("padding: env(safe-area-inset-top) 8px")]
    [InlineData("color: var(--fg)")]
    [InlineData("display: var(--d)")]
    [InlineData("border: 1px solid var(--border)")]
    // images and gradients
    [InlineData("background: url(a.png)")]
    [InlineData("background: url('a.png') no-repeat center / cover")]
    [InlineData("background: linear-gradient(to right, red, blue)")]
    [InlineData("background: linear-gradient(45deg, #000 0%, #fff 100%)")]
    [InlineData("background: radial-gradient(circle at 50% 50%, red, blue)")]
    [InlineData("background: conic-gradient(from 0deg, red, blue)")]
    [InlineData("background: red")]
    [InlineData("background: none")]
    [InlineData("background: url(a.png), linear-gradient(red, blue)")]
    [InlineData("background-image: linear-gradient(red, blue), none")]
    [InlineData("background-size: cover")]
    [InlineData("background-size: 10px auto")]
    [InlineData("background-position: center top")]
    [InlineData("background-position: 10px 20px")]
    [InlineData("background-repeat: no-repeat")]
    [InlineData("background-repeat: repeat-x")]
    [InlineData("border-image-source: url(a.png)")]
    [InlineData("mask-image: linear-gradient(black, transparent)")]
    // shorthands and lists
    [InlineData("border: 1px solid red")]
    [InlineData("border: 1px solid")]
    [InlineData("border: none")]
    [InlineData("border-bottom: 2px dashed currentColor")]
    [InlineData("outline: 2px solid var(--ring)")]
    [InlineData("outline-offset: 2px")]
    [InlineData("box-shadow: 0 1px 2px rgba(0,0,0,.1)")]
    [InlineData("box-shadow: inset 0 0 0 1px red, 0 4px 6px -1px rgb(0 0 0 / 0.1)")]
    [InlineData("box-shadow: none")]
    [InlineData("text-shadow: 1px 1px 2px black")]
    [InlineData("transition: opacity 150ms ease-in-out")]
    [InlineData("transition: color .15s, background-color .15s cubic-bezier(.4, 0, .2, 1)")]
    [InlineData("transition: all 0.3s steps(4, jump-end)")]
    [InlineData("transition: none")]
    [InlineData("transition-property: opacity, transform")]
    [InlineData("transition-duration: 150ms, 1s")]
    [InlineData("animation: spin 1s linear infinite")]
    [InlineData("animation: fade-in .2s ease-out both")]
    [InlineData("animation-name: spin")]
    [InlineData("animation-duration: 1s")]
    [InlineData("animation-iteration-count: infinite")]
    [InlineData("transform: translate(-50%, -50%) rotate(45deg) scale(1.1)")]
    [InlineData("transform: translateX(10px)")]
    [InlineData("transform: none")]
    [InlineData("translate: 10px 20px")]
    [InlineData("rotate: 45deg")]
    [InlineData("scale: 1.2")]
    [InlineData("filter: blur(4px) brightness(1.2)")]
    [InlineData("backdrop-filter: blur(8px)")]
    [InlineData("clip-path: inset(0 round 4px)")]
    [InlineData("grid-template-columns: repeat(3, 1fr)")]
    [InlineData("grid-template-columns: 200px minmax(0, 1fr) auto")]
    [InlineData("grid-template-columns: [full-start] 1fr [full-end]")]
    [InlineData("grid-template-areas: \"a b\" \"c d\"")]
    [InlineData("grid-template-columns: repeat(auto-fill, minmax(120px, 1fr))")]
    [InlineData("grid-column: 1 / -1")]
    [InlineData("grid-column: span 2")]
    [InlineData("grid-area: header")]
    [InlineData("grid-auto-flow: row dense")]
    [InlineData("font: 14px/1.5 sans-serif")]
    [InlineData("font: italic bold 12px/30px Georgia, serif")]
    [InlineData("font-family: Inter, \"Segoe UI\", system-ui, sans-serif")]
    [InlineData("font-family: -apple-system, BlinkMacSystemFont, monospace")]
    [InlineData("font-variant-numeric: tabular-nums")]
    [InlineData("font-feature-settings: \"cv02\", \"cv03\"")]
    [InlineData("text-decoration: underline dotted red")]
    [InlineData("text-overflow: ellipsis")]
    [InlineData("white-space: nowrap")]
    [InlineData("letter-spacing: -0.025em")]
    [InlineData("content: \"\"")]
    [InlineData("content: \"x\" attr(data-x)")]
    [InlineData("content: counter(n) \". \"")]
    [InlineData("quotes: none")]
    [InlineData("list-style: none")]
    [InlineData("list-style-type: disc")]
    [InlineData("container-type: inline-size")]
    [InlineData("container-name: sidebar")]
    [InlineData("container: sidebar / inline-size")]
    [InlineData("scroll-snap-type: x mandatory")]
    [InlineData("scrollbar-width: thin")]
    [InlineData("touch-action: pan-y")]
    [InlineData("user-select: none")]
    [InlineData("fill: currentColor")]
    [InlineData("fill: none")]
    [InlineData("stroke: url(#a)")]
    [InlineData("stroke-width: 1.5")]
    [InlineData("stroke-dasharray: 4 2")]
    [InlineData("color: red !important")]
    [InlineData("width: initial")]
    [InlineData("color: inherit")]
    [InlineData("--x: banana")]
    [InlineData("--x: {}")]
    public void AValidValueBuilds(string declaration)
    {
        var issues = Issues(".a { " + declaration + "; }");
        Assert.Empty(issues.Select(i => i.Descriptor.Id + ": " + string.Join(" | ", i.Args)));
    }

    [Fact]
    public void ABoundStyleValueIsNotChecked()
    {
        Gen.Result r = Gen.Run(Body, "<p style:width=\"{Width}\" style:color='{Tone}'>x</p>");
        Assert.DoesNotContain(r.Diagnostics, d => d.Id.StartsWith("OUI01", StringComparison.Ordinal));
    }

    [Fact]
    public void AnInlineStyleAttributeIsChecked()
    {
        Gen.Result r = Gen.Run(Body, "<p style=\"width: banana; color: red\">x</p>");
        Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == "OUI0102");
        Assert.Contains("'width'", d.GetMessage(), StringComparison.Ordinal);
        Gen.Result ok = Gen.Run(Body, "<p style=\"width: calc(100% - 4px); color: #abc\">x</p>");
        Assert.Empty(ok.Diagnostics);
    }

    [Fact]
    public void AStyleDirectiveWithAStaticValueIsChecked()
    {
        Gen.Result r = Gen.Run(Body, "<p style:display=\"flexx\">x</p>");
        Assert.Contains(r.Diagnostics, x => x.Id == "OUI0102");
    }

    [Fact]
    public void TheValueErrorNamesTheSyntaxItExpected()
    {
        Diagnostic d = Assert.Single(Build(".a { width: banana; }").Diagnostics, x => x.Id == "OUI0102");
        Assert.Contains("min-content", d.GetMessage(), StringComparison.Ordinal);
        Assert.Contains("box-size", d.GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownPropertyPointsAtADocsPageThatExists()
    {
        Diagnostic d = Assert.Single(Build(".a { zzzzzzz: 1; }").Diagnostics, x => x.Id == "OUI0101");
        Assert.Contains("https://github.com/recursive-ai-oss/oneui-csharp/blob/main/docs/css-properties.md", d.GetMessage(), StringComparison.Ordinal);
        Assert.Equal("https://github.com/recursive-ai-oss/oneui-csharp/blob/main/docs/css-support.md", d.Descriptor.HelpLinkUri);
        Diagnostic near = Assert.Single(Build(".a { colr: red; }").Diagnostics, x => x.Id == "OUI0101");
        Assert.Contains("did you mean 'color'?", near.GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void EveryDiagnosticLinksToAReachablePage()
    {
        foreach (string id in new[] { "OUI0004", "OUI0100", "OUI0105", "OUI0106" })
        {
            Assert.StartsWith("https://github.com/recursive-ai-oss/oneui-csharp/blob/main/docs/", GetHelp(id), StringComparison.Ordinal);
        }

        static string GetHelp(string id) =>
            typeof(Diag).GetFields().Where(f => f.FieldType == typeof(DiagnosticDescriptor)).Select(f => (DiagnosticDescriptor)f.GetValue(null)!).First(d => d.Id == id).HelpLinkUri;
    }

    [Fact]
    public void ACustomPropertyHoldsAnything()
    {
        Assert.Empty(Issues(".a { --x: 10pxx banana #xyz; --y: ; }"));
    }
}
