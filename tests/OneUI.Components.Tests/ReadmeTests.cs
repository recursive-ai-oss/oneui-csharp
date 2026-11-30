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
        Assert.Contains(Read("tests", "OneUI.Components.Tests", "Samples", "Counter.html").Trim(), doc, StringComparison.Ordinal);
        Assert.Contains(Read("tests", "OneUI.Components.Tests", "Samples", "Counter.cs").Replace("namespace OneUI.Components.Tests.Samples;\n\n", "").Trim(), doc, StringComparison.Ordinal);
        Assert.Contains(Between("BuilderExample.cs", "// snippet:begin", "// snippet:end"), doc, StringComparison.Ordinal);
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
