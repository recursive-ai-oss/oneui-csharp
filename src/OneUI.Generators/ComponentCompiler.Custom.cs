using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using OneUI.Generators.Template;

namespace OneUI.Generators;

/// <summary>A typed proxy for one custom element tag: a class marked with the <c>JsElement</c> attribute (matched by its metadata name only).</summary>
internal sealed class ProxyRef
{
    public ProxyRef(string tag, INamedTypeSymbol type, HashSet<string>? slots)
    {
        Tag = tag;
        Type = type;
        Slots = slots;
    }

    public string Tag { get; }

    public INamedTypeSymbol Type { get; }

    /// <summary>The slot names the proxy declares with the <c>JsSlot</c> attribute, or null when it declares none (any name allowed).</summary>
    public HashSet<string>? Slots { get; }

    public const string ElementAttribute = "RecursiveAI.OneWebRuntime.Proxies.JsElementAttribute";

    public const string SlotAttribute = "RecursiveAI.OneWebRuntime.Proxies.JsSlotAttribute";
}

/// <summary>Custom elements in templates: any valid custom element name, with or without a typed proxy.</summary>
internal sealed partial class ComponentCompiler
{
    private Dictionary<string, ProxyRef> _proxies = new Dictionary<string, ProxyRef>();
    private bool _anyAttr;

    /// <summary>The typed proxies by tag name.</summary>
    public Dictionary<string, ProxyRef> Proxies
    {
        get => _proxies;
        set => _proxies = value;
    }

    private void EmitCustomElement(TElement el, string s, string parent, string before, Dictionary<string, string> vars, int ind)
    {
        string tag = el.Tag;
        if (!HtmlSupport.IsValidCustomElementName(tag, out string? problem))
        {
            Report(Diag.InvalidCustomElementName, el.Start, el.Start + 1 + tag.Length, tag, problem!);
            return;
        }

        if (el.Get("forward-attrs") is { } fa)
        {
            Report(Diag.ForwardTarget, fa.NameStart, fa.NameStart + fa.Name.Length, "'forward-attrs' goes on a standard HTML element, not on the custom element <" + tag + ">");
        }

        _proxies.TryGetValue(tag, out ProxyRef? proxy);
        string node = Next("e");
        Line(ind, "int " + node + " = " + s + ".Element(" + Lit(tag) + (_scopeAttr is null ? "" : ", " + Lit(_scopeAttr)) + ");");
        HotSource(s, node, el.Start, ind);
        foreach (Attr a in el.Attrs)
        {
            EmitCustomAttr(el, proxy, a, node, s, vars, ind);
        }

        EmitChildren(el.Kids, s, node, "0", nested: true, vars, ind);
        if (proxy?.Slots is { } slots)
        {
            foreach (TNode k in el.Kids)
            {
                if (k is TElement { IsComponent: false } kid && kid.Get("slot") is { HasValue: true, HasExpr: false } sa && !slots.Contains(sa.Literal.Trim()))
                {
                    Report(Diag.UnknownProxySlot, sa.NameStart, sa.End, tag, proxy.Type.Name, sa.Literal.Trim(), slots.Count == 0 ? "none" : string.Join(", ", slots.OrderBy(x => x, StringComparer.Ordinal)));
                }
            }
        }

        Line(ind, s + ".Insert(" + parent + ", " + node + ", " + before + ");");
    }

    private void EmitCustomAttr(TElement el, ProxyRef? proxy, Attr a, string node, string s, Dictionary<string, string> vars, int ind)
    {
        if (a.Prefix is null && a.Name == "ref")
        {
            if (proxy is null)
            {
                EmitRef(a, node, s, vars, ind);
                return;
            }

            if (!a.HasValue || !a.IsPureExpr)
            {
                Report(Diag.RefAttribute, a.NameStart, a.End, "'ref' needs a member of type ElementRef<" + proxy.Type.Name + "> in braces: ref=\"{Player}\"");
                return;
            }

            Expr e = Analyze(a.Parts[0].Text, a.Parts[0].Start, vars);
            if (!e.Failed)
            {
                _out.Append(' ', ind * 4).Append(s).Append(".Ref<").Append(proxy.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).Append(">(");
                WriteExpr(e);
                _out.Append(", ").Append(node).Append(", ").Append(Lit(el.Tag)).Append(");\n");
            }

            return;
        }

        if (a.Prefix == "on")
        {
            EmitCustomListener(el, proxy, a, node, s, vars, ind);
            return;
        }

        if (a.Prefix is not null)
        {
            // class:, style: and the rest behave as on any element (bind: reports that it needs a form control).
            EmitAttr(el, a, node, s, vars, ind);
            return;
        }

        string lower = a.Name.ToLowerInvariant();
        bool html = lower.StartsWith("data-", StringComparison.Ordinal) || lower.StartsWith("aria-", StringComparison.Ordinal) || HtmlSupport.IsKnownAttribute("", lower);
        if (proxy is null || html)
        {
            _anyAttr = true;
            try
            {
                EmitAttr(el, a, node, s, vars, ind);
            }
            finally
            {
                _anyAttr = false;
            }

            return;
        }

        IPropertySymbol? prop = FindProxyProperty(proxy.Type, a.Name);
        if (prop is null)
        {
            Report(Diag.UnknownProxyProperty, a.NameStart, a.NameStart + a.Name.Length, el.Tag, proxy.Type.Name, a.Name, string.Join(", ", ProxyProperties(proxy.Type).Select(p => p.Name).OrderBy(x => x, StringComparer.Ordinal)));
            return;
        }

        EmitProxyProperty(el, a, prop, node, s, vars, ind);
    }

    private static string Norm(string name) => name.Replace("-", "").Replace("_", "").ToLowerInvariant();

    private static IEnumerable<IPropertySymbol> ProxyProperties(INamedTypeSymbol type)
    {
        var seen = new HashSet<string>();
        for (INamedTypeSymbol? t = type; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
        {
            foreach (IPropertySymbol p in t.GetMembers().OfType<IPropertySymbol>())
            {
                if (p is { DeclaredAccessibility: Accessibility.Public, IsStatic: false, IsIndexer: false, SetMethod: { DeclaredAccessibility: Accessibility.Public } } && !p.IsOverride && seen.Add(p.Name))
                {
                    yield return p;
                }
            }
        }
    }

    private static IPropertySymbol? FindProxyProperty(INamedTypeSymbol type, string attr)
    {
        List<IPropertySymbol> all = ProxyProperties(type).ToList();
        return all.FirstOrDefault(p => p.Name == attr) ?? all.FirstOrDefault(p => StatedName(p) is { } n && Norm(n) == Norm(attr)) ?? all.FirstOrDefault(p => Norm(p.Name) == Norm(attr));
    }

    /// <summary>The DOM property name for a C# property: camelCase, with a leading acronym lowered whole (<c>URLValue</c> becomes <c>urlValue</c>).</summary>
    internal static string JsName(string name)
    {
        int n = 0;
        while (n < name.Length && char.IsUpper(name[n]))
        {
            n++;
        }

        if (n == 0)
        {
            return name;
        }

        if (n > 1 && n < name.Length)
        {
            n--;
        }

        return name.Substring(0, n).ToLowerInvariant() + name.Substring(n);
    }

    /// <summary>The metadata name of the optional attribute that states a property's script name.</summary>
    public const string NameAttribute = "RecursiveAI.OneWebRuntime.Proxies.JsNameAttribute";

    /// <summary>The script property name: the one a <c>JsName</c> attribute states (matched by metadata name), else camelCase of the C# name.</summary>
    private static string PropertyJsName(IPropertySymbol prop) => StatedName(prop) ?? JsName(prop.Name);

    /// <summary>The name a member's <c>JsName</c> attribute states (matched by metadata name), or null when it has none.</summary>
    private static string? StatedName(ISymbol member)
    {
        foreach (AttributeData a in member.GetAttributes())
        {
            if (a.AttributeClass?.ToDisplayString() == NameAttribute && a.ConstructorArguments.Length == 1 && a.ConstructorArguments[0].Value is string n && n.Length > 0)
            {
                return n;
            }
        }

        return null;
    }

    /// <summary>The <c>PropertyKind</c> a property's type goes out as: booleans and numbers keep their type, everything else (strings, chars, enums by name) is a string.</summary>
    private static string KindText(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nt)
        {
            type = nt.TypeArguments[0];
        }

        string k = type.SpecialType switch
        {
            SpecialType.System_Boolean => "Boolean",
            SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16
                or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64
                or SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal => "Number",
            _ => "Text",
        };
        return "global::OneUI.Components.PropertyKind." + k;
    }

    private static bool CrossesChangeSet(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nt)
        {
            type = nt.TypeArguments[0];
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            return true;
        }

        switch (type.SpecialType)
        {
            case SpecialType.System_String:
            case SpecialType.System_Boolean:
            case SpecialType.System_Char:
            case SpecialType.System_SByte:
            case SpecialType.System_Byte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_Single:
            case SpecialType.System_Double:
            case SpecialType.System_Decimal:
                return true;
            default:
                return false;
        }
    }

    private void EmitProxyProperty(TElement el, Attr a, IPropertySymbol prop, string node, string s, Dictionary<string, string> vars, int ind)
    {
        string jsName = PropertyJsName(prop);
        string kind = KindText(prop.Type);
        string typeText = TypeText(prop.Type);
        if (!CrossesChangeSet(prop.Type))
        {
            Report(Diag.ProxyPropertyValue, a.NameStart, a.NameStart + a.Name.Length, el.Tag, a.Name,
                "has type " + prop.Type.ToDisplayString() + ", which a change set cannot carry; use string, bool, a number or an enum for properties set from markup");
            return;
        }

        if (!a.HasExpr)
        {
            string text = a.HasValue ? a.Literal : "";
            string? lit = LiteralFor(prop.Type, text);
            if (lit is null && prop.Type.TypeKind == TypeKind.Enum)
            {
                lit = prop.Type.GetMembers().OfType<IFieldSymbol>().Any(f => f.IsConst && f.Name == text) ? prop.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + "." + text : null;
            }

            if (lit is null)
            {
                Report(Diag.ProxyPropertyValue, a.NameStart, a.End, el.Tag, a.Name, "is " + prop.Type.ToDisplayString() + " and cannot be written as the text \"" + text + "\"; write a value of that type, or pass an expression in braces: " + a.Name + "=\"{...}\"");
                return;
            }

            _out.Append(' ', ind * 4).Append(s).Append(".Prop(").Append(node).Append(", ").Append(Lit(jsName)).Append(", ").Append(kind).Append(", 0, () => global::OneUI.GeneratorSupport.Fmt.N<").Append(typeText).Append(">(").Append(lit).Append("));\n");
            return;
        }

        if (a.IsPureExpr)
        {
            Expr e = Analyze(a.Parts[0].Text, a.Parts[0].Start, vars);
            _out.Append(' ', ind * 4).Append(s).Append(".Prop(").Append(node).Append(", ").Append(Lit(jsName)).Append(", ").Append(kind).Append(", ").Append(DepsLit(e.Deps)).Append(", () => global::OneUI.GeneratorSupport.Fmt.N<").Append(typeText).Append(">(");
            WriteExpr(e);
            _out.Append("));\n");
            return;
        }

        if (prop.Type.SpecialType != SpecialType.System_String)
        {
            Report(Diag.ProxyPropertyValue, a.NameStart, a.End, el.Tag, a.Name, "is " + prop.Type.ToDisplayString() + " and cannot mix text and expressions; pass one expression in braces: " + a.Name + "=\"{...}\"");
            return;
        }

        Captured c = Capture(() => WriteInterpolated(a.Parts, vars));
        _out.Append(' ', ind * 4).Append(s).Append(".Prop(").Append(node).Append(", ").Append(Lit(jsName)).Append(", ").Append(kind).Append(", ").Append(DepsLit(c.Deps)).Append(", () => (string?)");
        Append(c);
        _out.Append(");\n");
    }

    private void EmitCustomListener(TElement el, ProxyRef? proxy, Attr a, string node, string s, Dictionary<string, string> vars, int ind)
    {
        string type = a.Local;
        int typeStart = a.NameStart + a.Colon + 1;
        if (type.Length == 0 || type.Any(char.IsWhiteSpace))
        {
            Report(Diag.UnknownEvent, typeStart, a.NameStart + a.Name.Length, type, "any event name of the element");
            return;
        }

        if (proxy is null)
        {
            // Without a typed proxy any event name is accepted; the payload is the base event (type and defaultPrevented), as for events the model has no class for.
            EmitListener(el, a, node, s, vars, ind, payloadOverride: "DomEvent");
            return;
        }

        var events = new List<IEventSymbol>();
        for (INamedTypeSymbol? t = proxy.Type; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
        {
            events.AddRange(t.GetMembers().OfType<IEventSymbol>().Where(x => x is { DeclaredAccessibility: Accessibility.Public, IsStatic: false }));
        }

        // A JsName on the event states the DOM event type exactly; the case and hyphen-insensitive match is for events without one.
        IEventSymbol? ev = events.FirstOrDefault(x => StatedName(x) == type) ?? events.FirstOrDefault(x => StatedName(x) is null && Norm(x.Name) == Norm(type));
        if (ev is null)
        {
            if (HtmlSupport.Events.ContainsKey(type))
            {
                // A standard DOM event the element also dispatches, handled as on any element.
                EmitListener(el, a, node, s, vars, ind);
                return;
            }

            Report(Diag.UnknownProxyEvent, typeStart, a.NameStart + a.Name.Length, el.Tag, proxy.Type.Name, type,
                " (events: " + (events.Count == 0 ? "none" : string.Join(", ", events.Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal))) + "; standard DOM events such as click also work)");
            return;
        }

        if (ev.Type is not INamedTypeSymbol { DelegateInvokeMethod: { } invoke } || !invoke.ReturnsVoid)
        {
            Report(Diag.UnknownProxyEvent, typeStart, a.NameStart + a.Name.Length, el.Tag, proxy.Type.Name, type, ": the event '" + ev.Name + "' must be a delegate that returns void");
            return;
        }

        // The argument is the delegate's last parameter ((sender, args) or (args)); a delegate without parameters has none.
        ITypeSymbol? payload = invoke.Parameters.Length == 0 ? null : invoke.Parameters[invoke.Parameters.Length - 1].Type;
        if (!a.HasValue)
        {
            Report(Diag.ControlAttribute, a.NameStart, a.NameStart + a.Name.Length, "'" + a.Name + "' needs a handler: " + a.Name + "=\"OnChanged\"");
            return;
        }

        if (a.IsPureExpr)
        {
            Expr e = Analyze(a.Parts[0].Text, a.Parts[0].Start, vars, "e");
            if (e.Failed)
            {
                return;
            }

            Captured cap = Capture(() =>
            {
                WriteRaw(e);
                return 0UL;
            });
            EmitProxySubscription(proxy, ev, invoke, el.Tag, node, s, ind, () => Append(cap), asStatement: true);
            return;
        }

        if (a.HasExpr)
        {
            Report(Diag.ControlAttribute, a.NameStart, a.End, "An event handler is a method name or one expression in braces, not both");
            return;
        }

        string name = a.Literal.Trim();
        var candidates = new List<IMethodSymbol>();
        for (INamedTypeSymbol? t = _class; t is not null; t = t.BaseType)
        {
            candidates.AddRange(t.GetMembers(name).OfType<IMethodSymbol>().Where(m => m.MethodKind == MethodKind.Ordinary));
        }

        string payloadName = payload?.ToDisplayString() ?? "no argument";
        if (candidates.Count == 0)
        {
            Report(Diag.HandlerNotFound, a.ValueStart, a.ValueStart + Math.Max(name.Length, 1), _className, name, payloadName, type);
            return;
        }

        string? call = null;
        foreach (IMethodSymbol m in candidates)
        {
            if (!m.ReturnsVoid)
            {
                continue;
            }

            if (m.Parameters.Length == 0)
            {
                call = name + "()";
                break;
            }

            if (m.Parameters.Length == 1 && payload is not null && ((Microsoft.CodeAnalysis.CSharp.CSharpCompilation)_compilation).ClassifyConversion(payload, m.Parameters[0].Type).IsImplicit)
            {
                call = name + "(e)";
                break;
            }
        }

        if (call is null)
        {
            Report(Diag.HandlerSignature, a.ValueStart, a.ValueStart + name.Length, name, type, payloadName);
            return;
        }

        EmitProxySubscription(proxy, ev, invoke, el.Tag, node, s, ind, () => _out.Append(call), asStatement: false);
    }

    /// <summary>Subscribes a handler to a C# event of the element's proxy and removes it when the scope goes away.</summary>
    private void EmitProxySubscription(ProxyRef proxy, IEventSymbol ev, IMethodSymbol invoke, string tag, string node, string s, int ind, Action body, bool asStatement)
    {
        string p = Next("x");
        string h = Next("h");
        string evType = ev.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        string pars = invoke.Parameters.Length == 0
            ? "()"
            : "(" + string.Join(", ", invoke.Parameters.Select((x, i) => i == invoke.Parameters.Length - 1 ? "e" : "__a" + i)) + ")";
        Line(ind, "{");
        // The proxy exists only once the element's commit is applied, so the subscription is made then (Scope.WithProxy).
        Line(ind + 1, s + ".WithProxy<" + proxy.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ">(" + node + ", " + Lit(tag) + ", " + p + " =>");
        Line(ind + 1, "{");
        _out.Append(' ', (ind + 2) * 4).Append(evType).Append(' ').Append(h).Append(" = ").Append(pars).Append(" => ").Append(asStatement ? "{ " : "");
        body();
        _out.Append(asStatement ? "; };\n" : ";\n");
        Line(ind + 2, p + "." + ev.Name + " += " + h + ";");
        Line(ind + 2, s + ".OnDispose(() => " + p + "." + ev.Name + " -= " + h + ");");
        Line(ind + 1, "});");
        Line(ind, "}");
    }
}
