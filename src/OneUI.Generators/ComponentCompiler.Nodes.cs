using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using OneUI.Generators.Css;
using OneUI.Generators.Template;

namespace OneUI.Generators;

internal sealed partial class ComponentCompiler
{
    private static bool IsBlank(TNode n) => n is TText t && t.Parts.All(p => !p.IsExpr && p.Text.Length == 0);

    private void EmitChildren(List<TNode> kids, string s, string parent, string before, bool nested, Dictionary<string, string> vars, int ind)
    {
        var consumed = new HashSet<TNode>();
        for (int i = 0; i < kids.Count; i++)
        {
            TNode n = kids[i];
            if (consumed.Contains(n))
            {
                continue;
            }

            bool last = nested && kids.Skip(i + 1).All(k => consumed.Contains(k) || IsBlank(k));
            switch (n)
            {
                case TText t:
                    EmitText(t, s, parent, before, vars, ind);
                    break;
                case TElement el when el.Tag == "template":
                    EmitTemplate(kids, i, consumed, s, parent, before, last, nested, vars, ind);
                    break;
                case TElement el when el.Tag == "slot":
                    EmitSlot(el, s, parent, before, vars, ind);
                    break;
                case TElement el when el.Tag is "window" or "document" && _svgDepth == 0:
                    EmitPageTarget(el, s, vars, ind);
                    break;
                case TElement el when el.IsComponent:
                    EmitComponent(el, s, parent, before, vars, ind);
                    break;
                case TElement el:
                    EmitElement(el, s, parent, before, vars, ind);
                    break;
            }
        }
    }

    private string Anchor(string s, string parent, string before, bool last, bool nested, int ind)
    {
        if (last)
        {
            return "0";
        }

        string a = Next("a");
        Line(ind, "int " + a + " = " + s + ".Text(\"\");");
        Line(ind, s + ".Insert(" + parent + ", " + a + ", " + before + ");");
        return a;
    }

    private void EmitText(TText t, string s, string parent, string before, Dictionary<string, string> vars, int ind)
    {
        string node = Next("t");
        if (t.Parts.All(p => !p.IsExpr))
        {
            Line(ind, "int " + node + " = " + s + ".Text(" + Lit(string.Concat(t.Parts.Select(p => p.Text))) + ");");
        }
        else
        {
            Captured c = Capture(() => WriteInterpolated(t.Parts, vars));
            _out.Append(' ', ind * 4).Append("int ").Append(node).Append(" = ").Append(s).Append(".Text(").Append(DepsLit(c.Deps)).Append(", () => ");
            Append(c);
            _out.Append(");\n");
        }

        Line(ind, s + ".Insert(" + parent + ", " + node + ", " + before + ");");
    }

    // ---------------------------------------------------------------- the window and the document

    /// <summary>
    /// <c>&lt;window on:resize="Handler" /&gt;</c> and <c>&lt;document on:visibilitychange="Handler" /&gt;</c>: listeners on the page's window or document.
    /// They create no node; the listener lives as long as the part of the template that holds it.
    /// </summary>
    private void EmitPageTarget(TElement el, string s, Dictionary<string, string> vars, int ind)
    {
        bool window = el.Tag == "window";
        Dictionary<string, string> own = window ? HtmlSupport.WindowEvents : HtmlSupport.DocumentEvents;
        string node = Ns + ".ChangeSetProtocol." + (window ? "WindowNode" : "DocumentNode");
        if (el.Kids.Any(k => !IsBlank(k)))
        {
            Report(Diag.PageTarget, el.Start, el.Start + 1 + el.Tag.Length, "<" + el.Tag + "> takes no content; it only carries on:event handlers");
        }

        foreach (Attr a in el.Attrs)
        {
            if (a.Prefix != "on")
            {
                Report(Diag.PageTarget, a.NameStart, a.NameStart + a.Name.Length, "<" + el.Tag + "> takes only on:event handlers, not '" + a.Name + "'");
                continue;
            }

            string? payload = own.TryGetValue(a.Local, out string? p) ? p : HtmlSupport.Events.TryGetValue(a.Local, out p) ? p : null;
            if (payload is null)
            {
                var all = new SortedSet<string>(own.Keys.Concat(HtmlSupport.Events.Keys), StringComparer.Ordinal);
                Report(Diag.UnknownEvent, a.NameStart + a.Colon + 1, a.NameStart + a.Name.Length, a.Local, string.Join(", ", all));
                continue;
            }

            EmitListener(el, a, node, s, vars, ind, payload);
        }
    }

    // ---------------------------------------------------------------- html elements

    private void EmitElement(TElement el, string s, string parent, string before, Dictionary<string, string> vars, int ind)
    {
        string tag = el.Tag;
        if (tag == "svg" || _svgDepth > 0)
        {
            EmitSvgElement(el, s, parent, before, vars, ind);
            return;
        }

        if (HtmlSupport.TryUnsupported(tag, out string reason))
        {
            Report(Diag.UnsupportedElement, el.Start, el.Start + 1 + tag.Length, tag, reason);
            return;
        }

        if (HtmlSupport.LooksLikeCustomElement(tag))
        {
            EmitCustomElement(el, s, parent, before, vars, ind);
            return;
        }

        if (tag.Any(char.IsUpper) || !HtmlSupport.IsKnownElement(tag))
        {
            Report(Diag.UnknownElement, el.Start, el.Start + 1 + tag.Length, tag);
            return;
        }

        string node = Next("e");
        Line(ind, "int " + node + " = " + s + ".Element(" + Lit(tag) + (_scopeAttr is null ? "" : ", " + Lit(_scopeAttr)) + ");");
        HotSource(s, node, el.Start, ind);
        bool target = CheckForwardTarget(el);
        _forwardTarget = target;
        foreach (Attr a in el.Attrs)
        {
            EmitAttr(el, a, node, s, vars, ind);
        }

        _forwardTarget = false;
        if (target)
        {
            // After the element's own attributes, so what the parent passes is applied on top of them.
            Line(ind, s + ".Forward(" + node + ");");
        }

        EmitChildren(el.Kids, s, node, "0", nested: true, vars, ind);
        Line(ind, s + ".Insert(" + parent + ", " + node + ", " + before + ");");
    }

    /// <summary>
    /// Checks the <c>forward-attrs</c> marker on a plain HTML element: one per template, without a value. Returns whether this element is the
    /// target. The marker itself is never written to the page.
    /// </summary>
    private bool CheckForwardTarget(TElement el)
    {
        if (el.Get("forward-attrs") is not { } fa)
        {
            return false;
        }

        if (fa.HasValue)
        {
            Report(Diag.ForwardTarget, fa.NameStart, fa.End, "'forward-attrs' takes no value; write it as a bare attribute: <" + el.Tag + " forward-attrs>");
            return false;
        }

        if (_forwardSeen)
        {
            Report(Diag.ForwardTarget, fa.NameStart, fa.NameStart + fa.Name.Length, "A template marks one element with 'forward-attrs'; the parent's attributes go to a single element");
            return false;
        }

        _forwardSeen = true;
        return true;
    }

    /// <summary>An element in the SVG namespace: <c>svg</c> itself or anything inside it. Names keep their case, and only SVG elements may appear inside.</summary>
    private void EmitSvgElement(TElement el, string s, string parent, string before, Dictionary<string, string> vars, int ind)
    {
        string tag = el.Tag;
        if (el.Get("forward-attrs") is { } svgFa)
        {
            Report(Diag.ForwardTarget, svgFa.NameStart, svgFa.NameStart + svgFa.Name.Length, "'forward-attrs' goes on an HTML element, not inside <svg>");
        }

        if (SvgSupport.TryUnsupported(tag, out string reason))
        {
            Report(Diag.UnsupportedElement, el.Start, el.Start + 1 + tag.Length, tag, reason);
            return;
        }

        if (!SvgSupport.IsKnownElement(tag))
        {
            Report(Diag.UnsupportedElement, el.Start, el.Start + 1 + tag.Length, tag, "only SVG elements may appear inside <svg> (" + SvgSupport.ElementList + ")");
            return;
        }

        string node = Next("e");
        Line(ind, "int " + node + " = " + s + ".SvgElement(" + Lit(tag) + (_scopeAttr is null ? "" : ", " + Lit(_scopeAttr)) + ");");
        HotSource(s, node, el.Start, ind);
        _svgAttrs = true;
        foreach (Attr a in el.Attrs)
        {
            EmitAttr(el, a, node, s, vars, ind);
        }

        _svgAttrs = false;
        _svgDepth++;
        EmitChildren(el.Kids, s, node, "0", nested: true, vars, ind);
        _svgDepth--;
        Line(ind, s + ".Insert(" + parent + ", " + node + ", " + before + ");");
    }

    private void EmitRef(Attr a, string node, string s, Dictionary<string, string> vars, int ind)
    {
        if (!a.HasValue || !a.IsPureExpr)
        {
            Report(Diag.RefAttribute, a.NameStart, a.End, "'ref' needs a member of type ElementRef in braces: ref=\"{Search}\"");
            return;
        }

        Expr e = Analyze(a.Parts[0].Text, a.Parts[0].Start, vars);
        if (e.Failed)
        {
            return;
        }

        HotValue(e);
        _out.Append(' ', ind * 4).Append(s).Append(".Ref(");
        WriteExpr(e);
        _out.Append(", ").Append(node).Append(");\n");
    }

    private void EmitAttr(TElement el, Attr a, string node, string s, Dictionary<string, string> vars, int ind)
    {
        if (a.Prefix is null && a.Name == "forward-attrs")
        {
            return; // a marker for the compiler (CheckForwardTarget), not an attribute of the page
        }

        if (a.Prefix is null && a.Name == "ref")
        {
            EmitRef(a, node, s, vars, ind);
            return;
        }

        string nameEnd = a.Name;
        int nameEndOffset = a.NameStart + a.Name.Length;
        switch (a.Prefix)
        {
            case "on":
                EmitListener(el, a, node, s, vars, ind);
                return;
            case "bind":
                EmitBind(el, a, node, s, vars, ind);
                return;
            case "class":
                if (!a.HasValue || !a.IsPureExpr)
                {
                    Report(Diag.ControlAttribute, a.NameStart, nameEndOffset, "'" + a.Name + "' needs a condition in braces: " + a.Name + "=\"{IsActive}\"");
                    return;
                }

                {
                    Expr e = Analyze(a.Parts[0].Text, a.Parts[0].Start, vars);
                    HotFlag(e);
                    _out.Append(' ', ind * 4).Append(s).Append(".ClassIf(").Append(node).Append(", ").Append(Lit(a.Local)).Append(", ").Append(DepsLit(e.Deps)).Append(", () => ");
                    WriteExpr(e);
                    _out.Append(");\n");
                }

                return;
            case "style":
                EmitStyleDirective(a, node, s, vars, ind);
                return;
            case null:
                break;
            default:
                Report(Diag.UnknownDirective, a.NameStart, a.NameStart + a.Colon, a.Prefix);
                return;
        }

        string name = _svgAttrs ? a.Name : a.Name.ToLowerInvariant();
        if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase) && HtmlSupport.Events.ContainsKey(name.Substring(2).ToLowerInvariant()))
        {
            Report(Diag.InlineEventAttribute, a.NameStart, nameEndOffset, a.Name, name.Substring(2).ToLowerInvariant());
            return;
        }

        if (!_anyAttr && !(_svgAttrs ? SvgSupport.IsKnownAttribute(el.Tag, name) : HtmlSupport.IsKnownAttribute(el.Tag, name)))
        {
            if (_forwardTag is not null)
            {
                Report(Diag.ForwardedAttribute, a.NameStart, nameEndOffset, _forwardComponent!, a.Name, _forwardTag, "has no attribute of that name; check the spelling, or use a data-* or aria-* attribute");
                return;
            }

            Report(Diag.UnknownAttribute, a.NameStart, nameEndOffset, el.Tag, a.Name);
            return;
        }

        if (el.Tag == "canvas" && name is "width" or "height" && !a.HasExpr && a.HasValue && !IsCanvasSize(a.Literal))
        {
            Report(Diag.CanvasSize, a.NameStart, a.End, name, a.Literal, name == "width" ? "300" : "150");
            return;
        }

        if (el.Tag == "iframe" && !_svgAttrs && !a.HasExpr && a.HasValue && HtmlSupport.IframeValueProblem(name, a.Literal) is { } iframeProblem)
        {
            Report(Diag.IframeValue, a.NameStart, a.End, name, a.Literal, iframeProblem);
            return;
        }

        if (name == "style")
        {
            if (a.HasExpr)
            {
                Report(Diag.DynamicStyle, a.NameStart, a.End);
                return;
            }

            var issues = new List<CssIssue>();
            foreach (KeyValuePair<string, string> d in CssProcessor.ParseInline(a.Literal, a.ValueStart, issues))
            {
                Line(ind, _forwardTag is null ? s + ".Context.SetStyle(" + node + ", " + Lit(d.Key) + ", " + Lit(d.Value) + ");" : s + ".StyleFixed(" + node + ", " + Lit(d.Key) + ", " + Lit(d.Value) + ");");
            }

            foreach (CssIssue ci in issues)
            {
                Report(ci.Descriptor, ci.Start, ci.End, ci.Args);
            }

            return;
        }

        if (_svgAttrs && name == "xmlns")
        {
            // The namespace is carried by the element itself; the attribute is accepted so pasted icon markup builds.
            return;
        }

        if (name == "class" && !_svgAttrs && (_forwardTarget || _forwardTag is not null))
        {
            EmitClassList(a, node, s, vars, ind);
            return;
        }

        if (!a.HasValue)
        {
            Line(ind, s + ".Attr(" + node + ", " + Lit(name) + ", \"\");");
            return;
        }

        if (!a.HasExpr)
        {
            Line(ind, s + ".Attr(" + node + ", " + Lit(name) + ", " + Lit(a.Literal) + ");");
            return;
        }

        if (HtmlSupport.BooleanAttributes.Contains(name))
        {
            if (!a.IsPureExpr)
            {
                Report(Diag.ControlAttribute, a.NameStart, a.End, "Boolean attribute '" + name + "' takes a single condition: " + name + "=\"{IsOn}\"");
                return;
            }

            Expr e = Analyze(a.Parts[0].Text, a.Parts[0].Start, vars);
            HotFlag(e);
            _out.Append(' ', ind * 4).Append(s).Append(".BoolAttr(").Append(node).Append(", ").Append(Lit(name)).Append(", ").Append(DepsLit(e.Deps)).Append(", () => ");
            WriteExpr(e);
            _out.Append(");\n");
            return;
        }

        if (a.IsPureExpr)
        {
            Expr e = Analyze(a.Parts[0].Text, a.Parts[0].Start, vars);
            HotValue(e);
            _out.Append(' ', ind * 4).Append(s).Append(".Attr(").Append(node).Append(", ").Append(Lit(name)).Append(", ").Append(DepsLit(e.Deps)).Append(", () => ").Append("global::OneUI.GeneratorSupport.Fmt.N(");
            WriteExpr(e);
            _out.Append("));\n");
            return;
        }

        Captured c = Capture(() => WriteInterpolated(a.Parts, vars));
        _out.Append(' ', ind * 4).Append(s).Append(".Attr(").Append(node).Append(", ").Append(Lit(name)).Append(", ").Append(DepsLit(c.Deps)).Append(", () => (string?)");
        Append(c);
        _out.Append(");\n");
    }

    /// <summary>
    /// The <c>class</c> attribute of an element that takes classes from a parent, or that a parent passes them to: kept as a list of classes,
    /// so a change in one place leaves the classes the other place added.
    /// </summary>
    private void EmitClassList(Attr a, string node, string s, Dictionary<string, string> vars, int ind)
    {
        if (!a.HasValue)
        {
            return;
        }

        if (!a.HasExpr)
        {
            Line(ind, s + ".ClassTokens(" + node + ", " + Lit(a.Literal) + ");");
            return;
        }

        Captured c = Capture(() => WriteInterpolated(a.Parts, vars));
        _out.Append(' ', ind * 4).Append(s).Append(".ClassList(").Append(node).Append(", ").Append(DepsLit(c.Deps)).Append(", () => (string?)");
        Append(c);
        _out.Append(");\n");
    }

    private void EmitStyleDirective(Attr a, string node, string s, Dictionary<string, string> vars, int ind)
    {
        string prop = a.Local.ToLowerInvariant();
        var issues = new List<CssIssue>();
        // A bound value is only known at run time: var() stands in for it, which passes the empty and keyword checks that would reject any fixed word.
        CssSupport.CheckDeclaration(prop, a.HasExpr ? "var(--bound)" : a.Literal, a.NameStart + a.Colon + 1, a.ValueStart, issues);
        foreach (CssIssue ci in issues)
        {
            Report(ci.Descriptor, ci.Start, ci.End, ci.Args);
        }

        if (CssIssue.AnyError(issues, 0))
        {
            return;
        }

        if (!a.HasValue)
        {
            Report(Diag.ControlAttribute, a.NameStart, a.NameStart + a.Name.Length, "'" + a.Name + "' needs a value: " + a.Name + "=\"{expr}\"");
            return;
        }

        if (!a.HasExpr)
        {
            Line(ind, _forwardTag is null ? s + ".Context.SetStyle(" + node + ", " + Lit(prop) + ", " + Lit(a.Literal) + ");" : s + ".StyleFixed(" + node + ", " + Lit(prop) + ", " + Lit(a.Literal) + ");");
            return;
        }

        if (a.IsPureExpr)
        {
            Expr e = Analyze(a.Parts[0].Text, a.Parts[0].Start, vars);
            HotValue(e);
            _out.Append(' ', ind * 4).Append(s).Append(".Style(").Append(node).Append(", ").Append(Lit(prop)).Append(", ").Append(DepsLit(e.Deps)).Append(", () => ").Append("global::OneUI.GeneratorSupport.Fmt.N(");
            WriteExpr(e);
            _out.Append("));\n");
            return;
        }

        Captured c = Capture(() => WriteInterpolated(a.Parts, vars));
        _out.Append(' ', ind * 4).Append(s).Append(".Style(").Append(node).Append(", ").Append(Lit(prop)).Append(", ").Append(DepsLit(c.Deps)).Append(", () => (string?)");
        Append(c);
        _out.Append(");\n");
    }

    // ---------------------------------------------------------------- events and bindings

    private void EmitListener(TElement el, Attr a, string node, string s, Dictionary<string, string> vars, int ind, string? payloadOverride = null)
    {
        string type = a.Local;
        string? payload = payloadOverride;
        if (payload is null && !HtmlSupport.Events.TryGetValue(type, out payload))
        {
            Report(Diag.UnknownEvent, a.NameStart + a.Colon + 1, a.NameStart + a.Name.Length, type, string.Join(", ", HtmlSupport.Events.Keys.OrderBy(k => k, StringComparer.Ordinal)));
            return;
        }

        string payloadType = Ns + "." + payload;
        if (!a.HasValue)
        {
            Report(Diag.ControlAttribute, a.NameStart, a.NameStart + a.Name.Length, "'" + a.Name + "' needs a handler: " + a.Name + "=\"OnClick\"");
            return;
        }

        if (a.IsPureExpr)
        {
            // on:click="{count++}": a statement that runs when the event fires; 'e' is the event.
            Expr e = Analyze(a.Parts[0].Text, a.Parts[0].Start, vars, "e");
            if (!e.Failed)
            {
                HotHandler(type, payload, "s:" + e.Source, e.Source + ";");
            }

            _out.Append(' ', ind * 4).Append(s).Append(".Listen<").Append(payloadType).Append(">(").Append(node).Append(", ").Append(Lit(type)).Append(", e => { ");
            WriteRaw(e);
            _out.Append("; });\n");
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

        if (candidates.Count == 0)
        {
            Report(Diag.HandlerNotFound, a.ValueStart, a.ValueStart + Math.Max(name.Length, 1), _className, name, payloadType.Replace("global::OneUI.Components.", ""), type);
            return;
        }

        INamedTypeSymbol? payloadSymbol = _compilation.GetTypeByMetadataName("OneUI.Components." + payload);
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

            if (m.Parameters.Length == 1 && payloadSymbol is not null && ((Microsoft.CodeAnalysis.CSharp.CSharpCompilation)_compilation).ClassifyConversion(payloadSymbol, m.Parameters[0].Type).IsImplicit)
            {
                call = name + "(e)";
                break;
            }
        }

        if (call is null)
        {
            Report(Diag.HandlerSignature, a.ValueStart, a.ValueStart + name.Length, name, type, payload);
            return;
        }

        HotHandler(type, payload, "m:" + name, call + ";");
        Line(ind, s + ".Listen<" + payloadType + ">(" + node + ", " + Lit(type) + ", e => " + call + ");");
    }

    /// <summary>Writes an expression without parentheses (an assignment target or a statement), recording its region.</summary>
    private void WriteRaw(Expr e)
    {
        var r = new Region { GenStart = _out.Length, SrcStart = e.SrcStart };
        foreach ((int st, int len, string repl) in e.Edits)
        {
            r.Edits.Add((st, len, repl.Length));
        }

        _out.Append(e.Text);
        r.GenEnd = _out.Length;
        _regions.Add(r);
    }

    private void EmitBind(TElement el, Attr a, string node, string s, Dictionary<string, string> vars, int ind)
    {
        string prop = a.Local;
        if (prop != "value" && prop != "checked")
        {
            Report(Diag.BindUnsupported, a.NameStart, a.NameStart + a.Name.Length, prop, el.Tag, "only 'bind:value' and 'bind:checked' exist");
            return;
        }

        if (el.IsComponent)
        {
            Report(Diag.BindUnsupported, a.NameStart, a.NameStart + a.Name.Length, prop, el.Tag, "bind: works on form controls; pass a parameter and a callback to a component");
            return;
        }

        if (prop == "value" && !HtmlSupport.SupportsValueBinding(el.Tag))
        {
            Report(Diag.BindUnsupported, a.NameStart, a.NameStart + a.Name.Length, prop, el.Tag, "use it on <input>, <textarea> or <select>");
            return;
        }

        if (prop == "checked")
        {
            string? type = el.Get("type")?.Literal;
            if (el.Tag != "input" || (type is null && _forwardTag is null) || (type is not null && type != "checkbox" && type != "radio"))
            {
                Report(Diag.BindUnsupported, a.NameStart, a.NameStart + a.Name.Length, prop, el.Tag, "use it on <input type=\"checkbox\"> or <input type=\"radio\">");
                return;
            }
        }

        if (!a.HasValue || (a.HasExpr && !a.IsPureExpr))
        {
            Report(Diag.ControlAttribute, a.NameStart, a.End, "'" + a.Name + "' needs a property to bind: " + a.Name + "=\"Name\"");
            return;
        }

        string src = a.IsPureExpr ? a.Parts[0].Text : a.Literal;
        int srcStart = a.IsPureExpr ? a.Parts[0].Start : a.ValueStart;
        Expr e = Analyze(src, srcStart, vars, "__v");
        if (prop == "value")
        {
            HotValue(e);
        }
        else
        {
            HotFlag(e);
        }

        HotSetter(e, prop == "checked");
        string method = prop == "value" ? "BindValue" : "BindChecked";
        _out.Append(' ', ind * 4).Append(s).Append('.').Append(method).Append('(').Append(node).Append(", ").Append(DepsLit(e.Deps)).Append(", () => ");
        WriteExpr(e);
        _out.Append(", __v => ");
        WriteRaw(e);
        _out.Append(" = __v);\n");
    }

    // ---------------------------------------------------------------- control flow

    private void EmitTemplate(List<TNode> kids, int i, HashSet<TNode> consumed, string s, string parent, string before, bool last, bool nested, Dictionary<string, string> vars, int ind)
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

            EmitIf(chain, s, parent, before, last, nested, vars, ind);
            return;
        }

        if (each is not null)
        {
            EmitEach(el, each, s, parent, before, last, nested, vars, ind);
            return;
        }

        Attr? stray = el.Get("else-if") ?? el.Get("else");
        if (stray is not null)
        {
            Report(Diag.ElseWithoutIf, stray.NameStart, stray.NameStart + stray.Name.Length, stray.Name);
            return;
        }

        if (el.Get("slot") is not null)
        {
            Report(Diag.ControlAttribute, el.Start, el.Start + 9, "'<template slot=...>' is only valid directly inside a component tag, to name the slot its content fills");
            return;
        }

        Report(Diag.ControlAttribute, el.Start, el.Start + 9, "'<template>' needs one of if=\"{...}\", else-if=\"{...}\", else, each=\"{...}\" or slot=\"name\"");
    }

    private void EmitIf(List<TElement> chain, string s, string parent, string before, bool last, bool nested, Dictionary<string, string> vars, int ind)
    {
        string anchor = Anchor(s, parent, before, last, nested, ind);
        string at = last ? before : anchor;
        ulong deps = 0;
        var conds = new StringBuilder();
        var branchCode = new List<TElement>();
        Captured sel = Capture(() =>
        {
            ulong d = 0;
            int idx = 0;
            foreach (TElement br in chain)
            {
                string attrName = br.Get("if") is not null ? "if" : br.Get("else-if") is not null ? "else-if" : "else";
                Attr? ca = br.Get(attrName);
                branchCode.Add(br);
                if (attrName == "else")
                {
                    _out.Append(idx);
                    return d;
                }

                if (ca is null || !ca.HasValue || !ca.IsPureExpr)
                {
                    Report(Diag.ControlAttribute, ca?.NameStart ?? br.Start, ca?.End ?? br.End, "'" + attrName + "' needs a condition in braces: " + attrName + "=\"{IsReady}\"");
                    _out.Append("false");
                    _out.Append(" ? ").Append(idx).Append(" : ");
                    idx++;
                    continue;
                }

                Expr e = Analyze(ca.Parts[0].Text, ca.Parts[0].Start, vars);
                HotFlag(e);
                d |= e.Deps;
                WriteExpr(e);
                _out.Append(" ? ").Append(idx).Append(" : ");
                idx++;
            }

            _out.Append("-1");
            return d;
        });
        deps = sel.Deps;
        _out.Append(' ', ind * 4).Append(s).Append(".If(").Append(parent).Append(", ").Append(at).Append(", ").Append(DepsLit(deps)).Append(", () => ");
        Append(sel);
        _out.Append(",\n");
        for (int b = 0; b < branchCode.Count; b++)
        {
            string bs = Next("s");
            string bp = Next("p");
            string bb = Next("b");
            Line(ind + 1, "(" + Ns + ".Scope " + bs + ", int " + bp + ", int " + bb + ") =>");
            Line(ind + 1, "{");
            EmitChildren(branchCode[b].Kids, bs, bp, bb, nested: false, vars, ind + 2);
            Line(ind + 1, b == branchCode.Count - 1 ? "});" : "},");
        }
    }

    private void EmitEach(TElement el, Attr each, string s, string parent, string before, bool last, bool nested, Dictionary<string, string> vars, int ind)
    {
        string itemName = el.Get("item")?.Literal.Trim() ?? "";
        string? indexName = el.Get("index")?.Literal.Trim();
        Attr? keyAttr = el.Get("key");
        if (!each.HasValue || !each.IsPureExpr)
        {
            Report(Diag.EachSyntax, each.NameStart, each.End, "'each' needs the sequence in braces");
            return;
        }

        if (itemName.Length == 0)
        {
            Report(Diag.EachSyntax, el.Start, el.Start + 9, "'each' needs an 'item' name for the current element");
            return;
        }

        if (keyAttr is null || !keyAttr.HasValue || !keyAttr.IsPureExpr)
        {
            Report(Diag.EachSyntax, el.Start, el.Start + 9, "Keyed lists need a key: 'key=\"{item.Id}\"' keeps each row's nodes when the list changes");
            return;
        }

        string anchor = Anchor(s, parent, before, last, nested, ind);
        string at = last ? before : anchor;
        string row = Next("r");
        var inner = new Dictionary<string, string>(vars) { [itemName] = row + ".Item" };
        if (indexName is { Length: > 0 })
        {
            inner[indexName] = row + ".Index";
        }

        Expr items = Analyze(each.Parts[0].Text, each.Parts[0].Start, vars);
        Expr key = Analyze(keyAttr.Parts[0].Text, keyAttr.Parts[0].Start, vars, itemName);
        HotEach(items);
        _levels.Add((itemName, indexName is { Length: > 0 } ? indexName : null, each.Parts[0].Text));
        HotKey(key);
        _out.Append(' ', ind * 4).Append(s).Append(".Each(").Append(parent).Append(", ").Append(at).Append(", ").Append(DepsLit(items.Deps)).Append(", () => ");
        WriteExpr(items);
        _out.Append(", ").Append(itemName).Append(" => ");
        WriteExpr(key);
        string rs = Next("s");
        string rp = Next("p");
        string rb = Next("b");
        _out.Append(",\n");
        Line(ind + 1, "(" + row + ", " + rp + ", " + rb + ") =>");
        Line(ind + 1, "{");
        Line(ind + 2, "var " + rs + " = " + row + ".Scope;");
        EmitChildren(el.Kids, rs, rp, rb, nested: false, inner, ind + 2);
        _levels.RemoveAt(_levels.Count - 1);
        Line(ind + 1, "});");
    }

    private void EmitSlot(TElement el, string s, string parent, string before, Dictionary<string, string> vars, int ind)
    {
        if (_svgDepth > 0)
        {
            Report(Diag.UnsupportedElement, el.Start, el.Start + 5, "slot", "slots cannot be used inside <svg>, because slot content is created as HTML");
            return;
        }

        string name = el.Get("name")?.Literal.Trim() ?? "default";
        if (el.Get("name")?.HasExpr == true)
        {
            Report(Diag.ControlAttribute, el.Start, el.End, "A slot name is a fixed string");
            return;
        }

        if (el.Kids.All(IsBlank))
        {
            Line(ind, s + ".Slot(" + Lit(name) + ", " + parent + ", " + before + ");");
            return;
        }

        string fs = Next("s");
        string fp = Next("p");
        string fb = Next("b");
        Line(ind, s + ".Slot(" + Lit(name) + ", " + parent + ", " + before + ", (" + Ns + ".Scope " + fs + ", int " + fp + ", int " + fb + ") =>");
        Line(ind, "{");
        EmitChildren(el.Kids, fs, fp, fb, nested: false, vars, ind + 1);
        Line(ind, "});");
    }

    // ---------------------------------------------------------------- child components

    /// <summary>
    /// A component class nested in this class, in a class around it or in a base of either, as C# looks a simple name up: the innermost
    /// declaration wins over a top-level or referenced one, and a nested class that is not a component is not a candidate at all.
    /// Nested classes of other classes are not visible here, so they never take a tag.
    /// </summary>
    private ComponentRef? FindNested(string tag)
    {
        for (INamedTypeSymbol? outer = _class; outer is not null; outer = outer.ContainingType)
        {
            for (INamedTypeSymbol? t = outer; t is not null; t = t.BaseType)
            {
                foreach (INamedTypeSymbol n in t.GetTypeMembers(tag))
                {
                    if (n.TypeKind == TypeKind.Class && !n.IsAbstract && !n.IsGenericType && DerivesFromComponent(n)
                        && n.InstanceConstructors.Any(k => k.Parameters.Length == 0))
                    {
                        return new ComponentRef(n, null);
                    }
                }
            }
        }

        return null;
    }

    private void EmitComponent(TElement el, string s, string parent, string before, Dictionary<string, string> vars, int ind)
    {
        if (_svgDepth > 0)
        {
            Report(Diag.UnsupportedElement, el.Start, el.Start + 1 + el.Tag.Length, el.Tag, "components cannot be used inside <svg>, because their elements are created as HTML; keep the shapes in this template");
            return;
        }

        if (el.Attrs.FirstOrDefault(x => x.Prefix is null && x.Name == "ref") is { } refAttr)
        {
            Report(Diag.RefAttribute, refAttr.NameStart, refAttr.End, "'ref' binds an element, not a component; put it on an element in the component's own template");
        }

        if (FindNested(el.Tag) is not { } comp && !_components.TryGetValue(el.Tag, out comp))
        {
            Report(Diag.UnknownElement, el.Start, el.Start + 1 + el.Tag.Length, el.Tag);
            return;
        }

        if (comp.AmbiguousIn is not null)
        {
            Report(Diag.AmbiguousComponent, el.Start, el.Start + 1 + el.Tag.Length, el.Tag, string.Join(", ", comp.AmbiguousIn));
            return;
        }

        var parameters = new Dictionary<string, IPropertySymbol>();
        for (INamedTypeSymbol? t = comp.Type; t is not null; t = t.BaseType)
        {
            foreach (IPropertySymbol p in t.GetMembers().OfType<IPropertySymbol>())
            {
                if (p.GetAttributes().Any(x => x.AttributeClass?.ToDisplayString() == "OneUI.Components.ParamAttribute") && !parameters.ContainsKey(p.Name))
                {
                    parameters[p.Name] = p;
                }
            }
        }

        HotComponent(el.Tag, comp, parameters);
        string c = Next("c");
        Line(ind, "var " + c + " = new " + comp.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + "();");
        var given = new HashSet<string>();
        var forwarded = new List<Attr>();
        foreach (Attr a in el.Attrs)
        {
            if (a.Prefix is null && a.Name == "ref")
            {
                continue; // already reported as OUI0070 above
            }

            if (a.Prefix is null && a.Name == "forward-attrs")
            {
                Report(Diag.ForwardTarget, a.NameStart, a.NameStart + a.Name.Length, "'forward-attrs' marks an element in a component's own template; it does nothing on a component tag");
                continue;
            }

            if (comp.ForwardTag is not null && (a.Prefix is not null || !parameters.ContainsKey(a.Name)))
            {
                forwarded.Add(a);
                continue;
            }

            if (a.Prefix is not null)
            {
                Report(Diag.UnknownParameter, a.NameStart, a.NameStart + a.Name.Length, el.Tag, a.Name,
                    parameters.Count == 0 ? "none" : string.Join(", ", parameters.Keys.OrderBy(k => k, StringComparer.Ordinal)));
                continue;
            }

            if (!parameters.TryGetValue(a.Name, out IPropertySymbol? prop))
            {
                Report(Diag.UnknownParameter, a.NameStart, a.NameStart + a.Name.Length, el.Tag, a.Name,
                    parameters.Count == 0 ? "none" : string.Join(", ", parameters.Keys.OrderBy(k => k, StringComparer.Ordinal)));
                continue;
            }

            given.Add(a.Name);
            if (a.HasValue && a.IsPureExpr)
            {
                Expr e = Analyze(a.Parts[0].Text, a.Parts[0].Start, vars);
                HotParam(comp.Type, el.Tag, a.Name, e);
                if (e.Deps == 0)
                {
                    _out.Append(' ', ind * 4).Append(c).Append('.').Append(a.Name).Append(" = ");
                    WriteExpr(e);
                    _out.Append(";\n");
                }
                else
                {
                    _out.Append(' ', ind * 4).Append(s).Append(".Param(").Append(DepsLit(e.Deps)).Append(", () => ").Append(c).Append('.').Append(a.Name).Append(" = ");
                    WriteExpr(e);
                    _out.Append(");\n");
                }

                continue;
            }

            if (a.HasExpr)
            {
                Captured cap = Capture(() => WriteInterpolated(a.Parts, vars));
                _out.Append(' ', ind * 4).Append(s).Append(".Param(").Append(DepsLit(cap.Deps)).Append(", () => ").Append(c).Append('.').Append(a.Name).Append(" = ");
                Append(cap);
                _out.Append(");\n");
                continue;
            }

            string? lit = LiteralFor(prop.Type, a.HasValue ? a.Literal : "");
            if (lit is null)
            {
                Report(Diag.LiteralParameter, a.NameStart, a.End, a.Name, "of type " + prop.Type.ToDisplayString());
                continue;
            }

            Line(ind, c + "." + a.Name + " = " + lit + ";");
        }

        if (forwarded.Count > 0)
        {
            EmitForwarded(el, comp.ForwardTag!, forwarded, c, vars, ind);
        }

        foreach (KeyValuePair<string, IPropertySymbol> kv in parameters)
        {
            bool required = kv.Value.GetAttributes().Any(x => x.AttributeClass?.ToDisplayString() == "OneUI.Components.ParamAttribute"
                && x.NamedArguments.Any(n => n.Key == "Required" && n.Value.Value is true));
            if (required && !given.Contains(kv.Key))
            {
                Report(Diag.MissingParameter, el.Start, el.Start + 1 + el.Tag.Length, el.Tag, kv.Key);
            }
        }

        // Slot content: <template slot="x"> children fill named slots; everything else fills the default slot.
        var defaults = new List<TNode>();
        foreach (TNode k in el.Kids)
        {
            if (k is TElement { Tag: "template" } t && t.Get("slot") is { } sa)
            {
                string slotName = sa.Literal.Trim();
                CheckSlot(comp, el, slotName, sa.NameStart, sa.End);
                EmitSlotContent(c, slotName, t.Kids, vars, ind);
            }
            else if (!IsBlank(k))
            {
                defaults.Add(k);
            }
        }

        if (defaults.Count > 0)
        {
            CheckSlot(comp, el, "default", el.Start, el.Start + 1 + el.Tag.Length);
            EmitSlotContent(c, "default", defaults, vars, ind);
        }

        Line(ind, s + ".Child(" + c + ", " + parent + ", " + before + ");");
    }

    /// <summary>
    /// The attributes, class, style and listeners of a component tag that the component does not declare as parameters: written as a block built
    /// in this component's scope (so its bindings follow this component's state) and run by the child on the element it marked with
    /// <c>forward-attrs</c>. They are checked against that element as if they were written on it.
    /// </summary>
    private void EmitForwarded(TElement el, string targetTag, List<Attr> attrs, string c, Dictionary<string, string> vars, int ind)
    {
        var target = new TElement { Tag = targetTag, Start = el.Start, End = el.End };
        target.Attrs.AddRange(attrs);
        string fs = Next("s");
        string fn = Next("n");
        string fb = Next("b");
        Line(ind, c + ".SetForward(new global::OneUI.GeneratorSupport.SlotContent(this, (" + Ns + ".Scope " + fs + ", int " + fn + ", int " + fb + ") =>");
        Line(ind, "{");
        (string? prevTag, string? prevComponent) = (_forwardTag, _forwardComponent);
        _forwardTag = targetTag;
        _forwardComponent = el.Tag;
        foreach (Attr a in attrs)
        {
            EmitAttr(target, a, fn, fs, vars, ind + 1);
        }

        (_forwardTag, _forwardComponent) = (prevTag, prevComponent);
        Line(ind, "}));");
    }

    private void CheckSlot(ComponentRef comp, TElement el, string slot, int start, int end)
    {
        if (comp.Slots is not null && !comp.Slots.Contains(slot))
        {
            Report(Diag.UnknownSlot, start, end, el.Tag, slot);
        }
    }

    private void EmitSlotContent(string c, string name, List<TNode> content, Dictionary<string, string> vars, int ind)
    {
        string ss = Next("s");
        string sp = Next("p");
        string sb = Next("b");
        Line(ind, c + ".SetSlot(" + Lit(name) + ", new global::OneUI.GeneratorSupport.SlotContent(this, (" + Ns + ".Scope " + ss + ", int " + sp + ", int " + sb + ") =>");
        Line(ind, "{");
        EmitChildren(content, ss, sp, sb, nested: false, vars, ind + 1);
        Line(ind, "}));");
    }

    private static string? LiteralFor(ITypeSymbol type, string text)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nt)
        {
            type = nt.TypeArguments[0];
        }

        switch (type.SpecialType)
        {
            case SpecialType.System_String:
                return Lit(text);
            case SpecialType.System_Boolean:
                return text.Length == 0 || text == "true" ? "true" : text == "false" ? "false" : null;
            case SpecialType.System_Int32:
                return int.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out int i) ? i.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
            case SpecialType.System_Int64:
                return long.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out long l) ? l.ToString(System.Globalization.CultureInfo.InvariantCulture) + "L" : null;
            case SpecialType.System_Double:
                return double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d) ? d.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "D" : null;
            case SpecialType.System_Single:
                return float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) ? f.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "F" : null;
            default:
                return null;
        }
    }

    // The HTML rules for parsing non-negative integers, strictly: ASCII digits only, as a literal in a template should be.
    private static bool IsCanvasSize(string value)
    {
        string v = value.Trim();
        if (v.Length == 0 || v.Length > 9)
        {
            return false;
        }

        foreach (char ch in v)
        {
            if (ch is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }
}
