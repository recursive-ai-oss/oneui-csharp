using System.Linq;
using Microsoft.CodeAnalysis;
using OneUI.Components;
using OneUI.GeneratorSupport;
using OneUI.Generators;
using OneUI.Generators.Css;
using OneUI.Generators.Template;

namespace OneUI.HotReload;

/// <summary>Builds a block of nodes into a scope; the unit the interpreter assembles a template from.</summary>
internal delegate void HotBlock(Scope scope, int parent, int before, object?[] rows);

internal delegate void HotAttr(Scope scope, int node, object?[] rows);

/// <summary>The components a rebuild may take back: the ones the old template mounted, so their state survives.</summary>
internal sealed class HotChildren
{
    private readonly List<Component> _pool = [];

    public void Offer(IEnumerable<Component> components) => _pool.AddRange(components);

    public Component? Take(Type type)
    {
        int at = _pool.FindIndex(c => c.GetType() == type);
        if (at < 0)
        {
            return null;
        }

        Component c = _pool[at];
        _pool.RemoveAt(at);
        return c;
    }
}

/// <summary>Something the interpreter found wrong with a template: a compiler diagnostic, or a need the running build cannot meet.</summary>
internal sealed class Problem
{
    public DiagnosticDescriptor? Descriptor { get; init; }

    public object[] Args { get; init; } = [];

    public int Start { get; init; }

    public int End { get; init; }

    /// <summary>For a need the running build cannot meet: what the template asks for that the build does not have.</summary>
    public string? Needs { get; init; }
}

/// <summary>
/// Turns a template's text into a <see cref="HotBlock"/> that does what the markup compiler's generated code would, using the
/// expressions, handlers and components the running build listed in its <see cref="HotTable"/>. It makes the checks the compiler makes
/// on a template that need no knowledge of the component's class, with the compiler's own diagnostics; anything that does need the
/// class (a member, a method, a component type the build did not use) is reported as a need for a rebuild.
/// </summary>
internal sealed class TemplateInterpreter
{
    private sealed record Ctx(string Key)
    {
        public static readonly Ctx Empty = new("");

        public Ctx Push(string item, string? index) => new((Key.Length == 0 ? "" : Key + ";") + item + "|" + (index ?? ""));
    }

    private readonly HotTable _table;
    private readonly Component _owner;
    private readonly HotChildren _children;
    private readonly string _template;
    private readonly string _file;
    private int _svgDepth;
    private bool _svgAttrs;
    private bool _forwardTarget;
    private bool _forwardSeen;
    private string? _forwardTag;
    private string? _forwardComponent;

    public TemplateInterpreter(HotTable table, Component owner, HotChildren children, string template, string file)
    {
        _table = table;
        _owner = owner;
        _children = children;
        _template = template;
        _file = file;
        Lines = new LineMap(template);
    }

    public List<Problem> Problems { get; } = [];

    public LineMap Lines { get; }

    public HotBlock? Compile()
    {
        TemplateParser parsed = TemplateParser.Parse(_template);
        foreach (TemplateError e in parsed.Errors)
        {
            Report(Diag.TemplateSyntax, e.Start, e.End, e.Message);
        }

        if (Problems.Count > 0)
        {
            return null;
        }

        HotBlock block = Seq(Children(parsed.Roots, Ctx.Empty, nested: false));
        return Problems.Count > 0 ? null : block;
    }

    private void Report(DiagnosticDescriptor d, int start, int end, params object[] args) => Problems.Add(new Problem { Descriptor = d, Start = start, End = end, Args = args });

    // A CSS warning does not reject a reload; the next build reports it.
    private void ReportError(CssIssue issue)
    {
        if (issue.Descriptor.DefaultSeverity == DiagnosticSeverity.Error)
        {
            Report(issue.Descriptor, issue.Start, issue.End, issue.Args);
        }
    }

    private void Need(string what, int start, int end) => Problems.Add(new Problem { Needs = what, Start = start, End = end });

    private static HotBlock Seq(List<HotBlock> steps) => (s, p, b, rows) =>
    {
        foreach (HotBlock step in steps)
        {
            step(s, p, b, rows);
        }
    };

    private static bool IsBlank(TNode n) => n is TText t && t.Parts.All(p => !p.IsExpr && p.Text.Length == 0);

    // ---------------------------------------------------------------- expressions

    private (Func<object?[], object?> Get, ulong Deps)? Value(Ctx ctx, Part part)
    {
        if (_table.TryValue(ctx.Key, part.Text, out HotTable.Slotted<Func<object?[], object?>> e))
        {
            return (e.Run, e.Deps);
        }

        Need("the expression '{" + part.Text + "}' (no such expression in the running build)", part.Start, part.Start + part.Text.Length);
        return null;
    }

    private (Func<object?[], bool> Get, ulong Deps)? Flag(Ctx ctx, Part part)
    {
        if (_table.TryFlag(ctx.Key, part.Text, out HotTable.Slotted<Func<object?[], bool>> e))
        {
            return (e.Run, e.Deps);
        }

        Need("the condition '{" + part.Text + "}' (no such condition in the running build)", part.Start, part.Start + part.Text.Length);
        return null;
    }

    private (Func<object?[], string> Get, ulong Deps)? Interpolated(List<Part> parts, Ctx ctx)
    {
        var pieces = new List<Func<object?[], string>>();
        ulong deps = 0;
        bool ok = true;
        foreach (Part p in parts)
        {
            if (!p.IsExpr)
            {
                string lit = p.Text;
                pieces.Add(_ => lit);
                continue;
            }

            (Func<object?[], object?> Get, ulong Deps)? v = Value(ctx, p);
            if (v is null)
            {
                ok = false;
                continue;
            }

            deps |= v.Value.Deps;
            Func<object?[], object?> get = v.Value.Get;
            pieces.Add(rows => Fmt.S(get(rows)));
        }

        if (!ok)
        {
            return null;
        }

        return (rows =>
        {
            var sb = new System.Text.StringBuilder();
            foreach (Func<object?[], string> piece in pieces)
            {
                sb.Append(piece(rows));
            }

            return sb.ToString();
        }, deps);
    }

    // ---------------------------------------------------------------- nodes

    private List<HotBlock> Children(List<TNode> kids, Ctx ctx, bool nested)
    {
        var steps = new List<HotBlock>();
        var consumed = new HashSet<TNode>();
        for (int i = 0; i < kids.Count; i++)
        {
            TNode n = kids[i];
            if (consumed.Contains(n))
            {
                continue;
            }

            bool last = nested && kids.Skip(i + 1).All(k => consumed.Contains(k) || IsBlank(k));
            HotBlock? step = n switch
            {
                TText t => Text(t, ctx),
                TElement { Tag: "template" } => Template(kids, i, consumed, last, ctx),
                TElement { Tag: "slot" } el => Slot(el, ctx),
                TElement { IsComponent: true } el => ChildComponent(el, ctx),
                TElement el => Element(el, ctx),
                _ => null,
            };
            if (step is not null)
            {
                steps.Add(step);
            }
        }

        return steps;
    }

    private HotBlock? Text(TText t, Ctx ctx)
    {
        if (t.Parts.All(p => !p.IsExpr))
        {
            string text = string.Concat(t.Parts.Select(p => p.Text));
            return (s, p, b, rows) => s.Insert(p, s.Text(text), b);
        }

        (Func<object?[], string> Get, ulong Deps)? v = Interpolated(t.Parts, ctx);
        if (v is null)
        {
            return null;
        }

        (Func<object?[], string> get, ulong deps) = v.Value;
        return (s, p, b, rows) => s.Insert(p, s.Text(deps, () => get(rows)), b);
    }

    private HotBlock? Element(TElement el, Ctx ctx)
    {
        string tag = el.Tag;
        bool svg = tag == "svg" || _svgDepth > 0;
        if (svg)
        {
            if (SvgSupport.TryUnsupported(tag, out string svgReason))
            {
                Report(Diag.UnsupportedElement, el.Start, el.Start + 1 + tag.Length, tag, svgReason);
                return null;
            }

            if (!SvgSupport.IsKnownElement(tag))
            {
                Report(Diag.UnsupportedElement, el.Start, el.Start + 1 + tag.Length, tag, "only SVG elements may appear inside <svg> (" + SvgSupport.ElementList + ")");
                return null;
            }
        }
        else
        {
            if (HtmlSupport.TryUnsupported(tag, out string reason))
            {
                Report(Diag.UnsupportedElement, el.Start, el.Start + 1 + tag.Length, tag, reason);
                return null;
            }

            if (HtmlSupport.LooksLikeCustomElement(tag))
            {
                // Custom elements may have typed proxies the running build was compiled against, so a change here is applied by a rebuild.
                Need("the custom element '<" + tag + ">' (custom elements are applied by a rebuild)", el.Start, el.Start + 1 + tag.Length);
                return null;
            }

            if (tag.Any(char.IsUpper) || !HtmlSupport.IsKnownElement(tag))
            {
                Report(Diag.UnknownElement, el.Start, el.Start + 1 + tag.Length, tag);
                return null;
            }
        }

        var attrs = new List<HotAttr>();
        _svgAttrs = svg;
        bool forwardTarget = !svg && el.Get("forward-attrs") is { HasValue: false };
        if (forwardTarget && !_forwardSeen)
        {
            _forwardSeen = true;
        }
        else if (el.Get("forward-attrs") is { } fa)
        {
            Need("'forward-attrs' on '<" + tag + ">' (a marker is checked and applied by a rebuild)", fa.NameStart, fa.NameStart + fa.Name.Length);
            forwardTarget = false;
        }

        _forwardTarget = forwardTarget;
        foreach (Attr a in el.Attrs)
        {
            HotAttr? step = Attribute(el, a, ctx);
            if (step is not null)
            {
                attrs.Add(step);
            }
        }

        _forwardTarget = false;
        _svgAttrs = false;
        if (svg)
        {
            _svgDepth++;
        }

        HotBlock kids = Seq(Children(el.Kids, ctx, nested: true));
        if (svg)
        {
            _svgDepth--;
        }

        string? scope = _table.ScopeAttribute;
        (int line, int col) = Lines.Locate(el.Start);
        string file = _file;
        return (s, p, b, rows) =>
        {
            int n = svg ? s.SvgElement(tag, scope) : s.Element(tag, scope);
            s.Source(n, file, line, col);
            foreach (HotAttr a in attrs)
            {
                a(s, n, rows);
            }

            if (forwardTarget)
            {
                s.Forward(n);
            }

            kids(s, n, 0, rows);
            s.Insert(p, n, b);
        };
    }

    private HotAttr? Attribute(TElement el, Attr a, Ctx ctx)
    {
        if (a.Prefix is null && a.Name == "forward-attrs")
        {
            return null;
        }

        if (a.Prefix is null && a.Name == "ref")
        {
            return Ref(a, ctx);
        }

        int nameEnd = a.NameStart + a.Name.Length;
        switch (a.Prefix)
        {
            case "on":
                return Listener(a, ctx);
            case "bind":
                return Bind(el, a, ctx);
            case "class":
                {
                    if (!a.HasValue || !a.IsPureExpr)
                    {
                        Report(Diag.ControlAttribute, a.NameStart, nameEnd, "'" + a.Name + "' needs a condition in braces: " + a.Name + "=\"{IsActive}\"");
                        return null;
                    }

                    (Func<object?[], bool> Get, ulong Deps)? f = Flag(ctx, a.Parts[0]);
                    if (f is null)
                    {
                        return null;
                    }

                    string cls = a.Local;
                    (Func<object?[], bool> get, ulong deps) = f.Value;
                    return (s, n, rows) => s.ClassIf(n, cls, deps, () => get(rows));
                }

            case "style":
                return StyleDirective(a, ctx);
            case null:
                break;
            default:
                Report(Diag.UnknownDirective, a.NameStart, a.NameStart + a.Colon, a.Prefix);
                return null;
        }

        string name = _svgAttrs ? a.Name : a.Name.ToLowerInvariant();
        if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase) && HtmlSupport.Events.ContainsKey(name.Substring(2).ToLowerInvariant()))
        {
            Report(Diag.InlineEventAttribute, a.NameStart, nameEnd, a.Name, name.Substring(2).ToLowerInvariant());
            return null;
        }

        if (!(_svgAttrs ? SvgSupport.IsKnownAttribute(el.Tag, name) : HtmlSupport.IsKnownAttribute(el.Tag, name)))
        {
            if (_forwardTag is not null)
            {
                Report(Diag.ForwardedAttribute, a.NameStart, nameEnd, _forwardComponent!, a.Name, _forwardTag, "has no attribute of that name; check the spelling, or use a data-* or aria-* attribute");
                return null;
            }

            Report(Diag.UnknownAttribute, a.NameStart, nameEnd, el.Tag, a.Name);
            return null;
        }

        if (name == "class" && !_svgAttrs && (_forwardTarget || _forwardTag is not null))
        {
            return ClassList(a, ctx);
        }

        if (name == "style")
        {
            if (a.HasExpr)
            {
                Report(Diag.DynamicStyle, a.NameStart, a.End);
                return null;
            }

            var issues = new List<CssIssue>();
            List<KeyValuePair<string, string>> declarations = CssProcessor.ParseInline(a.Literal, a.ValueStart, issues);
            foreach (CssIssue ci in issues)
            {
                ReportError(ci);
            }

            bool fixedStyle = _forwardTag is not null;
            return (s, n, rows) =>
            {
                foreach (KeyValuePair<string, string> d in declarations)
                {
                    if (fixedStyle)
                    {
                        s.StyleFixed(n, d.Key, d.Value);
                    }
                    else
                    {
                        s.Context.SetStyle(n, d.Key, d.Value);
                    }
                }
            };
        }

        if (_svgAttrs && name == "xmlns")
        {
            return null;
        }

        if (!a.HasValue)
        {
            return (s, n, rows) => s.Attr(n, name, "");
        }

        if (!a.HasExpr)
        {
            string literal = a.Literal;
            return (s, n, rows) => s.Attr(n, name, literal);
        }

        if (HtmlSupport.BooleanAttributes.Contains(name))
        {
            if (!a.IsPureExpr)
            {
                Report(Diag.ControlAttribute, a.NameStart, a.End, "Boolean attribute '" + name + "' takes a single condition: " + name + "=\"{IsOn}\"");
                return null;
            }

            (Func<object?[], bool> Get, ulong Deps)? f = Flag(ctx, a.Parts[0]);
            if (f is null)
            {
                return null;
            }

            (Func<object?[], bool> get, ulong deps) = f.Value;
            return (s, n, rows) => s.BoolAttr(n, name, deps, () => get(rows));
        }

        if (a.IsPureExpr)
        {
            (Func<object?[], object?> Get, ulong Deps)? v = Value(ctx, a.Parts[0]);
            if (v is null)
            {
                return null;
            }

            (Func<object?[], object?> get, ulong deps) = v.Value;
            return (s, n, rows) => s.Attr(n, name, deps, () => Fmt.N(get(rows)));
        }

        (Func<object?[], string> Get, ulong Deps)? text = Interpolated(a.Parts, ctx);
        if (text is null)
        {
            return null;
        }

        (Func<object?[], string> tget, ulong tdeps) = text.Value;
        return (s, n, rows) => s.Attr(n, name, tdeps, () => tget(rows));
    }

    private HotAttr? Ref(Attr a, Ctx ctx)
    {
        if (!a.HasValue || !a.IsPureExpr)
        {
            Report(Diag.RefAttribute, a.NameStart, a.End, "'ref' needs a member of type ElementRef in braces: ref=\"{Search}\"");
            return null;
        }

        (Func<object?[], object?> Get, ulong Deps)? v = Value(ctx, a.Parts[0]);
        if (v is null)
        {
            return null;
        }

        Func<object?[], object?> get = v.Value.Get;
        return (s, n, rows) => s.Ref((ElementRef)get(rows)!, n);
    }

    /// <summary>The <c>class</c> attribute of an element that takes classes from a parent or passes them on, kept as a list of classes (see <c>Scope.ClassList</c>).</summary>
    private HotAttr? ClassList(Attr a, Ctx ctx)
    {
        if (!a.HasValue)
        {
            return null;
        }

        if (!a.HasExpr)
        {
            string literal = a.Literal;
            return (s, n, rows) => s.ClassTokens(n, literal);
        }

        (Func<object?[], string> Get, ulong Deps)? text = Interpolated(a.Parts, ctx);
        if (text is null)
        {
            return null;
        }

        (Func<object?[], string> tget, ulong tdeps) = text.Value;
        return (s, n, rows) => s.ClassList(n, tdeps, () => tget(rows));
    }

    private HotAttr? StyleDirective(Attr a, Ctx ctx)
    {
        string prop = a.Local.ToLowerInvariant();
        var issues = new List<CssIssue>();
        CssSupport.CheckDeclaration(prop, a.HasExpr ? "var(--bound)" : a.Literal, a.NameStart + a.Colon + 1, a.ValueStart, issues);
        foreach (CssIssue ci in issues)
        {
            ReportError(ci);
        }

        if (CssIssue.AnyError(issues, 0))
        {
            return null;
        }

        if (!a.HasValue)
        {
            Report(Diag.ControlAttribute, a.NameStart, a.NameStart + a.Name.Length, "'" + a.Name + "' needs a value: " + a.Name + "=\"{expr}\"");
            return null;
        }

        if (!a.HasExpr)
        {
            string literal = a.Literal;
            if (_forwardTag is not null)
            {
                return (s, n, rows) => s.StyleFixed(n, prop, literal);
            }

            return (s, n, rows) => s.Context.SetStyle(n, prop, literal);
        }

        if (a.IsPureExpr)
        {
            (Func<object?[], object?> Get, ulong Deps)? v = Value(ctx, a.Parts[0]);
            if (v is null)
            {
                return null;
            }

            (Func<object?[], object?> get, ulong deps) = v.Value;
            return (s, n, rows) => s.Style(n, prop, deps, () => Fmt.N(get(rows)));
        }

        (Func<object?[], string> Get, ulong Deps)? text = Interpolated(a.Parts, ctx);
        if (text is null)
        {
            return null;
        }

        (Func<object?[], string> tget, ulong tdeps) = text.Value;
        return (s, n, rows) => s.Style(n, prop, tdeps, () => tget(rows));
    }

    private HotAttr? Listener(Attr a, Ctx ctx)
    {
        string type = a.Local;
        if (!HtmlSupport.Events.ContainsKey(type))
        {
            Report(Diag.UnknownEvent, a.NameStart + a.Colon + 1, a.NameStart + a.Name.Length, type, string.Join(", ", HtmlSupport.Events.Keys.OrderBy(k => k, StringComparer.Ordinal)));
            return null;
        }

        if (!a.HasValue)
        {
            Report(Diag.ControlAttribute, a.NameStart, a.NameStart + a.Name.Length, "'" + a.Name + "' needs a handler: " + a.Name + "=\"OnClick\"");
            return null;
        }

        string key;
        int start;
        if (a.IsPureExpr)
        {
            key = "s:" + a.Parts[0].Text;
            start = a.Parts[0].Start;
        }
        else if (a.HasExpr)
        {
            Report(Diag.ControlAttribute, a.NameStart, a.End, "An event handler is a method name or one expression in braces, not both");
            return null;
        }
        else
        {
            key = "m:" + a.Literal.Trim();
            start = a.ValueStart;
        }

        if (!_table.TryHandler(ctx.Key, type, key, out Action<object?[], DomEvent>? run) || run is null)
        {
            Need("the handler '" + key[2..] + "' for '" + type + "' (no such handler in the running build)", start, start + Math.Max(key.Length - 2, 1));
            return null;
        }

        return (s, n, rows) => s.ListenRaw(n, type, e => run(rows, e));
    }

    private HotAttr? Bind(TElement el, Attr a, Ctx ctx)
    {
        string prop = a.Local;
        int nameEnd = a.NameStart + a.Name.Length;
        if (prop != "value" && prop != "checked")
        {
            Report(Diag.BindUnsupported, a.NameStart, nameEnd, prop, el.Tag, "only 'bind:value' and 'bind:checked' exist");
            return null;
        }

        if (el.IsComponent)
        {
            Report(Diag.BindUnsupported, a.NameStart, nameEnd, prop, el.Tag, "bind: works on form controls; pass a parameter and a callback to a component");
            return null;
        }

        if (prop == "value" && !HtmlSupport.SupportsValueBinding(el.Tag))
        {
            Report(Diag.BindUnsupported, a.NameStart, nameEnd, prop, el.Tag, "use it on <input>, <textarea> or <select>");
            return null;
        }

        if (prop == "checked")
        {
            string? type = el.Get("type")?.Literal;
            if (el.Tag != "input" || (type is null && _forwardTag is null) || (type is not null && type != "checkbox" && type != "radio"))
            {
                Report(Diag.BindUnsupported, a.NameStart, nameEnd, prop, el.Tag, "use it on <input type=\"checkbox\"> or <input type=\"radio\">");
                return null;
            }
        }

        if (!a.HasValue || (a.HasExpr && !a.IsPureExpr))
        {
            Report(Diag.ControlAttribute, a.NameStart, a.End, "'" + a.Name + "' needs a property to bind: " + a.Name + "=\"Name\"");
            return null;
        }

        string src = a.IsPureExpr ? a.Parts[0].Text : a.Literal;
        int srcStart = a.IsPureExpr ? a.Parts[0].Start : a.ValueStart;
        var part = new Part(true, src, srcStart);
        if (prop == "value")
        {
            (Func<object?[], object?> Get, ulong Deps)? g = Value(ctx, part);
            if (g is null)
            {
                return null;
            }

            if (!_table.TrySetString(ctx.Key, src, out Action<object?[], string>? set) || set is null)
            {
                Need("the binding target '" + src + "' (no such target in the running build)", srcStart, srcStart + src.Length);
                return null;
            }

            (Func<object?[], object?> get, ulong deps) = g.Value;
            return (s, n, rows) => s.BindValue(n, deps, () => Fmt.S(get(rows)), v => set(rows, v));
        }

        (Func<object?[], bool> Get, ulong Deps)? f = Flag(ctx, part);
        if (f is null)
        {
            return null;
        }

        if (!_table.TrySetBool(ctx.Key, src, out Action<object?[], bool>? setb) || setb is null)
        {
            Need("the binding target '" + src + "' (no such target in the running build)", srcStart, srcStart + src.Length);
            return null;
        }

        (Func<object?[], bool> getb, ulong depsb) = f.Value;
        return (s, n, rows) => s.BindChecked(n, depsb, () => getb(rows), v => setb(rows, v));
    }

    // ---------------------------------------------------------------- control flow

    private HotBlock? Template(List<TNode> kids, int i, HashSet<TNode> consumed, bool last, Ctx ctx)
    {
        var el = (TElement)kids[i];
        Attr? ifAttr = el.Get("if");
        Attr? each = el.Get("each");
        if (ifAttr is not null)
        {
            var chain = new List<TElement> { el };
            for (int j = i + 1; j < kids.Count; j++)
            {
                if (kids[j] is TElement { Tag: "template" } nx && (nx.Get("else-if") is not null || nx.Get("else") is not null))
                {
                    chain.Add(nx);
                    consumed.Add(nx);
                    if (nx.Get("else") is not null)
                    {
                        break;
                    }
                }
                else
                {
                    break;
                }
            }

            return If(chain, last, ctx);
        }

        if (each is not null)
        {
            return Each(el, each, last, ctx);
        }

        Attr? stray = el.Get("else-if") ?? el.Get("else");
        if (stray is not null)
        {
            Report(Diag.ElseWithoutIf, stray.NameStart, stray.NameStart + stray.Name.Length, stray.Name);
            return null;
        }

        if (el.Get("slot") is not null)
        {
            Report(Diag.ControlAttribute, el.Start, el.Start + 9, "'<template slot=...>' is only valid directly inside a component tag, to name the slot its content fills");
            return null;
        }

        Report(Diag.ControlAttribute, el.Start, el.Start + 9, "'<template>' needs one of if=\"{...}\", else-if=\"{...}\", else, each=\"{...}\" or slot=\"name\"");
        return null;
    }

    private HotBlock? If(List<TElement> chain, bool last, Ctx ctx)
    {
        var conds = new List<Func<object?[], bool>?>();
        ulong deps = 0;
        bool ok = true;
        foreach (TElement br in chain)
        {
            string attrName = br.Get("if") is not null ? "if" : br.Get("else-if") is not null ? "else-if" : "else";
            Attr? ca = br.Get(attrName);
            if (attrName == "else")
            {
                conds.Add(null);
                break;
            }

            if (ca is null || !ca.HasValue || !ca.IsPureExpr)
            {
                Report(Diag.ControlAttribute, ca?.NameStart ?? br.Start, ca?.End ?? br.End, "'" + attrName + "' needs a condition in braces: " + attrName + "=\"{IsReady}\"");
                ok = false;
                continue;
            }

            (Func<object?[], bool> Get, ulong Deps)? f = Flag(ctx, ca.Parts[0]);
            if (f is null)
            {
                ok = false;
                continue;
            }

            deps |= f.Value.Deps;
            conds.Add(f.Value.Get);
        }

        var branches = new List<HotBlock>();
        foreach (TElement br in chain)
        {
            branches.Add(Seq(Children(br.Kids, ctx, nested: false)));
        }

        if (!ok)
        {
            return null;
        }

        return (s, p, b, rows) =>
        {
            int at = Anchor(s, p, b, last);
            var blocks = new BlockBuilder[branches.Count];
            for (int k = 0; k < blocks.Length; k++)
            {
                HotBlock bl = branches[k];
                blocks[k] = (bs, bp, bb) => bl(bs, bp, bb, rows);
            }

            s.If(
                p,
                at,
                deps,
                () =>
                {
                    for (int k = 0; k < conds.Count; k++)
                    {
                        if (conds[k] is null || conds[k]!(rows))
                        {
                            return k;
                        }
                    }

                    return -1;
                },
                blocks);
        };
    }

    private static int Anchor(Scope s, int parent, int before, bool last)
    {
        if (last)
        {
            return before;
        }

        int a = s.Text("");
        s.Insert(parent, a, before);
        return a;
    }

    private HotBlock? Each(TElement el, Attr each, bool last, Ctx ctx)
    {
        string itemName = el.Get("item")?.Literal.Trim() ?? "";
        string? indexName = el.Get("index")?.Literal.Trim();
        Attr? keyAttr = el.Get("key");
        if (!each.HasValue || !each.IsPureExpr)
        {
            Report(Diag.EachSyntax, each.NameStart, each.End, "'each' needs the sequence in braces");
            return null;
        }

        if (itemName.Length == 0)
        {
            Report(Diag.EachSyntax, el.Start, el.Start + 9, "'each' needs an 'item' name for the current element");
            return null;
        }

        if (keyAttr is null || !keyAttr.HasValue || !keyAttr.IsPureExpr)
        {
            Report(Diag.EachSyntax, el.Start, el.Start + 9, "Keyed lists need a key: 'key=\"{item.Id}\"' keeps each row's nodes when the list changes");
            return null;
        }

        Part itemsPart = each.Parts[0];
        if (!_table.TryEach(ctx.Key, itemsPart.Text, out (ulong Deps, EachBridge Bridge) items))
        {
            Need("the list '{" + itemsPart.Text + "}' (no such list in the running build)", itemsPart.Start, itemsPart.Start + itemsPart.Text.Length);
            return null;
        }

        Ctx inner = ctx.Push(itemName, indexName is { Length: > 0 } ? indexName : null);
        Part keyPart = keyAttr.Parts[0];
        if (!_table.TryKey(inner.Key, keyPart.Text, out Func<object?[], object?>? key) || key is null)
        {
            Need("the key '{" + keyPart.Text + "}' (no such key in the running build)", keyPart.Start, keyPart.Start + keyPart.Text.Length);
            return null;
        }

        HotBlock body = Seq(Children(el.Kids, inner, nested: false));
        (ulong deps, EachBridge bridge) = items;
        return (s, p, b, rows) =>
        {
            int at = Anchor(s, p, b, last);
            bridge.Run(s, p, at, deps, rows, key, (rowsInside, rowScope, rp, rb) => body(rowScope, rp, rb, rowsInside));
        };
    }

    private HotBlock? Slot(TElement el, Ctx ctx)
    {
        if (_svgDepth > 0)
        {
            Report(Diag.UnsupportedElement, el.Start, el.Start + 5, "slot", "slots cannot be used inside <svg>, because slot content is created as HTML");
            return null;
        }

        string name = el.Get("name")?.Literal.Trim() ?? "default";
        if (el.Get("name")?.HasExpr == true)
        {
            Report(Diag.ControlAttribute, el.Start, el.End, "A slot name is a fixed string");
            return null;
        }

        if (el.Kids.All(IsBlank))
        {
            return (s, p, b, rows) => s.Slot(name, p, b);
        }

        HotBlock fallback = Seq(Children(el.Kids, ctx, nested: false));
        return (s, p, b, rows) => s.Slot(name, p, b, (fs, fp, fb) => fallback(fs, fp, fb, rows));
    }

    // ---------------------------------------------------------------- child components

    private HotBlock? ChildComponent(TElement el, Ctx ctx)
    {
        int tagEnd = el.Start + 1 + el.Tag.Length;
        if (_svgDepth > 0)
        {
            Report(Diag.UnsupportedElement, el.Start, tagEnd, el.Tag, "components cannot be used inside <svg>, because their elements are created as HTML; keep the shapes in this template");
            return null;
        }

        if (el.Attrs.FirstOrDefault(x => x.Prefix is null && x.Name == "ref") is { } refAttr)
        {
            Report(Diag.RefAttribute, refAttr.NameStart, refAttr.End, "'ref' binds an element, not a component; put it on an element in the component's own template");
        }

        if (!_table.TryComponent(el.Tag, out HotComponent? comp) || comp is null)
        {
            Need("the component '<" + el.Tag + ">' (the running build does not use it)", el.Start, tagEnd);
            return null;
        }

        var setters = new List<Action<Scope, Component, object?[]>>();
        var given = new HashSet<string>();
        var forwarded = new List<Attr>();
        foreach (Attr a in el.Attrs)
        {
            if (comp.ForwardTag is not null && a.Name != "forward-attrs" && (a.Prefix is not null || !comp.Parameters.Contains(a.Name)))
            {
                forwarded.Add(a);
                continue;
            }

            if (a.Prefix is null && a.Name == "forward-attrs")
            {
                Report(Diag.ForwardTarget, a.NameStart, a.NameStart + a.Name.Length, "'forward-attrs' marks an element in a component's own template; it does nothing on a component tag");
                continue;
            }

            if (a.Prefix is not null || !comp.Parameters.Contains(a.Name))
            {
                Report(Diag.UnknownParameter, a.NameStart, a.NameStart + a.Name.Length, el.Tag, a.Name,
                    comp.Parameters.Length == 0 ? "none" : string.Join(", ", comp.Parameters.OrderBy(k => k, StringComparer.Ordinal)));
                continue;
            }

            given.Add(a.Name);
            string name = a.Name;
            if (a.HasValue && a.IsPureExpr)
            {
                Part part = a.Parts[0];
                if (!_table.TryParam(ctx.Key, el.Tag, name, part.Text, out HotTable.Slotted<Action<object?[], Component>> e))
                {
                    Need("the parameter '" + name + "=\"{" + part.Text + "}\"' on '<" + el.Tag + ">' (no such expression in the running build)", part.Start, part.Start + part.Text.Length);
                    continue;
                }

                Action<object?[], Component> set = e.Run;
                ulong deps = e.Deps;
                setters.Add((s, c, rows) =>
                {
                    if (deps == 0)
                    {
                        set(rows, c);
                    }
                    else
                    {
                        s.Param(deps, () => set(rows, c));
                    }
                });
                continue;
            }

            if (a.HasExpr)
            {
                Need("the parameter '" + name + "' on '<" + el.Tag + ">' mixes text and expressions (only a whole expression or plain text can be applied)", a.NameStart, a.End);
                continue;
            }

            if (!_table.TryLiteral(el.Tag, name, out Func<Component, string, bool>? parse) || parse is null)
            {
                Report(Diag.LiteralParameter, a.NameStart, a.End, a.Name, "of this type");
                continue;
            }

            string text = a.HasValue ? a.Literal : "";
            setters.Add((s, c, rows) =>
            {
                if (!parse(c, text))
                {
                    s.Context.Diagnostics?.Invoke($"'{text}' is not a valid value for parameter '{name}' of '<{el.Tag}>'; left unchanged.");
                }
            });
        }

        HotAttr[]? forwardSteps = null;
        if (forwarded.Count > 0)
        {
            var target = new TElement { Tag = comp.ForwardTag!, Start = el.Start, End = el.End };
            target.Attrs.AddRange(forwarded);
            (string? prevTag, string? prevComponent) = (_forwardTag, _forwardComponent);
            (_forwardTag, _forwardComponent) = (comp.ForwardTag, el.Tag);
            var steps = new List<HotAttr>();
            foreach (Attr a in forwarded)
            {
                if (Attribute(target, a, ctx) is { } step)
                {
                    steps.Add(step);
                }
            }

            (_forwardTag, _forwardComponent) = (prevTag, prevComponent);
            forwardSteps = [.. steps];
        }

        foreach (string required in comp.Required)
        {
            if (!given.Contains(required))
            {
                Report(Diag.MissingParameter, el.Start, tagEnd, el.Tag, required);
            }
        }

        var slots = new List<(string Name, HotBlock Block)>();
        var defaults = new List<TNode>();
        foreach (TNode k in el.Kids)
        {
            if (k is TElement { Tag: "template" } t && t.Get("slot") is { } sa)
            {
                string slotName = sa.Literal.Trim();
                CheckSlot(comp, el, slotName, sa.NameStart, sa.End);
                slots.Add((slotName, Seq(Children(t.Kids, ctx, nested: false))));
            }
            else if (!IsBlank(k))
            {
                defaults.Add(k);
            }
        }

        if (defaults.Count > 0)
        {
            CheckSlot(comp, el, "default", el.Start, tagEnd);
            slots.Add(("default", Seq(Children(defaults, ctx, nested: false))));
        }

        HotComponent info = comp;
        Component owner = _owner;
        HotChildren pool = _children;
        return (s, p, b, rows) =>
        {
            Component c = pool.Take(info.Type) ?? info.Create();
            c.ClearSlots();
            foreach (Action<Scope, Component, object?[]> set in setters)
            {
                set(s, c, rows);
            }

            foreach ((string slotName, HotBlock block) in slots)
            {
                c.SetSlot(slotName, new SlotContent(owner, (ss, sp, sb) => block(ss, sp, sb, rows)));
            }

            if (forwardSteps is not null)
            {
                c.SetForward(new SlotContent(owner, (fs, fn, fb) =>
                {
                    foreach (HotAttr step in forwardSteps)
                    {
                        step(fs, fn, rows);
                    }
                }));
            }

            s.Child(c, p, b);
        };
    }

    private void CheckSlot(HotComponent comp, TElement el, string slot, int start, int end)
    {
        if (comp.Slots is not null && !comp.Slots.Contains(slot))
        {
            Report(Diag.UnknownSlot, start, end, el.Tag, slot);
        }
    }
}

/// <summary>Converts offsets in a template to the 1-based line and column a person reads in an editor.</summary>
internal sealed class LineMap
{
    private readonly List<int> _starts = [0];

    public LineMap(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                _starts.Add(i + 1);
            }
        }
    }

    public (int Line, int Column) Locate(int offset)
    {
        int lo = 0;
        int hi = _starts.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (_starts[mid] <= offset)
            {
                lo = mid;
            }
            else
            {
                hi = mid - 1;
            }
        }

        return (lo + 1, offset - _starts[lo] + 1);
    }
}
