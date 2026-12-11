using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using OneUI.Generators.Css;
using OneUI.Generators.Template;

namespace OneUI.Generators;

/// <summary>A problem found while compiling one component, located in the template (<see cref="InCss"/> false) or its stylesheet.</summary>
internal sealed class Issue
{
    public Issue(DiagnosticDescriptor descriptor, int start, int end, bool inCss, params object[] args)
    {
        Descriptor = descriptor;
        Start = start;
        End = end;
        InCss = inCss;
        Args = args;
    }

    public DiagnosticDescriptor Descriptor { get; }

    public int Start { get; }

    public int End { get; }

    public bool InCss { get; }

    public object[] Args { get; }
}

/// <summary>What the generator knows about a state or parameter property.</summary>
internal sealed class StateInfo
{
    public string Name { get; set; } = "";

    public string Type { get; set; } = "";

    public int Index { get; set; }

    public bool IsParam { get; set; }

    public bool Required { get; set; }

    public string Access { get; set; } = "public";

    public string? GetAccess { get; set; }

    public string? SetAccess { get; set; }

    public bool Partial { get; set; }

    public ITypeSymbol Symbol { get; set; } = null!;
}

/// <summary>A component class the template can use as a tag.</summary>
internal sealed class ComponentRef
{
    public ComponentRef(INamedTypeSymbol type, HashSet<string>? slots, string? forwardTag = null)
    {
        Type = type;
        Slots = slots;
        ForwardTag = forwardTag;
    }

    /// <summary>The tag of the element the component's template marks with <c>forward-attrs</c>, or null when it has none (it then takes only its parameters).</summary>
    public string? ForwardTag { get; }

    public INamedTypeSymbol Type { get; }

    /// <summary>The slot names the component's template declares, or null for a hand-written component (any name allowed).</summary>
    public HashSet<string>? Slots { get; }

    /// <summary>The assemblies that declare a component of this name when more than one referenced assembly does and the project has none of its own; null otherwise.</summary>
    public List<string>? AmbiguousIn { get; set; }

    /// <summary>Whether the component is declared in the assembly being compiled (its generated half is not in the compilation yet).</summary>
    public bool InSource => Type.Locations.Any(l => l.IsInSource);
}

/// <summary>A span of generated code that came verbatim (with listed edits) from a binding expression, for mapping compiler errors back to the template.</summary>
internal sealed class Region
{
    public int GenStart { get; set; }

    public int GenEnd { get; set; }

    public int SrcStart { get; set; }

    public List<(int OrigStart, int OrigLen, int NewLen)> Edits { get; } = new List<(int, int, int)>();

    public int MapBack(int gen)
    {
        int offset = gen - GenStart;
        int shift = 0;
        foreach ((int origStart, int origLen, int newLen) in Edits)
        {
            int newStart = origStart + shift;
            if (offset < newStart)
            {
                return SrcStart + offset - shift;
            }

            if (offset < newStart + newLen)
            {
                return SrcStart + origStart;
            }

            shift += newLen - origLen;
        }

        return SrcStart + offset - shift;
    }
}

/// <summary>
/// Compiles one component: reads its template and stylesheet, checks every name against the class and the HTML and CSS tables, and
/// writes the C# partial class that creates the nodes and updates them in place.
/// </summary>
internal sealed partial class ComponentCompiler
{
    private const string Ns = "global::OneUI.Components";

    private readonly Compilation _compilation;
    private readonly string _className;
    private readonly INamedTypeSymbol _class;
    private readonly string _template;
    private readonly string? _css;
    private readonly Dictionary<string, ComponentRef> _components;
    private readonly List<StateInfo> _state;
    private readonly HashSet<string> _methods = new HashSet<string>();
    private readonly HashSet<string> _otherMembers = new HashSet<string>();
    private readonly Dictionary<string, StateInfo> _stateByName = new Dictionary<string, StateInfo>();
    private readonly StringBuilder _out = new StringBuilder();
    private readonly List<Region> _regions = new List<Region>();
    private int _counter;
    private string? _scopeAttr;
    private int _svgDepth;
    private bool _svgAttrs;
    private bool _forwardTarget;
    private bool _forwardSeen;
    private string? _forwardTag;
    private string? _forwardComponent;

    public ComponentCompiler(Compilation compilation, INamedTypeSymbol cls, List<StateInfo> state, string template, string? css, Dictionary<string, ComponentRef> components)
    {
        _compilation = compilation;
        _class = cls;
        _className = cls.Name;
        _state = state;
        _template = template;
        _css = css;
        _components = components;
        foreach (StateInfo s in state)
        {
            _stateByName[s.Name] = s;
        }

        for (INamedTypeSymbol? t = cls; t is not null && t.ToDisplayString() != "OneUI.Components.Component"; t = t.BaseType)
        {
            foreach (ISymbol m in t.GetMembers())
            {
                if (m is IMethodSymbol { MethodKind: MethodKind.Ordinary })
                {
                    _methods.Add(m.Name);
                }
                else if (m is IPropertySymbol or IFieldSymbol && !m.IsImplicitlyDeclared && !_stateByName.ContainsKey(m.Name)
                    && m is not IFieldSymbol { IsConst: true } && m is not IFieldSymbol { IsStatic: true, IsReadOnly: true })
                {
                    // A plain member may compute from state; bindings that read it re-check after any change.
                    _otherMembers.Add(m.Name);
                }
            }
        }
    }

    public List<Issue> Issues { get; } = new List<Issue>();

    /// <summary>Whether any issue is an error (warnings do not stop the component from being generated).</summary>
    public bool HasErrors => Issues.Any(i => i.Descriptor.DefaultSeverity == DiagnosticSeverity.Error);

    public List<Region> Regions => _regions;

    /// <summary>The scoped stylesheet text (empty when the component has none).</summary>
    public string ScopedCss { get; private set; } = "";

    /// <summary>The attribute that scopes the stylesheet to this component's elements, or null when it has none.</summary>
    public string? ScopeAttribute => _scopeAttr;

    private void Report(DiagnosticDescriptor d, int start, int end, params object[] args) => Issues.Add(new Issue(d, start, end, false, args));

    public static string ScopeId(INamedTypeSymbol cls)
    {
        // FNV-1a over the full type name: stable across builds and machines.
        uint h = 2166136261;
        foreach (char c in cls.ToDisplayString())
        {
            h = (h ^ c) * 16777619;
        }

        return h.ToString("x8");
    }

    /// <summary>
    /// Lines at the top of the template that start with '@' and a letter (<c>@using X</c>, <c>@inherits Y</c>) are directives of
    /// another template language; left alone they would be shown as page text, so they are an error. An '@' inside text is
    /// ordinary text and is not looked at.
    /// </summary>
    private void ReportLeadingDirectives()
    {
        int i = 0;
        while (true)
        {
            while (i < _template.Length && char.IsWhiteSpace(_template[i]))
            {
                i++;
            }

            if (i + 1 >= _template.Length || _template[i] != '@' || !char.IsLetter(_template[i + 1]))
            {
                return;
            }

            int end = i;
            while (end < _template.Length && _template[end] != '\n' && _template[end] != '\r')
            {
                end++;
            }

            Report(Diag.TemplateDirective, i, end, _template.Substring(i, end - i).TrimEnd());
            i = end;
        }
    }

    /// <summary>Parses and emits the Build method body; returns the C# for it (the whole <c>Build</c> member), and fills <see cref="Issues"/> and <see cref="Regions"/>.</summary>
    public string EmitBuild()
    {
        ReportLeadingDirectives();
        TemplateParser parsed = TemplateParser.Parse(_template);
        foreach (TemplateError e in parsed.Errors)
        {
            Report(Diag.TemplateSyntax, e.Start, e.End, e.Message);
        }

        if (_css is not null)
        {
            var cssIssues = new List<CssIssue>();
            _scopeAttr = "data-oui-" + ScopeId(_class);
            ScopedCss = CssProcessor.Process(_css, _scopeAttr, cssIssues);
            foreach (CssIssue ci in cssIssues)
            {
                Issues.Add(new Issue(ci.Descriptor, ci.Start, ci.End, true, ci.Args));
            }
        }

        _out.Clear();
        _regions.Clear();
        _out.Append("    /// <inheritdoc />\n");
        _out.Append("    protected override void Build(").Append(Ns).Append(".Scope __s0, int __p0, int __b0)\n    {\n");
        if (_scopeAttr is not null)
        {
            _out.Append("        __s0.Context.AddStyleSheet(").Append(Lit(_scopeAttr)).Append(", __Css());\n");
        }

        var vars = new Dictionary<string, string>();
        EmitChildren(parsed.Roots, "__s0", "__p0", "__b0", nested: false, vars, 2);
        _out.Append("    }\n");
        return _out.ToString();
    }

    internal static string Lit(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '\0': sb.Append("\\0"); break;
                default:
                    if (c < ' ' || (c >= '\ud800' && c <= '\udfff') || c == '\u2028' || c == '\u2029')
                    {
                        sb.Append("\\u").Append(((int)c).ToString("x4"));
                    }
                    else
                    {
                        sb.Append(c);
                    }

                    break;
            }
        }

        return sb.Append('"').ToString();
    }

    private string Next(string prefix) => "__" + prefix + (++_counter).ToString();

    private void Line(int indent, string text) => _out.Append(' ', indent * 4).Append(text).Append('\n');

    private static string DepsLit(ulong deps) => deps == 0 ? "0" : deps == ulong.MaxValue ? Ns + ".Scope.AllDeps" : "0x" + deps.ToString("X") + "UL";

    // ---------------------------------------------------------------- expressions

    private sealed class Expr
    {
        public string Text = "default";
        public ulong Deps;
        public bool Failed;
        public readonly List<(int OrigStart, int OrigLen, string New)> Edits = new List<(int, int, string)>();
        public int SrcStart;
        public string Source = "";
    }

    /// <summary>Parses a binding expression, finds which state and list-row values it reads, and rewrites row variables to read the row.</summary>
    private Expr Analyze(string src, int srcStart, Dictionary<string, string> vars, params string[] lambdaParams)
    {
        var info = new Expr { SrcStart = srcStart, Source = src };
        ExpressionSyntax node = SyntaxFactory.ParseExpression(src);
        bool bad = false;
        foreach (Diagnostic d in node.GetDiagnostics())
        {
            if (d.Severity == DiagnosticSeverity.Error)
            {
                Report(Diag.ExpressionSyntax, srcStart + d.Location.SourceSpan.Start, srcStart + Math.Max(d.Location.SourceSpan.End, d.Location.SourceSpan.Start + 1), d.GetMessage());
                bad = true;
            }
        }

        if (bad)
        {
            info.Failed = true;
            return info;
        }

        var declared = new HashSet<string>(lambdaParams);
        foreach (SyntaxNode n in node.DescendantNodesAndSelf())
        {
            switch (n)
            {
                case ParameterSyntax p:
                    declared.Add(p.Identifier.ValueText);
                    break;
                case SingleVariableDesignationSyntax v:
                    declared.Add(v.Identifier.ValueText);
                    break;
            }
        }

        // A lambda passed as a whole (a callback parameter) is not run by the binding, so it reads nothing now.
        if (node is LambdaExpressionSyntax)
        {
            info.Text = ApplyEdits(src, node, vars, declared, info, collectDeps: false);
            return info;
        }

        info.Text = ApplyEdits(src, node, vars, declared, info, collectDeps: true);
        return info;
    }

    private string ApplyEdits(string src, ExpressionSyntax node, Dictionary<string, string> vars, HashSet<string> declared, Expr info, bool collectDeps)
    {
        foreach (IdentifierNameSyntax id in node.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            string name = id.Identifier.ValueText;
            if (declared.Contains(name) || IsMemberName(id))
            {
                continue;
            }

            if (vars.TryGetValue(name, out string? rep))
            {
                info.Edits.Add((id.SpanStart, id.Span.Length, rep));
                if (collectDeps)
                {
                    info.Deps |= Scope_ItemDeps;
                }

                continue;
            }

            if (!collectDeps)
            {
                continue;
            }

            if (_stateByName.TryGetValue(name, out StateInfo? st))
            {
                info.Deps |= 1UL << st.Index;
            }
            else if (_otherMembers.Contains(name) || (_methods.Contains(name) && id.Parent is InvocationExpressionSyntax inv && inv.Expression == id))
            {
                info.Deps = ulong.MaxValue;
            }
        }

        info.Edits.Sort((a, b) => a.OrigStart.CompareTo(b.OrigStart));
        var sb = new StringBuilder();
        int pos = 0;
        foreach ((int s, int len, string repl) in info.Edits)
        {
            sb.Append(src, pos, s - pos).Append(repl);
            pos = s + len;
        }

        sb.Append(src, pos, src.Length - pos);
        return sb.ToString();
    }

    private const ulong Scope_ItemDeps = 1UL << 63;

    private static bool IsMemberName(IdentifierNameSyntax id)
    {
        switch (id.Parent)
        {
            case MemberAccessExpressionSyntax m when m.Name == id:
                return !(m.Expression is ThisExpressionSyntax);
            case MemberBindingExpressionSyntax:
            case NameColonSyntax:
            case NameEqualsSyntax:
            case QualifiedNameSyntax q when q.Right == id:
                return true;
            case AssignmentExpressionSyntax a when a.Left == id && a.Parent is InitializerExpressionSyntax:
                return true;
        }

        return false;
    }

    /// <summary>Writes <c>(expr)</c> into the output and records where, so compiler errors inside it map back to the template.</summary>
    private void WriteExpr(Expr e)
    {
        _out.Append('(');
        var r = new Region { GenStart = _out.Length, SrcStart = e.SrcStart };
        foreach ((int s, int len, string repl) in e.Edits)
        {
            r.Edits.Add((s, len, repl.Length));
        }

        _out.Append(e.Text);
        r.GenEnd = _out.Length;
        _regions.Add(r);
        _out.Append(')');
    }

    private sealed class Captured
    {
        public string Code = "";
        public List<Region> Regions = new List<Region>();
        public ulong Deps;
    }

    /// <summary>Runs a writer and returns what it wrote instead of keeping it, so its dependency mask can be written before it.</summary>
    private Captured Capture(Func<ulong> body)
    {
        int mark = _out.Length;
        int rmark = _regions.Count;
        ulong deps = body();
        var c = new Captured { Code = _out.ToString(mark, _out.Length - mark), Deps = deps };
        _out.Length = mark;
        c.Regions = _regions.GetRange(rmark, _regions.Count - rmark);
        _regions.RemoveRange(rmark, _regions.Count - rmark);
        foreach (Region r in c.Regions)
        {
            r.GenStart -= mark;
            r.GenEnd -= mark;
        }

        return c;
    }

    private void Append(Captured c)
    {
        int at = _out.Length;
        _out.Append(c.Code);
        foreach (Region r in c.Regions)
        {
            r.GenStart += at;
            r.GenEnd += at;
            _regions.Add(r);
        }
    }

    /// <summary>Appends text and, for each expression part, its code, joined as a string concatenation; returns the combined dependency mask.</summary>
    private ulong WriteInterpolated(List<Part> parts, Dictionary<string, string> vars)
    {
        ulong deps = 0;
        _out.Append("string.Concat(");
        bool first = true;
        foreach (Part p in parts)
        {
            if (!first)
            {
                _out.Append(", ");
            }

            first = false;
            if (p.IsExpr)
            {
                Expr e = Analyze(p.Text, p.Start, vars);
                HotValue(e);
                deps |= e.Deps;
                _out.Append("global::OneUI.GeneratorSupport.Fmt.S(");
                WriteExpr(e);
                _out.Append(')');
            }
            else
            {
                _out.Append(Lit(p.Text));
            }
        }

        if (parts.Count == 1)
        {
            _out.Append(", \"\"");
        }

        _out.Append(')');
        return deps;
    }
}
