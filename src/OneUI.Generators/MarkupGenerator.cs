using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using OneUI.Generators.Template;

namespace OneUI.Generators;

/// <summary>
/// Turns each <c>Name.html</c> (and optional <c>Name.css</c>) supplied as additional files into the partial class <c>Name</c>:
/// code that creates the nodes and fine-grained updates for the state they read, after checking every name in the template.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class MarkupGenerator : IIncrementalGenerator
{
    private const string StateAttr = "OneUI.Components.StateAttribute";
    private const string ParamAttr = "OneUI.Components.ParamAttribute";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<AdditionalText> files = context.AdditionalTextsProvider.Where(t =>
            t.Path.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || t.Path.EndsWith(".css", StringComparison.OrdinalIgnoreCase));
        // The OneUIHotReload MSBuild property (true in Debug builds) asks for the template table and element lines of a development build.
        IncrementalValueProvider<bool> hot = context.AnalyzerConfigOptionsProvider.Select((o, _) =>
            o.GlobalOptions.TryGetValue("build_property.OneUIHotReload", out string? v) && string.Equals(v, "true", StringComparison.OrdinalIgnoreCase));
        // OneUIStrictTemplates (MSBuild, default false): every .html file must pair with a class, so a misnamed template is OUI0001.
        IncrementalValueProvider<bool> strict = context.AnalyzerConfigOptionsProvider.Select((o, _) =>
            o.GlobalOptions.TryGetValue("build_property.OneUIStrictTemplates", out string? v) && string.Equals(v, "true", StringComparison.OrdinalIgnoreCase));
        IncrementalValueProvider<(((Compilation Left, ImmutableArray<AdditionalText> Right) Left, bool Right) Left, bool Right)> all =
            context.CompilationProvider.Combine(files.Collect()).Combine(hot).Combine(strict);
        context.RegisterSourceOutput(all, (spc, pair) => Run(spc, pair.Left.Left.Left, pair.Left.Left.Right, pair.Left.Right, pair.Right));
    }

    private sealed class Template
    {
        public AdditionalText File { get; set; } = null!;

        public SourceText Text { get; set; } = null!;

        public string Name { get; set; } = "";

        public string Dir { get; set; } = "";

        public AdditionalText? Css { get; set; }

        public SourceText? CssText { get; set; }

        public HashSet<string> Slots { get; } = new HashSet<string>();

        public string? ForwardTag { get; set; }
    }

    private static void Run(SourceProductionContext spc, Compilation compilation, ImmutableArray<AdditionalText> files, bool hot, bool strict)
    {
        var templates = new List<Template>();
        var css = new Dictionary<string, AdditionalText>(StringComparer.OrdinalIgnoreCase);
        foreach (AdditionalText f in files)
        {
            if (f.Path.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
            {
                css[Path.ChangeExtension(f.Path, null)] = f;
            }
        }

        foreach (AdditionalText f in files)
        {
            if (!f.Path.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || f.GetText(spc.CancellationToken) is not { } text)
            {
                continue;
            }

            var t = new Template { File = f, Text = text, Name = Path.GetFileNameWithoutExtension(f.Path), Dir = Path.GetDirectoryName(f.Path) ?? "" };
            if (css.TryGetValue(Path.ChangeExtension(f.Path, null), out AdditionalText? c) && c.GetText(spc.CancellationToken) is { } ct)
            {
                t.Css = c;
                t.CssText = ct;
            }

            TemplateParser parsed = TemplateParser.Parse(text.ToString());
            CollectSlots(parsed.Roots, t.Slots);
            t.ForwardTag = FindForwardTag(parsed.Roots);
            templates.Add(t);
        }

        List<INamedTypeSymbol> classes = AllClasses(compilation.Assembly.GlobalNamespace).ToList();

        // An .html file with no class of its name is not a template (a data file, a document the app loads); the project can ask for
        // OUI0001 on it with OneUIStrictTemplates.
        if (!strict)
        {
            var classNames = new HashSet<string>(classes.Select(c => c.Name), StringComparer.Ordinal);
            templates.RemoveAll(t => !classNames.Contains(t.Name));
        }

        if (templates.Count == 0)
        {
            return;
        }

        var byTemplateName = templates.GroupBy(t => t.Name).ToDictionary(g => g.Key, g => g.First());
        var components = new Dictionary<string, ComponentRef>();
        foreach (INamedTypeSymbol c in classes)
        {
            // A nested class is found by C# lookup from the classes that can see it (ComponentCompiler.FindNested), not by name project-wide.
            if (components.ContainsKey(c.Name) || (c.ContainingType is not null && !byTemplateName.ContainsKey(c.Name)))
            {
                continue;
            }

            bool templated = byTemplateName.ContainsKey(c.Name);
            if (templated || ComponentCompiler.DerivesFromComponent(c))
            {
                components[c.Name] = new ComponentRef(c, templated ? byTemplateName[c.Name].Slots : null, templated ? byTemplateName[c.Name].ForwardTag : null);
            }
        }

        AddReferencedComponents(compilation, components);
        Dictionary<string, ProxyRef> proxies = FindProxies(compilation);

        foreach (Template t in templates)
        {
            spc.CancellationToken.ThrowIfCancellationRequested();
            Compile(spc, compilation, t, classes, components, proxies, hot);
        }

        EmitSlotManifest(spc, components);
    }

    /// <summary>
    /// Finds the typed proxies of custom elements: classes marked with an attribute whose metadata name is
    /// <c>RecursiveAI.OneWebRuntime.Proxies.JsElementAttribute</c>, in this project or in a reference. Only the attribute's name is matched, so
    /// OneUI needs no reference to the package that defines it. A project's own proxy wins over a referenced one.
    /// </summary>
    private static Dictionary<string, ProxyRef> FindProxies(Compilation compilation)
    {
        var found = new Dictionary<string, ProxyRef>();
        void Collect(IEnumerable<INamedTypeSymbol> types, bool own)
        {
            foreach (INamedTypeSymbol c in types)
            {
                string? tag = null;
                HashSet<string>? slots = null;
                foreach (AttributeData a in c.GetAttributes())
                {
                    string? n = a.AttributeClass is { } ac ? ac.ToDisplayString() : null;
                    if (n == ProxyRef.ElementAttribute && a.ConstructorArguments.Length >= 1 && a.ConstructorArguments[0].Value is string tg)
                    {
                        tag = tg;
                    }
                    else if (n == ProxyRef.SlotAttribute && a.ConstructorArguments.Length >= 1 && a.ConstructorArguments[0].Value is string sl)
                    {
                        (slots ??= new HashSet<string>()).Add(sl);
                    }
                }

                if (tag is not null && (own || !found.ContainsKey(tag)) && (!own || !found.TryGetValue(tag, out ProxyRef? prior) || !prior.Type.Locations.Any(l => l.IsInSource)))
                {
                    found[tag] = new ProxyRef(tag, c, slots);
                }
            }
        }

        Collect(AllClasses(compilation.Assembly.GlobalNamespace), own: true);

        // A reference can hold proxies only if it defines the attribute or was built against something that does, so the BCL and the like are not walked.
        var definers = new HashSet<string>();
        foreach (IAssemblySymbol asm in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            if (asm.GetTypeByMetadataName(ProxyRef.ElementAttribute) is not null)
            {
                definers.Add(asm.Name);
            }
        }

        bool ownDefines = compilation.Assembly.GetTypeByMetadataName(ProxyRef.ElementAttribute) is not null;
        if (definers.Count > 0 || ownDefines)
        {
            foreach (IAssemblySymbol asm in compilation.SourceModule.ReferencedAssemblySymbols)
            {
                if (definers.Contains(asm.Name) || asm.Modules.Any(m => m.ReferencedAssemblies.Any(r => definers.Contains(r.Name))))
                {
                    Collect(PublicClasses(asm.GlobalNamespace).Where(c => compilation.IsSymbolAccessibleWithin(c, compilation.Assembly)), own: false);
                }
            }
        }

        return found;
    }

    private const string ForwardAttr = "OneUI.GeneratorSupport.ComponentForwardAttribute";
    private const string SlotsAttr = "OneUI.GeneratorSupport.ComponentSlotsAttribute";

    /// <summary>
    /// Adds the component classes declared in referenced assemblies that themselves use OneUI, so a template can name them. The slot names
    /// come from the <c>ComponentSlots</c> attributes the compiler wrote into those assemblies; a component without one is hand-written
    /// and takes any slot name. A name the project declares itself wins; a name two references both declare is reported where it is used.
    /// </summary>
    private static void AddReferencedComponents(Compilation compilation, Dictionary<string, ComponentRef> components)
    {
        var fromReferences = new Dictionary<string, ComponentRef>();
        foreach (IAssemblySymbol asm in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            if (asm.Name == "OneUI" || !asm.Modules.Any(m => m.ReferencedAssemblies.Any(r => r.Name == "OneUI")))
            {
                continue;
            }

            var slots = new Dictionary<string, HashSet<string>>();
            var forwards = new Dictionary<string, string>();
            foreach (AttributeData a in asm.GetAttributes())
            {
                if (a.AttributeClass?.ToDisplayString() == ForwardAttr && a.ConstructorArguments.Length == 2
                    && a.ConstructorArguments[0].Value is string ft && a.ConstructorArguments[1].Value is string tag)
                {
                    forwards[ft] = tag;
                }

                if (a.AttributeClass?.ToDisplayString() == SlotsAttr && a.ConstructorArguments.Length == 2 && a.ConstructorArguments[0].Value is string type)
                {
                    var set = new HashSet<string>();
                    foreach (TypedConstant v in a.ConstructorArguments[1].Values)
                    {
                        if (v.Value is string name)
                        {
                            set.Add(name);
                        }
                    }

                    slots[type] = set;
                }
            }

            foreach (INamedTypeSymbol c in PublicClasses(asm.GlobalNamespace))
            {
                if (components.ContainsKey(c.Name) || c.IsAbstract || c.IsGenericType || !ComponentCompiler.DerivesFromComponent(c)
                    || !compilation.IsSymbolAccessibleWithin(c, compilation.Assembly)
                    || !c.InstanceConstructors.Any(k => k.Parameters.Length == 0 && compilation.IsSymbolAccessibleWithin(k, compilation.Assembly)))
                {
                    continue;
                }

                var reference = new ComponentRef(c, slots.TryGetValue(c.ToDisplayString(), out HashSet<string>? s) ? s : null,
                    forwards.TryGetValue(c.ToDisplayString(), out string? fwd) ? fwd : null);
                if (fromReferences.TryGetValue(c.Name, out ComponentRef? first))
                {
                    first.AmbiguousIn ??= [first.Type.ContainingAssembly.Name];
                    first.AmbiguousIn.Add(asm.Name);
                }
                else
                {
                    fromReferences[c.Name] = reference;
                }
            }
        }

        foreach (KeyValuePair<string, ComponentRef> kv in fromReferences)
        {
            components[kv.Key] = kv.Value;
        }
    }

    private static IEnumerable<INamedTypeSymbol> PublicClasses(INamespaceSymbol ns)
    {
        foreach (INamespaceOrTypeSymbol m in ns.GetMembers())
        {
            if (m is INamespaceSymbol child)
            {
                foreach (INamedTypeSymbol t in PublicClasses(child))
                {
                    yield return t;
                }
            }
            else if (m is INamedTypeSymbol { TypeKind: TypeKind.Class, ContainingType: null } type)
            {
                yield return type;
            }
        }
    }

    /// <summary>Writes the slot names of this project's templated components into the assembly, for projects that reference it.</summary>
    private static void EmitSlotManifest(SourceProductionContext spc, Dictionary<string, ComponentRef> components)
    {
        var sb = new System.Text.StringBuilder("// <auto-generated>Slot names of this assembly's markup components, read by the markup compiler of projects that reference it.</auto-generated>\n");
        bool any = false;
        foreach (ComponentRef c in components.Values.Where(c => c.InSource && c.Slots is not null).OrderBy(c => c.Type.ToDisplayString(), StringComparer.Ordinal))
        {
            any = true;
            sb.Append("[assembly: global::OneUI.GeneratorSupport.ComponentSlots(").Append(ComponentCompiler.Lit(c.Type.ToDisplayString()));
            foreach (string slot in c.Slots!.OrderBy(x => x, StringComparer.Ordinal))
            {
                sb.Append(", ").Append(ComponentCompiler.Lit(slot));
            }

            sb.Append(")]\n");
        }

        foreach (ComponentRef c in components.Values.Where(c => c.InSource && c.ForwardTag is not null).OrderBy(c => c.Type.ToDisplayString(), StringComparer.Ordinal))
        {
            any = true;
            sb.Append("[assembly: global::OneUI.GeneratorSupport.ComponentForward(").Append(ComponentCompiler.Lit(c.Type.ToDisplayString())).Append(", ")
                .Append(ComponentCompiler.Lit(c.ForwardTag!)).Append(")]\n");
        }

        if (any)
        {
            spc.AddSource("OneUI.ComponentSlots.g.cs", SourceText.From(sb.ToString(), System.Text.Encoding.UTF8));
        }
    }

    /// <summary>The tag of the first element marked <c>forward-attrs</c>; whether it is a valid target is checked when the template is compiled.</summary>
    private static string? FindForwardTag(IEnumerable<TNode> nodes)
    {
        foreach (TNode n in nodes)
        {
            if (n is TElement el)
            {
                if (!el.IsComponent && el.Get("forward-attrs") is not null)
                {
                    return el.Tag;
                }

                if (FindForwardTag(el.Kids) is { } inner)
                {
                    return inner;
                }
            }
        }

        return null;
    }

    private static void CollectSlots(IEnumerable<TNode> nodes, HashSet<string> slots)
    {
        foreach (TNode n in nodes)
        {
            if (n is TElement el)
            {
                if (el.Tag == "slot")
                {
                    slots.Add(el.Get("name")?.Literal.Trim() ?? "default");
                }

                CollectSlots(el.Kids, slots);
            }
        }
    }

    private static IEnumerable<INamedTypeSymbol> AllClasses(INamespaceSymbol ns)
    {
        foreach (INamespaceOrTypeSymbol m in ns.GetMembers())
        {
            if (m is INamespaceSymbol child)
            {
                foreach (INamedTypeSymbol t in AllClasses(child))
                {
                    yield return t;
                }
            }
            else if (m is INamedTypeSymbol { TypeKind: TypeKind.Class } type && type.Locations.Any(l => l.IsInSource))
            {
                yield return type;

                // Nested classes are listed too, so a template whose class is nested gets OUI0003 instead of "no class".
                foreach (INamedTypeSymbol inner in NestedClasses(type))
                {
                    yield return inner;
                }
            }
        }
    }

    private static IEnumerable<INamedTypeSymbol> NestedClasses(INamedTypeSymbol outer)
    {
        foreach (INamedTypeSymbol n in outer.GetTypeMembers())
        {
            if (n.TypeKind == TypeKind.Class && n.Locations.Any(l => l.IsInSource))
            {
                yield return n;
                foreach (INamedTypeSymbol deeper in NestedClasses(n))
                {
                    yield return deeper;
                }
            }
        }
    }

    private static Location At(AdditionalText file, SourceText text, int start, int end)
    {
        start = Math.Max(0, Math.Min(start, text.Length));
        end = Math.Max(start, Math.Min(end, text.Length));
        var span = new TextSpan(start, end - start);
        return Location.Create(file.Path, span, text.Lines.GetLinePositionSpan(span));
    }

    private static void Compile(SourceProductionContext spc, Compilation compilation, Template t, List<INamedTypeSymbol> classes, Dictionary<string, ComponentRef> components, Dictionary<string, ProxyRef> proxies, bool hot)
    {
        List<INamedTypeSymbol> candidates = classes.Where(c => c.Name == t.Name).ToList();
        if (candidates.Count == 0)
        {
            spc.ReportDiagnostic(Diagnostic.Create(Diag.NoClass, At(t.File, t.Text, 0, 0), Path.GetFileName(t.File.Path), t.Name));
            return;
        }

        INamedTypeSymbol? cls = candidates.Count == 1 ? candidates[0] : null;
        if (cls is null)
        {
            List<INamedTypeSymbol> near = candidates.Where(c => c.Locations.Any(l => l.IsInSource && string.Equals(Path.GetDirectoryName(l.SourceTree?.FilePath ?? ""), t.Dir, StringComparison.OrdinalIgnoreCase))).ToList();
            cls = near.Count == 1 ? near[0] : null;
        }

        if (cls is null)
        {
            spc.ReportDiagnostic(Diagnostic.Create(Diag.AmbiguousClass, At(t.File, t.Text, 0, 0), Path.GetFileName(t.File.Path), t.Name));
            return;
        }

        Location clsLoc = cls.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None;
        string? classProblem = null;
        if (cls.IsGenericType)
        {
            classProblem = "is generic; markup components cannot be generic";
        }
        else if (cls.ContainingType is not null)
        {
            classProblem = "is nested; declare the component at namespace level";
        }
        else if (cls.IsStatic)
        {
            classProblem = "is static";
        }
        else if (!cls.DeclaringSyntaxReferences.All(r => r.GetSyntax() is Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax cd && cd.Modifiers.Any(m => m.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.PartialKeyword))))
        {
            classProblem = "must be 'partial' so the markup compiler can add the generated half";
        }
        else if (cls.BaseType is { SpecialType: not SpecialType.System_Object } bt && !ComponentCompiler.DerivesFromComponent(cls))
        {
            classProblem = "derives from '" + bt.ToDisplayString() + "'; a markup component derives from OneUI.Components.Component (leave the base off and it is added)";
        }

        if (classProblem is not null)
        {
            spc.ReportDiagnostic(Diagnostic.Create(Diag.BadClass, clsLoc, cls.Name, classProblem));
            return;
        }

        var state = new List<StateInfo>();
        bool stateOk = true;
        foreach (IPropertySymbol p in cls.GetMembers().OfType<IPropertySymbol>())
        {
            AttributeData? attr = p.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() is StateAttr or ParamAttr);
            if (attr is null)
            {
                continue;
            }

            Location pl = p.Locations.FirstOrDefault(l => l.IsInSource) ?? clsLoc;
            string? problem = null;
            if (!p.IsPartialDefinition)
            {
                problem = "Property '" + p.Name + "' must be declared 'partial' so change tracking can be generated: [State] public partial " + p.Type.ToDisplayString() + " " + p.Name + " { get; set; }";
            }
            else if (p.IsStatic)
            {
                problem = "Property '" + p.Name + "' is static; component state belongs to an instance";
            }
            else if (p.SetMethod is null || p.SetMethod.IsInitOnly || p.GetMethod is null)
            {
                problem = "Property '" + p.Name + "' needs both 'get' and 'set' (a setter can be private)";
            }
            else if (state.Count >= 63)
            {
                problem = "A component can have at most 63 state and parameter properties";
            }

            if (problem is not null)
            {
                spc.ReportDiagnostic(Diagnostic.Create(Diag.BadState, pl, problem));
                stateOk = false;
                continue;
            }

            state.Add(new StateInfo
            {
                Name = p.Name,
                Type = ComponentCompiler.TypeText(p.Type),
                Symbol = p.Type,
                Index = state.Count,
                IsParam = attr.AttributeClass!.ToDisplayString() == ParamAttr,
                Access = ComponentCompiler.AccessText(p.DeclaredAccessibility),
                GetAccess = p.GetMethod!.DeclaredAccessibility == p.DeclaredAccessibility ? null : ComponentCompiler.AccessText(p.GetMethod.DeclaredAccessibility),
                SetAccess = p.SetMethod!.DeclaredAccessibility == p.DeclaredAccessibility ? null : ComponentCompiler.AccessText(p.SetMethod.DeclaredAccessibility),
                Partial = true,
            });
        }

        var cc = new ComponentCompiler(compilation, cls, state, t.Text.ToString(), t.CssText?.ToString(), components) { Hot = hot, FilePath = t.File.Path, Proxies = proxies };
        string build = stateOk ? cc.EmitBuild() : "";
        string source = cc.EmitFile(build, stub: !stateOk, out int buildOffset);
        if (stateOk && !cc.HasErrors)
        {
            foreach (Region r in cc.Regions)
            {
                r.GenStart += buildOffset;
                r.GenEnd += buildOffset;
            }

            IEnumerable<INamedTypeSymbol> others = components.Values.Where(c => c.InSource).Select(c => c.Type).Where(c => !SymbolEqualityComparer.Default.Equals(c, cls));
            cc.Issues.AddRange(ComponentCompiler.CheckGenerated(compilation, source, cc.Regions, buildOffset, others));
        }

        if (hot && stateOk && !cc.HasErrors)
        {
            // The table is extra code written from the same expressions. If it does not compile for some reason of its own, the app still
            // builds, without it (a template change then restarts the app, as it did before).
            string withTable = cc.EmitFile(build, stub: false, out _, cc.EmitHotMembers());
            IEnumerable<INamedTypeSymbol> same = components.Values.Where(c => c.InSource).Select(c => c.Type).Where(c => !SymbolEqualityComparer.Default.Equals(c, cls));
            if (ComponentCompiler.CheckGenerated(compilation, withTable, new List<Region>(), 0, same).Count == 0)
            {
                source = withTable;
            }
        }

        foreach (Issue i in cc.Issues)
        {
            AdditionalText f = i.InCss && t.Css is not null ? t.Css : t.File;
            SourceText text = i.InCss && t.CssText is not null ? t.CssText : t.Text;
            spc.ReportDiagnostic(Diagnostic.Create(i.Descriptor, At(f, text, i.Start, i.End), i.Args));
        }

        if (cc.HasErrors && stateOk)
        {
            source = cc.EmitFile("", stub: true, out _);
        }

        string ns = cls.ContainingNamespace.IsGlobalNamespace ? "" : cls.ContainingNamespace.ToDisplayString() + ".";
        spc.AddSource(ns + cls.Name + ".oui.g.cs", SourceText.From(source, System.Text.Encoding.UTF8));
    }
}
