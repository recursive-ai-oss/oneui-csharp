using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using OneUI.Generators;

namespace OneUI.Generators.Tests;

/// <summary>Runs the markup compiler in-process on a class, a template and an optional stylesheet.</summary>
internal static class Gen
{
    private sealed class Text(string path, string content) : AdditionalText
    {
        public override string Path { get; } = path;

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(content);
    }

    public sealed record Result(ImmutableArray<Diagnostic> Diagnostics, string Source, ImmutableArray<Diagnostic> CompileErrors);

    /// <summary>Supplies the OneUIHotReload build property the way MSBuild does.</summary>
    private sealed class Options(bool hot, bool strict) : AnalyzerConfigOptionsProvider
    {
        private sealed class Values(bool hot, bool strict) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value)
            {
                value = key == "build_property.OneUIHotReload" ? (hot ? "true" : "false") : key == "build_property.OneUIStrictTemplates" ? (strict ? "true" : "false") : null;
                return value is not null;
            }
        }

        public override AnalyzerConfigOptions GlobalOptions { get; } = new Values(hot, strict);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;
    }

    private static readonly MetadataReference[] Refs = BuildRefs();

    private static MetadataReference[] BuildRefs()
    {
        var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var list = trusted.Where(p => Path.GetFileName(p) is "System.Runtime.dll" or "System.Private.CoreLib.dll" or "System.Collections.dll" or "System.Linq.dll" or "System.Console.dll" or "netstandard.dll" or "System.Threading.Tasks.dll")
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToList();
        list.Add(MetadataReference.CreateFromFile(typeof(OneUI.Components.Component).Assembly.Location));
        return [.. list];
    }

    /// <summary>Compiles a component library (its markup through the generator) and returns it as a reference for <see cref="Run"/>.</summary>
    public static MetadataReference Library(string assemblyName, string cs, params (string Name, string Html, string? Css)[] files) =>
        Library(assemblyName, cs, [], files);

    /// <summary>As <see cref="Library(string, string, (string, string, string?)[])"/>, compiled against further references.</summary>
    public static MetadataReference Library(string assemblyName, string cs, MetadataReference[] references, params (string Name, string Html, string? Css)[] files)
    {
        var trees = new[] { CSharpSyntaxTree.ParseText("using OneUI.Components;\nnamespace " + assemblyName + ";\n" + cs, new CSharpParseOptions(LanguageVersion.Latest), "/lib/" + assemblyName + ".cs") };
        var comp = CSharpCompilation.Create(assemblyName, trees, [.. Refs, .. references], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var texts = new List<AdditionalText>();
        foreach ((string n, string h, string? c) in files)
        {
            texts.Add(new Text("/lib/" + n + ".html", h));
            if (c is not null)
            {
                texts.Add(new Text("/lib/" + n + ".css", c));
            }
        }

        GeneratorDriver driver = CSharpGeneratorDriver.Create([new MarkupGenerator().AsSourceGenerator()], additionalTexts: texts, parseOptions: new CSharpParseOptions(LanguageVersion.Latest));
        driver.RunGeneratorsAndUpdateCompilation(comp, out Compilation output, out ImmutableArray<Diagnostic> diags);
        Assert.Empty(diags);
        using var ms = new MemoryStream();
        var emit = output.Emit(ms);
        Assert.True(emit.Success, string.Join("\n", emit.Diagnostics));
        return MetadataReference.CreateFromImage(ms.ToArray());
    }

    /// <summary>One component <c>Name</c>: <paramref name="cs"/> is the class body, <paramref name="html"/> its template.</summary>
    public static Result Run(string cs, string html, string? css = null, string name = "Comp", string extraCs = "", MetadataReference[]? references = null, bool hot = false, bool strict = false, string? fullSource = null, params (string Name, string Html)[] more)
    {
        string source = fullSource ?? "using OneUI.Components;\nnamespace App;\n" + cs + "\n" + extraCs;
        var trees = new[] { CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest), "/proj/" + name + ".cs") };
        var comp = CSharpCompilation.Create("t", trees, references is null ? Refs : [.. Refs, .. references], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var texts = new List<AdditionalText> { new Text("/proj/" + name + ".html", html) };
        if (css is not null)
        {
            texts.Add(new Text("/proj/" + name + ".css", css));
        }

        foreach ((string n, string h) in more)
        {
            texts.Add(new Text("/proj/" + n + ".html", h));
        }

        GeneratorDriver driver = CSharpGeneratorDriver.Create([new MarkupGenerator().AsSourceGenerator()], additionalTexts: texts,
            parseOptions: new CSharpParseOptions(LanguageVersion.Latest), optionsProvider: new Options(hot, strict));
        driver = driver.RunGeneratorsAndUpdateCompilation(comp, out Compilation output, out ImmutableArray<Diagnostic> diags);
        string generated = string.Join("\n", driver.GetRunResult().GeneratedTrees.Select(t => t.GetText().ToString()));
        ImmutableArray<Diagnostic> errors = output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToImmutableArray();
        return new Result(diags, generated, errors);
    }
}
