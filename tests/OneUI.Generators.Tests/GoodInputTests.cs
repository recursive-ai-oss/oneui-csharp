using Xunit;

namespace OneUI.Generators.Tests;

public class GoodInputTests
{
    private const string Counter =
        "public partial class Comp { [State] public partial int Count { get; set; } void Increment() => Count++; }";

    private static string Golden(string name, string actual)
    {
        string path = Path.Combine(DiagnosticTests.Root(), "tests/OneUI.Generators.Tests/golden", name);
        if (Environment.GetEnvironmentVariable("ONEUI_UPDATE_GOLDEN") == "1" || !File.Exists(path))
        {
            File.WriteAllText(path, actual);
        }

        return File.ReadAllText(path);
    }

    [Fact]
    public void CounterGeneratesTheExpectedCode()
    {
        Gen.Result r = Gen.Run(Counter, "<button class=\"btn\" on:click=\"Increment\">Clicked {Count} times</button>");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Equal(Golden("counter.g.cs.txt", r.Source).ReplaceLineEndings("\n"), r.Source.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void ScopedCssIsAMethodBodyNotAConstSoAStyleEditIsASupportedHotReloadEdit()
    {
        Gen.Result r = Gen.Run(Counter, "<p class=\"a\">{Count}</p>", ".a { color: red; }");
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains("private static string __Css() => ", r.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("const string __Css", r.Source, StringComparison.Ordinal);
        Assert.Contains(", __Css());", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ListsConditionalsBindingsAndComponentsGenerateCode()
    {
        const string cs = "public partial class Comp { [State] public partial System.Collections.Generic.List<string> Items { get; set; } [State] public partial string Draft { get; set; } " +
            "[State] public partial bool Open { get; set; } void Add() { } }";
        const string html = """
            <input bind:value="Draft" placeholder="New item" />
            <button on:click="{Add()}" disabled="{Draft.Length == 0}" class:primary="{Open}" style:opacity="{Open ? 1 : 0.5}">Add</button>
            <ul>
              <template each="{Items}" item="item" index="i" key="{item}">
                <li class='row {(i % 2 == 0 ? "even" : "odd")}'>{i + 1}. {item}</li>
              </template>
            </ul>
            <template if="{Open}"><p>open</p></template><template else><p>closed</p></template>
            """;
        Gen.Result r = Gen.Run(cs, html);
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".Each(", r.Source, StringComparison.Ordinal);
        Assert.Contains(".BindValue(", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void DependenciesAreTheStateEachBindingReads()
    {
        const string cs = "public partial class Comp { [State] public partial int A { get; set; } [State] public partial int B { get; set; } [State] public partial int C { get; set; } }";
        Gen.Result r = Gen.Run(cs, "<p title=\"{A}\"><b>{B}</b><i>{A + C}</i></p>");
        Assert.Empty(r.Diagnostics);
        Assert.Contains("\"title\", 0x1UL", r.Source, StringComparison.Ordinal);
        Assert.Contains(".Text(0x2UL", r.Source, StringComparison.Ordinal);
        Assert.Contains(".Text(0x5UL", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void EventTableMatchesTheRuntime()
    {
        foreach ((string type, string payload) in OneUI.Generators.Template.HtmlSupport.Events)
        {
            Assert.Equal(payload, OneUI.Components.DomEvents.PayloadOf(type)?.Name);
        }
    }

    [Fact]
    public void CssTableKnowsTheCommonProperties()
    {
        foreach (string p in new[] { "display", "color", "margin", "padding", "border-radius", "flex", "gap", "background", "font-size", "--brand" })
        {
            Assert.True(OneUI.Generators.Css.CssSupport.IsSupported(p), p);
        }

        Assert.False(OneUI.Generators.Css.CssSupport.IsSupported("colr"));
        Assert.False(OneUI.Generators.Css.CssSupport.IsSupported("-webkit-box-orient"));
    }

    [Fact]
    public void SvgPaintPropertiesAreAcceptedAndCheckedInStylesheets()
    {
        const string good = ".a { fill: currentColor; stroke: var(--x); stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; "
            + "fill-opacity: .5; stroke-opacity: 1; stroke-dasharray: 4 2; fill-rule: evenodd; }";
        Gen.Result r = Gen.Run("public partial class Comp { }", "<p class=\"a\">x</p>", good);
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);

        Gen.Result bad = Gen.Run("public partial class Comp { }", "<p class=\"a\">x</p>", ".a { stroke-linecap: sharp; }");
        Assert.Contains(bad.Diagnostics, d => d.Id == "OUI0102");

        // The engine applies these; a property it does not know is still rejected.
        foreach (string p in new[] { "cursor", "text-overflow", "scrollbar-width", "scrollbar-color", "scrollbar-gutter" })
        {
            Assert.True(OneUI.Generators.Css.CssSupport.IsSupported(p), p);
        }

        Assert.False(OneUI.Generators.Css.CssSupport.IsSupported("color-rendering"));
    }

    [Fact]
    public void CursorTakesEveryCssKeywordAndRejectsOthers()
    {
        string[] keywords = ["auto", "default", "none", "context-menu", "help", "pointer", "progress", "wait", "cell", "crosshair", "text", "vertical-text", "alias", "copy", "move",
            "no-drop", "not-allowed", "grab", "grabbing", "all-scroll", "col-resize", "row-resize", "n-resize", "e-resize", "s-resize", "w-resize", "ne-resize", "nw-resize",
            "se-resize", "sw-resize", "ew-resize", "ns-resize", "nesw-resize", "nwse-resize", "zoom-in", "zoom-out", "hand"];
        string good = string.Concat(keywords.Select((k, i) => $".c{i} {{ cursor: {k}; }}\n")) + ".u { cursor: url(a.png) 4 4, url(b.png), pointer; }\n.v { cursor: inherit; }";
        Gen.Result r = Gen.Run("public partial class Comp { }", "<p class=\"c0\">x</p>", good);
        Assert.Empty(r.Diagnostics);

        Gen.Result bad = Gen.Run("public partial class Comp { }", "<p class=\"a\">x</p>", ".a { cursor: hnad; }");
        Assert.Contains(bad.Diagnostics, d => d.Id == "OUI0102");
        Gen.Result bad2 = Gen.Run("public partial class Comp { }", "<p class=\"a\">x</p>", ".a { cursor: url(a.png), sideways; }");
        Assert.Contains(bad2.Diagnostics, d => d.Id == "OUI0102");
    }

    private static readonly string[] UserSelectValues = ["auto", "text", "none", "contain", "all", "inherit"];

    [Fact]
    public void UserSelectTakesItsKeywordsAndRejectsOthers()
    {
        const string cs = "public partial class Comp { [State] public partial string Mode { get; set; } }";
        foreach (string name in new[] { "user-select", "-webkit-user-select" })
        {
            string css = string.Concat(UserSelectValues.Select((k, i) => $".c{i} {{ {name}: {k}; }}\n"));
            Gen.Result r = Gen.Run(cs, "<p class=\"c0\" style=\"" + name + ": none\" style:" + name + "=\"all\">x</p>", css);
            Assert.Empty(r.Diagnostics);
            Assert.Empty(r.CompileErrors);

            Gen.Result bad = Gen.Run(cs, "<p class=\"a\">x</p>", $".a {{ {name}: bogus; }}");
            Assert.Contains(bad.Diagnostics, d => d.Id == "OUI0102");
            Gen.Result badInline = Gen.Run(cs, "<p style=\"" + name + ": bogus\">x</p>");
            Assert.Contains(badInline.Diagnostics, d => d.Id == "OUI0102");
        }
    }

    [Fact]
    public void SvgAndRefGenerateNamespacedElementsAndBindings()
    {
        const string cs = "public partial class Comp { [State] public partial string Color { get; set; } public ElementRef Box { get; } = new(); }";
        const string html = "<div ref=\"{Box}\" tabindex=\"0\"><svg viewBox=\"0 0 24 24\" stroke=\"{Color}\" xmlns=\"http://www.w3.org/2000/svg\"><linearGradient id=\"g\"><stop offset=\"0\" /></linearGradient><path d=\"M0 0h24\" stroke-width=\"2\" /></svg></div>";
        Gen.Result r = Gen.Run(cs, html);
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        Assert.Contains(".SvgElement(\"svg\")", r.Source, StringComparison.Ordinal);
        Assert.Contains(".SvgElement(\"linearGradient\")", r.Source, StringComparison.Ordinal);
        Assert.Contains("\"viewBox\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("\"stroke-width\"", r.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("xmlns", r.Source, StringComparison.Ordinal);
        Assert.Contains(".Ref((Box), __e", r.Source, StringComparison.Ordinal);
        Assert.Contains(".Element(\"div\")", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void TemplatedComponentsWriteTheirSlotNamesIntoTheAssembly()
    {
        Gen.Result r = Gen.Run("public partial class Comp { }", "<slot name=\"head\" /><slot />");
        Assert.Contains("[assembly: global::OneUI.GeneratorSupport.ComponentSlots(\"App.Comp\", \"default\", \"head\")]", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void GeneratedMembersAreDocumented()
    {
        Gen.Result r = Gen.Run(Counter, "<b>{Count}</b>");
        Assert.Equal(3, r.Source.Split("/// <inheritdoc />", StringSplitOptions.None).Length - 1);
    }
}
