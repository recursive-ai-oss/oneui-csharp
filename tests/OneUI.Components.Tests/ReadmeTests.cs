extern alias readme;
using System.Runtime.CompilerServices;
using OneUI.Components.Tests.Samples;

namespace OneUI.Components.Tests;

/// <summary>The examples in README.md and PACKAGE.md are the code in the samples, so they stay compiling and true.</summary>
public class ReadmeTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Where())!, "..", ".."));

    private static string Where([CallerFilePath] string path = "") => path;

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine([Root, .. parts])).ReplaceLineEndings("\n");

    private static string Between(string file, string begin, string end)
    {
        string text = Read("tests", "OneUI.Components.Tests", "Samples", file);
        int a = text.IndexOf(begin, StringComparison.Ordinal) + begin.Length;
        int b = text.IndexOf(end, a, StringComparison.Ordinal);
        return string.Join("\n", text[a..b].Trim('\n').Split('\n').Select(l => l.Length >= 8 ? l[8..] : l.Trim()));
    }

    [Theory]
    [InlineData("README.md")]
    [InlineData("PACKAGE.md")]
    public void TheExamplesAreTheSampleCode(string file)
    {
        string doc = Read(file);
        foreach (string part in new[] { "Counter.html", "Counter.css", "Counter.cs" })
            Assert.Contains(Read("tests", "OneUI.ReadmeExample", part).Trim(), doc, StringComparison.Ordinal);
        Assert.Contains(HeadlessSnippet, doc, StringComparison.Ordinal);
    }

    [Fact]
    public void TheBuilderExampleIsInTheBuilderPage() =>
        Assert.Contains(Between("BuilderExample.cs", "// snippet:begin", "// snippet:end"), Read("docs", "builder.md"), StringComparison.Ordinal);

    // The test snippet both documents show, run for real in TheDocumentedCounterBehavesAsDescribed.
    private const string HeadlessSnippet = """
        using OneUI.Components;
        using OneUI.Components.Reference;

        var dom = new ReferenceDocument();
        var ctx = new UiContext(dom);
        dom.Context = ctx;
        ctx.Mount(new Counter());

        dom.Click("button");
        dom.Click("button");
        Console.WriteLine(dom.Text("button")); // Clicked 2 times
        """;

    [Fact]
    public void TheDocumentedCounterBehavesAsDescribed()
    {
        var dom = new OneUI.Components.Reference.ReferenceDocument();
        var ctx = new UiContext(dom);
        dom.Context = ctx;
        ctx.Mount(new readme::Counter());
        dom.Click("button");
        dom.Click("button");
        Assert.Equal("Clicked 2 times", dom.Text("button")); // the snippet's claim

        var h = new Harness();
        h.Mount(new readme::Counter());
        Assert.Equal("Clicked 0 times", h.Dom.Text("button"));
        Assert.Equal("Keep going", h.Dom.Text("p"));
        Assert.DoesNotContain("warn", h.Dom.Require("p").GetAttribute("class") ?? "");
        for (int i = 0; i < 9; i++) h.Dom.Click("button");
        Assert.Equal("Clicked 9 times", h.Dom.Text("button"));
        Assert.Equal("Keep going", h.Dom.Text("p"));
        Assert.Null(h.Dom.Query("p.warn"));
        h.Dom.Click("button");
        Assert.Equal("Clicked 10 times", h.Dom.Text("button"));
        Assert.Equal("That's a lot", h.Dom.Text("p"));
        Assert.NotNull(h.Dom.Query("p.warn"));
    }

    [Fact]
    public void TheBuilderExampleBuildsADisplayList()
    {
        var log = new List<string>();
        var list = BuilderExample.Run(log.Add);
        Assert.True(list.Commands.Length > 0);
        Assert.Contains("Hello", list.TextRuns.ToArray().Select(r => r.Text));
    }

    [Fact]
    public void PackageLinksAreAbsolute()
    {
        string doc = Read("PACKAGE.md");
        Assert.DoesNotMatch(@"\]\((?!https?://|#)", doc);
    }
}
