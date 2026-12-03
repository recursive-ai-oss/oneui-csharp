using Xunit;

namespace OneUI.Generators.Tests;

public class HotTableTests
{
    private const string Cs =
        "public partial class Comp { [State] public partial System.Collections.Generic.List<string> Items { get; set; } [State] public partial string Draft { get; set; } " +
        "[State] public partial bool Open { get; set; } [State] public partial int Count { get; set; } void Add() { } void Hit(MouseEvent e) { } }" +
        " public partial class Chip { [Param] public partial string Label { get; set; } [Param] public partial int Size { get; set; } }";

    private const string Html = """
        <input bind:value="Draft" placeholder="New item" />
        <input type="checkbox" bind:checked="Open" />
        <button on:click="{Add()}" on:dblclick="Hit" disabled="{Draft.Length == 0}" class:primary="{Open}" style:opacity="{Open ? 1 : 0.5}">Add</button>
        <ul>
          <template each="{Items}" item="item" index="i" key="{item}">
            <li class='row {(i % 2 == 0 ? "even" : "odd")}'>{i + 1}. {item}</li>
          </template>
        </ul>
        <template if="{Open}"><Chip Label="{Draft}" Size="3" /></template><template else><p>closed</p></template>
        """;

    private static readonly string[] HotMarkers = ["RegisterHotTable", "__SrcFile", ".Source(", "TrySetState", "HotSupport"];

    [Fact]
    public void AReleaseBuildGeneratesNoHotReloadCode()
    {
        Gen.Result r = Gen.Run(Cs, Html, extraCs: string.Empty, more: [("Chip", "<i>{Label}</i>")]);
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        foreach (string marker in HotMarkers)
        {
            Assert.DoesNotContain(marker, r.Source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ADevelopmentBuildGeneratesTheTableAndElementLinesAndStillCompiles()
    {
        Gen.Result r = Gen.Run(Cs, Html, hot: true, more: [("Chip", "<i>{Label}</i>")]);
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
        foreach (string marker in HotMarkers)
        {
            Assert.Contains(marker, r.Source, StringComparison.Ordinal);
        }

        // One entry per kind of thing the template uses, keyed by its text and the row variables in scope.
        Assert.Contains("__t.Value(\"\", \"Draft\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("__t.Flag(\"\", \"Open\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("__t.Each(\"\", \"Items\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("__t.Value(\"item|i\", \"item\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("__t.Key(\"item|i\", \"item\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("__t.Handler(\"\", \"click\", \"s:Add()\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("__t.Handler(\"\", \"dblclick\", \"m:Hit\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("__t.SetString(\"\", \"Draft\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("__t.SetBool(\"\", \"Open\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("__t.ChildComponent(\"Chip\"", r.Source, StringComparison.Ordinal);
        Assert.Contains("__t.ParamLiteral(\"Chip\", \"Size\"", r.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ATemplateWithAnErrorStillReportsItsDiagnosticAndWritesNoTable()
    {
        Gen.Result r = Gen.Run(Cs, "<blink>x</blink>", hot: true);
        Assert.Contains(r.Diagnostics, d => d.Id == "OUI0010");
        Assert.DoesNotContain("RegisterHotTable", r.Source, StringComparison.Ordinal);
    }
}
