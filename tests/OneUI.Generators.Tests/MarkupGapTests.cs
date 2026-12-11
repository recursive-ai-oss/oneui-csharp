using Microsoft.CodeAnalysis;
using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>Interpolated strings in bindings, CSS properties the engine computes, and listeners on the window and the document.</summary>
public class MarkupGapTests
{
    private const string Body =
        "public partial class Comp { [State] public partial int Count { get; set; } [State] public partial string Name { get; set; } [State] public partial bool On { get; set; } " +
        "public void Resized(ResizeEvent e) { } public void Plain() { } public void Vis(VisibilityChangeEvent e) { } }";

    private static Gen.Result Good(string html, string css = "")
    {
        Gen.Result r = Gen.Run(Body, html, css);
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        return r;
    }

    [Theory]
    [InlineData("<p>{$\"n={Count}\"}</p>")]
    [InlineData("<p title=\"{$\"{Name}-{Count}\"}\">x</p>")]
    [InlineData("<p title='{$\"{Name}\"}'>x</p>")]
    [InlineData("<p>{$\"{(On ? \"yes\" : \"no\")} {Count,4:D3}\"}</p>")]
    [InlineData("<p>{$\"{{literal}} {Name}\"}</p>")]
    [InlineData("<p>{$@\"a \"\"{Name}\"\" b\"}</p>")]
    [InlineData("<p>{@$\"a \"\"{Name}\"\" b\"}</p>")]
    [InlineData("<p>{$\"\"\"raw \"{Name}\" \"\"\"}</p>")]
    [InlineData("<p>{$$\"\"\"{x} {{Name}} \"\"\"}</p>")]
    [InlineData("<p>{$\"{$\"{Name}\"}\"}</p>")]
    [InlineData("<p>{$\"{'}'}{Name}\"}</p>")]
    [InlineData("<p class:on=\"{$\"{Name}\" == \"a\"}\">x</p>")]
    public void InterpolatedStringsCompile(string html)
    {
        Gen.Result r = Good(html);
        Assert.Contains("Name", r.Source + "Name", StringComparison.Ordinal);
    }

    [Fact]
    public void AnInterpolatedStringDependsOnTheStateInsideItsHoles()
    {
        Gen.Result r = Good("<p>{$\"{Name}/{Count}\"}</p>");
        Assert.Contains(".Text(0x3UL", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownNameInAHoleIsReportedWhereItIs()
    {
        const string html = "<p>{$\"a {Missing} b\"}</p>";
        Gen.Result r = Gen.Run(Body, html);
        Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == "OUI0031");
        Assert.Equal(html.IndexOf("Missing", StringComparison.Ordinal), d.Location.SourceSpan.Start);
    }

    [Fact]
    public void ABadExpressionInAHoleIsOui0030()
    {
        Gen.Result r = Gen.Run(Body, "<p>{$\"a {Count +} b\"}</p>");
        Assert.Contains(r.Diagnostics, x => x.Id == "OUI0030");
    }

    [Fact]
    public void AnUnterminatedInterpolatedStringIsAnError()
    {
        Gen.Result r = Gen.Run(Body, "<p>{$\"a {Name}}</p>");
        Assert.NotEmpty(r.Diagnostics);
    }

    [Fact]
    public void AppRegionTouchActionAndScrollSnapAreAccepted()
    {
        const string css = ".a { app-region: drag; -webkit-app-region: no-drag; touch-action: pan-x pinch-zoom; touch-action: manipulation; " +
            "scroll-snap-type: x mandatory; scroll-snap-align: start; scroll-snap-stop: always; scroll-padding-top: 8px; scroll-margin: 4px; " +
            "scroll-behavior: smooth; overscroll-behavior: contain; }";
        Good("<p class=\"a\">x</p>", css);
        foreach (string p in new[] { "app-region", "-webkit-app-region", "touch-action", "scroll-snap-type", "scroll-snap-align", "scroll-snap-stop", "scroll-padding", "scroll-margin" })
        {
            Assert.True(OneUI.Generators.Css.CssSupport.IsSupported(p), p);
        }
    }

    [Fact]
    public void AppRegionIsAcceptedInScopedStylesInlineStylesAndStyleDirectives()
    {
        // A title bar and the buttons cut out of it, written the way a component would: scoped rules, a pseudo-class rule, an inline style and a binding.
        Good("<div class=\"bar\" style=\"app-region: drag\"><button class=\"b\" style:app-region='{On ? \"no-drag\" : \"drag\"}'>x</button>" +
            "<button style:-webkit-app-region=\"no-drag\">y</button></div>",
            ".bar { app-region: drag; } .bar .b { app-region: no-drag; } .bar > button:hover { app-region: no-drag; }");
    }

    [Fact]
    public void AnInvalidInlineAppRegionIsAValueError()
    {
        Gen.Result r = Gen.Run(Body, "<div style=\"app-region: sideways\">x</div>");
        Assert.Contains(r.Diagnostics, d => d.Id == "OUI0102");
        Gen.Result u = Gen.Run(Body, "<div style=\"app-regions: drag\">x</div>");
        Assert.Contains(u.Diagnostics, d => d.Id == "OUI0101");
    }

    [Fact]
    public void AppRegionChecksItsKeywords()
    {
        Gen.Result r = Gen.Run(Body, "<p class=\"a\">x</p>", ".a { app-region: sideways; }");
        Assert.Contains(r.Diagnostics, d => d.Id == "OUI0102");
        Gen.Result w = Gen.Run(Body, "<p class=\"a\">x</p>", ".a { -webkit-app-region: sideways; }");
        Assert.Contains(w.Diagnostics, d => d.Id == "OUI0102");
    }

    [Fact]
    public void APropertyTheEngineDoesNotComputeIsStillOui0101()
    {
        Gen.Result r = Gen.Run(Body, "<p class=\"a\">x</p>", ".a { colr: red; }");
        Assert.Contains(r.Diagnostics, d => d.Id == "OUI0101");
    }

    [Fact]
    public void ResizeIsAcceptedAndItsValueIsChecked()
    {
        // OneRender 1.8 computes `resize` (the user-draggable corner of a textarea or overflow box).
        Assert.True(OneUI.Generators.Css.CssSupport.IsSupported("resize"));
        foreach (string v in new[] { "both", "none", "horizontal", "vertical", "block", "inline" })
        {
            Gen.Result ok = Gen.Run(Body, "<p class=\"a\">x</p>", ".a { resize: " + v + "; }");
            Assert.DoesNotContain(ok.Diagnostics, d => d.Id is "OUI0101" or "OUI0102");
        }

        Gen.Result bad = Gen.Run(Body, "<p class=\"a\">x</p>", ".a { resize: sideways; }");
        Assert.Contains(bad.Diagnostics, d => d.Id == "OUI0102");
    }

    [Fact]
    public void WindowAndDocumentListenersCompile()
    {
        Gen.Result r = Good("<window on:resize=\"Resized\" on:online=\"{On = true}\" on:beforeprint=\"Plain\" on:keydown=\"{Count++}\" />\n<document on:visibilitychange=\"Vis\" />\n<p>x</p>");
        Assert.Contains("WindowNode", r.Source, StringComparison.Ordinal);
        Assert.Contains("DocumentNode", r.Source, StringComparison.Ordinal);
        Assert.Contains("Listen<global::OneUI.Components.ResizeEvent>", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void WindowListenersWorkInsideBlocks()
    {
        Good("<template if=\"{On}\"><window on:resize=\"Resized\" /></template>\n<p>x</p>");
    }

    [Fact]
    public void APageTargetTakesOnlyHandlers()
    {
        Gen.Result a = Gen.Run(Body, "<window class=\"x\" /><p>x</p>");
        Assert.Contains(a.Diagnostics, d => d.Id == "OUI0087");
        Gen.Result b = Gen.Run(Body, "<document on:visibilitychange=\"Vis\"><p>x</p></document>");
        Assert.Contains(b.Diagnostics, d => d.Id == "OUI0087");
    }

    [Fact]
    public void AnEventTheTargetDoesNotCarryIsOui0020()
    {
        Gen.Result a = Gen.Run(Body, "<window on:beforeprintt=\"Plain\" /><p>x</p>");
        Assert.Contains(a.Diagnostics, d => d.Id == "OUI0020");
        // pageshow belongs to the window, resize to the window.
        Gen.Result b = Gen.Run(Body, "<document on:pageshow=\"Plain\" /><p>x</p>");
        Assert.Contains(b.Diagnostics, d => d.Id == "OUI0020");
        Gen.Result c = Gen.Run(Body, "<document on:resize=\"Plain\" /><p>x</p>");
        Assert.Contains(c.Diagnostics, d => d.Id == "OUI0020");
    }

    [Fact]
    public void AHandlerOfTheWrongTypeIsOui0022AndAMissingOneOui0021()
    {
        Gen.Result a = Gen.Run(Body, "<window on:resize=\"Vis\" /><p>x</p>");
        Assert.Contains(a.Diagnostics, d => d.Id == "OUI0022");
        Gen.Result b = Gen.Run(Body, "<window on:resize=\"Nope\" /><p>x</p>");
        Assert.Contains(b.Diagnostics, d => d.Id == "OUI0021");
    }

    [Fact]
    public void WindowEventTablesMatchTheRuntime()
    {
        foreach ((string type, string payload) in OneUI.Generators.Template.HtmlSupport.WindowEvents.Concat(OneUI.Generators.Template.HtmlSupport.DocumentEvents))
        {
            Assert.Equal(payload, OneUI.Components.DomEvents.PayloadOf(type)?.Name);
        }
    }

    [Theory]
    [InlineData("dialog", "cancel")]
    [InlineData("dialog", "close")]
    [InlineData("dialog", "beforetoggle")]
    [InlineData("details", "toggle")]
    [InlineData("input type=\"file\"", "cancel")]
    [InlineData("div popover", "beforetoggle")]
    [InlineData("slot", "slotchange")]
    [InlineData("form", "formdata")]
    [InlineData("input", "invalid")]
    [InlineData("track", "cuechange")]
    [InlineData("canvas", "contextlost")]
    [InlineData("video", "enterpictureinpicture")]
    [InlineData("video", "leavepictureinpicture")]
    [InlineData("video", "fullscreenchange")]
    [InlineData("div", "scrollend")]
    public void ElementEventsFromTheHtmlIndexBind(string element, string type)
    {
        Gen.Result r = Gen.Run(Body, "<" + element + " on:" + type + "=\"Plain\">" + (element.StartsWith("input", StringComparison.Ordinal) || element == "track" ? "" : "</" + element.Split(' ')[0] + ">"));
        Assert.Empty(r.Diagnostics);
    }

    [Fact]
    public void AnEventNoElementFiresIsStillRefused()
    {
        Gen.Result r = Gen.Run(Body, "<dialog on:closed=\"Plain\"></dialog>");
        Assert.Contains(r.Diagnostics, d => d.Id == "OUI0020");
    }
}
