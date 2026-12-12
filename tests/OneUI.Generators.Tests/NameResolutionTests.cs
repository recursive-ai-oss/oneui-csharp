using Xunit;

namespace OneUI.Generators.Tests;

/// <summary>A template's names resolve as code in the component's own file would, and only paired .html files are templates.</summary>
public class NameResolutionTests
{
    private const string Lib = "namespace Lib { public enum Kind { Line, Bar } public static class Maths { public static int Twice(int x) => x * 2; } }\n"
        + "namespace Lib.Deep { public static class Deeper { public static string Hi() => \"hi\"; } }\n";

    private static Gen.Result Run(string source, string html)
    {
        Gen.Result r = Gen.Run("", html, fullSource: source);
        return r;
    }

    private static void Clean(Gen.Result r)
    {
        Assert.DoesNotContain(r.Diagnostics, d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        Assert.Empty(r.CompileErrors);
    }

    [Fact]
    public void FileUsingIsSeen() => Clean(Run(
        "using OneUI.Components;\nusing Lib;\n" + Lib + "namespace App { public partial class Comp { } }", "<p>{Kind.Line}</p>"));

    [Fact]
    public void NamespaceScopedUsingIsSeen() => Clean(Run(
        "using OneUI.Components;\n" + Lib + "namespace App\n{\n using Lib;\n public partial class Comp { }\n}\n", "<p>{Kind.Bar}</p>"));

    [Fact]
    public void UsingInsideAnOuterNamespaceReachesTheInnerOne() => Clean(Run(
        "using OneUI.Components;\n" + Lib + "namespace Outer\n{\n using Lib;\n namespace Inner\n {\n  public partial class Comp { }\n }\n}\n", "<p>{Kind.Bar}</p>"));

    [Fact]
    public void UsingStaticIsSeen() => Clean(Run(
        "using OneUI.Components;\nusing static Lib.Maths;\n" + Lib + "namespace App { public partial class Comp { } }", "<p>{Twice(4)}</p>"));

    [Fact]
    public void AliasIsSeen() => Clean(Run(
        "using OneUI.Components;\nusing K = Lib.Kind;\n" + Lib + "namespace App { public partial class Comp { } }", "<p>{K.Line}</p>"));

    [Fact]
    public void EnclosingNamespaceIsSeen() => Clean(Run(
        "using OneUI.Components;\n" + Lib + "namespace Lib.Deep.Page { public partial class Comp { } }", "<p>{Deeper.Hi()}{Kind.Bar}</p>"));

    [Fact]
    public void GlobalUsingStillWorksAndDuplicatesAreHarmless() => Clean(Run(
        "global using Lib;\nusing Lib;\nusing OneUI.Components;\n" + Lib + "namespace App { public partial class Comp { } }", "<p>{Kind.Line}</p>"));

    [Fact]
    public void ComponentParameterTakesAnEnumFromTheClassUsings() => Clean(Gen.Run("", "<Chart Kind=\"{Kind.Line}\" />", fullSource:
        "using OneUI.Components;\nusing Lib;\n" + Lib + "namespace App { public partial class Comp { }\npublic partial class Chart { [Param] public partial Kind Kind { get; set; } } }",
        more: [("Chart", "<i>{Kind}</i>")]));

    [Fact]
    public void ATypeThatTrulyDoesNotExistStillNamesItself()
    {
        Gen.Result r = Run("using OneUI.Components;\nnamespace App;\npublic partial class Comp { } }", "<p>{Kind.Line}</p>");
        Microsoft.CodeAnalysis.Diagnostic d = Assert.Single(r.Diagnostics, x => x.Id == "OUI0031");
        Assert.Contains("Kind", d.GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void UnpairedHtmlIsLeftAlone()
    {
        Gen.Result r = Gen.Run("public partial class Comp { }", "<p>x</p>", more: [("page", "<!doctype html><title>data</title>"), ("report-2", "<b>x</b>")]);
        Assert.Empty(r.Diagnostics);
        Assert.Empty(r.CompileErrors);
    }

    [Fact]
    public void UnpairedHtmlIsReportedInStrictMode()
    {
        Gen.Result r = Gen.Run("public partial class Comp { }", "<p>x</p>", strict: true, more: [("page", "<title>data</title>")]);
        Assert.Contains(r.Diagnostics, d => d.Id == "OUI0001");
    }
}
