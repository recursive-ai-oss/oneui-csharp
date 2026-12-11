using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace OneUI.Generators;

/// <summary>
/// Development builds only: besides the code that builds the nodes, the compiler writes a table of every expression, handler and child
/// component in the template, each by the text it was written with, and the line of every element. A running app can then take a
/// changed template and put it together from entries it already has, without new code.
/// </summary>
internal sealed partial class ComponentCompiler
{
    private const string HotNs = "global::OneUI.GeneratorSupport";

    private readonly List<(string Item, string? Index, string Items)> _levels = new List<(string, string?, string)>();
    private readonly StringBuilder _table = new StringBuilder();
    private readonly HashSet<string> _hotKeys = new HashSet<string>();
    private readonly HashSet<string> _hotTags = new HashSet<string>();
    private List<int>? _lineStarts;

    /// <summary>Whether to write the table and the element lines.</summary>
    public bool Hot { get; set; }

    /// <summary>The template's path, written into the build so tools can name the file.</summary>
    public string FilePath { get; set; } = "";

    private string CtxKey() => string.Join(";", _levels.Select(l => l.Item + "|" + (l.Index ?? "")));

    private string Decls()
    {
        var sb = new StringBuilder();
        for (int k = 0; k < _levels.Count; k++)
        {
            (string item, string? index, string items) = _levels[k];
            sb.Append("var ").Append(item).Append(" = ").Append(HotNs).Append(".HotSupport.Item(() => (").Append(items).Append("), __r[").Append(k).Append("]); ");
            if (index is not null)
            {
                sb.Append("var ").Append(index).Append(" = ").Append(HotNs).Append(".HotSupport.Index(__r[").Append(k).Append("]); ");
            }
        }

        return sb.ToString();
    }

    private bool Fresh(string kind, string key) => Hot && _hotKeys.Add(kind + "\u0001" + CtxKey() + "\u0001" + key);

    private void Entry(string text) => _table.Append("        ").Append(text).Append('\n');

    private void HotValue(Expr e)
    {
        if (!e.Failed && Fresh("v", e.Source))
        {
            Entry("__t.Value(" + Lit(CtxKey()) + ", " + Lit(e.Source) + ", " + DepsLit(e.Deps) + ", (object?[] __r) => { " + Decls() + "return (object?)(" + e.Source + "); });");
        }
    }

    private void HotFlag(Expr e)
    {
        if (!e.Failed && Fresh("f", e.Source))
        {
            Entry("__t.Flag(" + Lit(CtxKey()) + ", " + Lit(e.Source) + ", " + DepsLit(e.Deps) + ", (object?[] __r) => { " + Decls() + "return (" + e.Source + "); });");
        }
    }

    private void HotEach(Expr items)
    {
        if (!items.Failed && Fresh("e", items.Source))
        {
            Entry("__t.Each(" + Lit(CtxKey()) + ", " + Lit(items.Source) + ", " + DepsLit(items.Deps) + ", " + HotNs + ".HotSupport.Bridge((object?[] __r) => { " + Decls() + "return (" + items.Source + "); }));");
        }
    }

    private void HotKey(Expr key)
    {
        if (!key.Failed && Fresh("k", key.Source))
        {
            Entry("__t.Key(" + Lit(CtxKey()) + ", " + Lit(key.Source) + ", (object?[] __r) => { " + Decls() + "return (object?)(" + key.Source + "); });");
        }
    }

    private void HotHandler(string type, string payload, string text, string body)
    {
        if (Fresh("h", type + "\u0001" + text))
        {
            Entry("__t.Handler(" + Lit(CtxKey()) + ", " + Lit(type) + ", " + Lit(text) + ", (object?[] __r, " + Ns + ".DomEvent __e) => { " + Decls()
                + "var e = (" + Ns + "." + payload + ")__e; " + body + " });");
        }
    }

    private void HotSetter(Expr target, bool isBool)
    {
        if (!target.Failed && Fresh(isBool ? "sb" : "ss", target.Source))
        {
            Entry("__t." + (isBool ? "SetBool" : "SetString") + "(" + Lit(CtxKey()) + ", " + Lit(target.Source) + ", (object?[] __r, " + (isBool ? "bool" : "string") + " __x) => { "
                + Decls() + "(" + target.Source + ") = __x; });");
        }
    }

    private void HotParam(INamedTypeSymbol comp, string tag, string name, Expr e)
    {
        if (!e.Failed && Fresh("p", tag + "\u0001" + name + "\u0001" + e.Source))
        {
            Entry("__t.Param(" + Lit(CtxKey()) + ", " + Lit(tag) + ", " + Lit(name) + ", " + Lit(e.Source) + ", " + DepsLit(e.Deps) + ", (object?[] __r, " + Ns + ".Component __c) => { "
                + Decls() + "((" + comp.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ")__c)." + name + " = (" + e.Source + "); });");
        }
    }

    private void HotComponent(string tag, ComponentRef comp, Dictionary<string, IPropertySymbol> parameters)
    {
        if (!Hot || !_hotTags.Add(tag))
        {
            return;
        }

        string type = comp.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        IEnumerable<string> required = parameters.Where(kv => kv.Value.GetAttributes().Any(x => x.AttributeClass?.ToDisplayString() == "OneUI.Components.ParamAttribute"
            && x.NamedArguments.Any(n => n.Key == "Required" && n.Value.Value is true))).Select(kv => Lit(kv.Key));
        string slots = comp.Slots is null ? "null" : "new string[] { " + string.Join(", ", comp.Slots.OrderBy(s => s, StringComparer.Ordinal).Select(Lit)) + " }";
        Entry("__t.ChildComponent(" + Lit(tag) + ", typeof(" + type + "), () => new " + type + "(), new string[] { " + string.Join(", ", parameters.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(Lit))
            + " }, new string[] { " + string.Join(", ", required) + " }, " + slots + (comp.ForwardTag is null ? "" : ", " + Lit(comp.ForwardTag)) + ");");
        foreach (KeyValuePair<string, IPropertySymbol> kv in parameters)
        {
            ITypeSymbol t = kv.Value.Type;
            if (t is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nt)
            {
                t = nt.TypeArguments[0];
            }

            string target = "((" + type + ")__c)." + kv.Key;
            string? body = t.SpecialType switch
            {
                SpecialType.System_String => target + " = __s; return true;",
                SpecialType.System_Boolean => "if (__s.Length == 0 || __s == \"true\") { " + target + " = true; return true; } if (__s == \"false\") { " + target + " = false; return true; } return false;",
                SpecialType.System_Int32 => Parse("int"),
                SpecialType.System_Int64 => Parse("long"),
                SpecialType.System_Double => Parse("double"),
                SpecialType.System_Single => Parse("float"),
                _ => null,
            };
            string Parse(string cs) => "if (!" + cs + ".TryParse(__s, " + (cs is "int" or "long" ? "global::System.Globalization.NumberStyles.AllowLeadingSign" : "global::System.Globalization.NumberStyles.Float")
                + ", global::System.Globalization.CultureInfo.InvariantCulture, out " + cs + " __n)) { return false; } " + target + " = __n; return true;";
            if (body is not null)
            {
                Entry("__t.ParamLiteral(" + Lit(tag) + ", " + Lit(kv.Key) + ", (" + Ns + ".Component __c, string __s) => { " + body + " });");
            }
        }
    }

    private (int Line, int Column) Locate(int offset)
    {
        if (_lineStarts is null)
        {
            _lineStarts = new List<int> { 0 };
            for (int i = 0; i < _template.Length; i++)
            {
                if (_template[i] == '\n')
                {
                    _lineStarts.Add(i + 1);
                }
            }
        }

        int line = _lineStarts.BinarySearch(offset);
        if (line < 0)
        {
            line = ~line - 1;
        }

        return (line + 1, offset - _lineStarts[line] + 1);
    }

    /// <summary>Writes the call that records where an element was written, after the element is created.</summary>
    private void HotSource(string s, string node, int offset, int ind)
    {
        if (Hot)
        {
            (int line, int col) = Locate(offset);
            Line(ind, s + ".Source(" + node + ", __SrcFile, " + line + ", " + col + ");");
        }
    }

    /// <summary>The members that carry the table and set-state lookup; written only in a development build.</summary>
    public string EmitHotMembers()
    {
        var sb = new StringBuilder();
        sb.Append("    /// <inheritdoc />\n");
        sb.Append("    protected override void RegisterHotTable(").Append(HotNs).Append(".HotTable __t)\n    {\n");
        sb.Append("        __t.SourceFile = __SrcFile;\n");
        if (_scopeAttr is not null)
        {
            sb.Append("        __t.ScopeAttribute = ").Append(Lit(_scopeAttr)).Append(";\n");
        }

        sb.Append(_table);
        sb.Append("    }\n");
        sb.Append("    /// <inheritdoc />\n");
        sb.Append("    public override bool TrySetState(string name, object? value)\n    {\n");
        var settable = _state.Where(s => s.Partial).ToList();
        if (settable.Count > 0)
        {
            sb.Append("        switch (name)\n        {\n");
            foreach (StateInfo st in settable)
            {
                sb.Append("            case ").Append(Lit(st.Name)).Append(": { if (").Append(HotNs).Append(".HotSupport.TryCast<").Append(st.Type).Append(">(value, out ").Append(st.Type).Append(" __v)) { ")
                    .Append(st.Name).Append(" = __v; return true; } return false; }\n");
            }

            sb.Append("        }\n\n");
        }

        sb.Append("        return base.TrySetState(name, value);\n    }\n");
        return sb.ToString();
    }
}
