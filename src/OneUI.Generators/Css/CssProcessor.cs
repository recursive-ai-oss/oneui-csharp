using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace OneUI.Generators.Css;

/// <summary>A problem found in a stylesheet or inline style: where it is (offsets in that text) and what.</summary>
internal sealed class CssIssue
{
    public CssIssue(DiagnosticDescriptor descriptor, int start, int end, params object[] args)
    {
        Descriptor = descriptor;
        Start = start;
        End = end;
        Args = args;
    }

    public DiagnosticDescriptor Descriptor { get; }

    public int Start { get; }

    public int End { get; }

    public object[] Args { get; }
}

internal static partial class CssSupport
{
    private static readonly HashSet<string> LonghandSet;
    private static readonly HashSet<string> ShorthandSet;
    private static readonly Dictionary<string, HashSet<string>> KeywordSets;

    // The tables live in the generated half of this class; a static constructor runs after every field initializer of both halves.
    static CssSupport()
    {
        LonghandSet = new HashSet<string>(Longhands);
        ShorthandSet = new HashSet<string>(Shorthands);
        KeywordSets = BuildKeywordSets();
    }

    private const string CursorKeywords = "auto default none context-menu help pointer progress wait cell crosshair text vertical-text alias copy move no-drop not-allowed grab grabbing "
        + "all-scroll col-resize row-resize n-resize e-resize s-resize w-resize ne-resize nw-resize se-resize sw-resize ew-resize ns-resize nesw-resize nwse-resize zoom-in zoom-out hand";

    private static readonly HashSet<string> WideKeywords = new HashSet<string> { "inherit", "initial", "unset", "revert", "revert-layer" };

    public static bool IsSupported(string property) => property.StartsWith("--", StringComparison.Ordinal) || LonghandSet.Contains(property) || ShorthandSet.Contains(property);

    private static Dictionary<string, HashSet<string>> BuildKeywordSets()
    {
        var d = new Dictionary<string, HashSet<string>>();
        foreach ((string property, string keywords) in KeywordProperties)
        {
            d[property] = new HashSet<string>(keywords.Split(' '));
        }

        // The cursor grammar also takes url() images, so the table tool does not list its keywords as a keyword-only property. The identifiers
        // of CSS UI 4 section 5.1 are the only valid ones; url(...) and the hotspot numbers are skipped by the identifier scan. 'hand' is the
        // legacy alias onerender still accepts.
        d["cursor"] = new HashSet<string>(CursorKeywords.Split(' '));

        return d;
    }

    public static string? Suggest(string property)
    {
        string? best = null;
        int bestDistance = 3;
        foreach (string candidate in Longhands.Concat(Shorthands))
        {
            int d = Distance(property, candidate);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = candidate;
            }
        }

        return best;
    }

    private static int Distance(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 2)
        {
            return 99;
        }

        int[] prev = new int[b.Length + 1];
        int[] cur = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++)
        {
            prev[j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            }

            (prev, cur) = (cur, prev);
        }

        return prev[b.Length];
    }

    /// <summary>
    /// Checks one declaration: the property is one the renderer computes (or a shorthand it expands, or a custom property), the value
    /// is balanced and non-empty, and for a property whose grammar is only keywords, every keyword in it is one of them.
    /// </summary>
    public static void CheckDeclaration(string property, string value, int propStart, int valueStart, List<CssIssue> issues)
    {
        string name = property.ToLowerInvariant();
        if (!IsSupported(name))
        {
            string? s = Suggest(name);
            issues.Add(new CssIssue(Diag.CssProperty, propStart, propStart + property.Length, property, s is null ? "; see docs/css-support.md for the list" : "; did you mean '" + s + "'?"));
            return;
        }

        string v = value.Trim();
        int vs = valueStart + (value.Length - value.TrimStart().Length);
        if (name.StartsWith("--", StringComparison.Ordinal))
        {
            return;
        }

        if (v.Length == 0)
        {
            issues.Add(new CssIssue(Diag.CssValue, propStart, propStart + property.Length, "", property, "a value"));
            return;
        }

        if (!Balanced(v))
        {
            issues.Add(new CssIssue(Diag.CssSyntax, vs, vs + v.Length, "Unbalanced parentheses or quotes in the value of '" + property + "'"));
            return;
        }

        if (v.EndsWith("!important", StringComparison.OrdinalIgnoreCase))
        {
            v = v.Substring(0, v.Length - "!important".Length).TrimEnd();
        }

        if (v.IndexOf("var(", StringComparison.OrdinalIgnoreCase) >= 0 || v.IndexOf("env(", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return;
        }

        if (WideKeywords.Contains(v.ToLowerInvariant()) || !KeywordSets.TryGetValue(name, out HashSet<string>? allowed))
        {
            return;
        }

        foreach (string ident in TopLevelIdents(v))
        {
            string lower = ident.ToLowerInvariant();
            if (!allowed.Contains(lower) && !WideKeywords.Contains(lower))
            {
                int at = v.IndexOf(ident, StringComparison.Ordinal);
                issues.Add(new CssIssue(Diag.CssValue, vs + at, vs + at + ident.Length, ident, property, "one of: " + string.Join(", ", allowed.OrderBy(k => k, StringComparer.Ordinal))));
                return;
            }
        }
    }

    internal static bool Balanced(string v)
    {
        int depth = 0;
        char quote = '\0';
        foreach (char c in v)
        {
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            if (c == '"' || c == '\'')
            {
                quote = c;
            }
            else if (c == '(')
            {
                depth++;
            }
            else if (c == ')' && --depth < 0)
            {
                return false;
            }
        }

        return depth == 0 && quote == '\0';
    }

    private static IEnumerable<string> TopLevelIdents(string v)
    {
        int depth = 0;
        for (int i = 0; i < v.Length; i++)
        {
            char c = v[i];
            if (c == '(')
            {
                depth++;
            }
            else if (c == ')')
            {
                depth--;
            }
            else if (depth == 0 && (c == '"' || c == '\''))
            {
                int end = v.IndexOf(c, i + 1);
                i = end < 0 ? v.Length : end;
            }
            else if (depth == 0 && c == '#')
            {
                while (i + 1 < v.Length && char.IsLetterOrDigit(v[i + 1]))
                {
                    i++;
                }
            }
            else if (depth == 0 && (char.IsDigit(c) || (c == '.' && i + 1 < v.Length && char.IsDigit(v[i + 1])) || ((c == '-' || c == '+') && i + 1 < v.Length && (char.IsDigit(v[i + 1]) || v[i + 1] == '.'))))
            {
                i++;
                while (i < v.Length && (char.IsLetterOrDigit(v[i]) || v[i] == '.' || v[i] == '%'))
                {
                    i++;
                }

                i--;
            }
            else if (depth == 0 && (char.IsLetter(c) || c == '-' || c == '_'))
            {
                int s = i;
                while (i + 1 < v.Length && (char.IsLetterOrDigit(v[i + 1]) || v[i + 1] == '-' || v[i + 1] == '_'))
                {
                    i++;
                }

                // A function name is not a keyword.
                if (i + 1 < v.Length && v[i + 1] == '(')
                {
                    continue;
                }

                yield return v.Substring(s, i - s + 1);
            }
        }
    }
}

/// <summary>
/// Parses a component stylesheet, checks every declaration and selector, and writes it back with each selector scoped to the
/// component's own elements: the last compound selector of each complex selector gets the scope attribute. <c>:global(...)</c> opts
/// a selector out.
/// </summary>
internal sealed class CssProcessor
{
    private static readonly HashSet<string> PseudoClasses = new HashSet<string>
    {
        "hover", "active", "focus", "focus-visible", "focus-within", "disabled", "enabled", "checked", "first-child", "last-child", "only-child",
        "nth-child", "nth-last-child", "first-of-type", "last-of-type", "empty", "not", "is", "where", "root", "placeholder-shown", "read-only",
        "required", "optional", "global", "popover-open", "modal",
    };

    private static readonly HashSet<string> PseudoElements = new HashSet<string> { "before", "after", "placeholder", "selection", "first-line", "first-letter" };

    private readonly string _css;
    private readonly string _scopeAttr;
    private readonly List<CssIssue> _issues;
    private readonly StringBuilder _out = new StringBuilder();
    private int _i;

    private CssProcessor(string css, string scopeAttr, List<CssIssue> issues)
    {
        _css = css;
        _scopeAttr = scopeAttr;
        _issues = issues;
    }

    /// <summary>Processes a stylesheet and returns the scoped text; problems go to <paramref name="issues"/>.</summary>
    public static string Process(string css, string scopeAttr, List<CssIssue> issues)
    {
        var p = new CssProcessor(css, scopeAttr, issues);
        p.Rules(topLevel: true, keyframes: false, scopeSelectors: true);
        return p.Output();
    }

    /// <summary>Checks the declarations of an inline <c>style</c> attribute; returns them as (property, value) pairs.</summary>
    public static List<KeyValuePair<string, string>> ParseInline(string text, int baseOffset, List<CssIssue> issues)
    {
        var result = new List<KeyValuePair<string, string>>();
        var p = new CssProcessor(text, "", issues);
        foreach ((string prop, string value, int ps, int vs) in p.Declarations(0, text.Length))
        {
            var local = new List<CssIssue>();
            CssSupport.CheckDeclaration(prop, value, ps, vs, local);
            foreach (CssIssue i in local)
            {
                issues.Add(new CssIssue(i.Descriptor, i.Start + baseOffset, i.End + baseOffset, i.Args));
            }

            if (local.Count == 0)
            {
                result.Add(new KeyValuePair<string, string>(prop.ToLowerInvariant(), value.Trim()));
            }
        }

        return result;
    }

    private string Output()
    {
        string s = _out.ToString();
        return s.Trim();
    }

    private void Skip()
    {
        while (_i < _css.Length)
        {
            if (char.IsWhiteSpace(_css[_i]))
            {
                _i++;
            }
            else if (_css[_i] == '/' && _i + 1 < _css.Length && _css[_i + 1] == '*')
            {
                int end = _css.IndexOf("*/", _i + 2, StringComparison.Ordinal);
                _i = end < 0 ? _css.Length : end + 2;
            }
            else
            {
                break;
            }
        }
    }

    private void Rules(bool topLevel, bool keyframes, bool scopeSelectors)
    {
        while (true)
        {
            Skip();
            if (_i >= _css.Length)
            {
                if (!topLevel)
                {
                    _issues.Add(new CssIssue(Diag.CssSyntax, _css.Length, _css.Length, "Missing '}' at the end of the stylesheet"));
                }

                return;
            }

            if (_css[_i] == '}')
            {
                if (topLevel)
                {
                    _issues.Add(new CssIssue(Diag.CssSyntax, _i, _i + 1, "Unmatched '}'"));
                    _i++;
                    continue;
                }

                return;
            }

            int preStart = _i;
            int brace = FindTop(_i, '{', ';');
            if (brace < 0 || _css[brace] == ';')
            {
                int end = brace < 0 ? _css.Length : brace;
                string stmt = _css.Substring(preStart, end - preStart).Trim();
                _issues.Add(new CssIssue(Diag.CssUnsupported, preStart, end, stmt.StartsWith("@", StringComparison.Ordinal)
                    ? "'" + AtName(stmt) + "' is not supported in a component stylesheet; put it in the app's global styles"
                    : "Expected a rule block '{ ... }' after '" + stmt + "'"));
                _i = brace < 0 ? _css.Length : brace + 1;
                continue;
            }

            string prelude = _css.Substring(preStart, brace - preStart);
            _i = brace + 1;
            if (prelude.TrimStart().StartsWith("@", StringComparison.Ordinal))
            {
                AtRule(prelude, preStart);
                continue;
            }

            if (keyframes)
            {
                _out.Append(prelude.Trim()).Append('{');
                Block(preStart);
                _out.Append('}');
                continue;
            }

            string selector = scopeSelectors ? Scope(prelude, preStart) : prelude.Trim();
            _out.Append(selector).Append('{');
            Block(brace);
            _out.Append('}');
        }
    }

    private static string AtName(string stmt)
    {
        int e = 1;
        while (e < stmt.Length && (char.IsLetter(stmt[e]) || stmt[e] == '-'))
        {
            e++;
        }

        return stmt.Substring(0, e);
    }

    private void AtRule(string prelude, int preStart)
    {
        string trimmed = prelude.Trim();
        string name = AtName(trimmed).ToLowerInvariant();
        switch (name)
        {
            case "@media":
            case "@supports":
            case "@layer":
                _out.Append(trimmed).Append('{');
                Rules(topLevel: false, keyframes: false, scopeSelectors: true);
                Close();
                _out.Append('}');
                break;
            case "@keyframes":
                _out.Append(trimmed).Append('{');
                Rules(topLevel: false, keyframes: true, scopeSelectors: false);
                Close();
                _out.Append('}');
                break;
            case "@font-face":
                _out.Append(trimmed).Append('{');
                Block(preStart, descriptors: true);
                _out.Append('}');
                break;
            default:
                _issues.Add(new CssIssue(Diag.CssUnsupported, preStart + (prelude.Length - prelude.TrimStart().Length), preStart + prelude.TrimEnd().Length,
                    "'" + name + "' is not supported in a component stylesheet; use @media, @supports, @keyframes, @font-face or @layer"));
                SkipBlock();
                break;
        }
    }

    private void Close()
    {
        Skip();
        if (_i < _css.Length && _css[_i] == '}')
        {
            _i++;
        }
    }

    private void SkipBlock()
    {
        int depth = 1;
        while (_i < _css.Length && depth > 0)
        {
            if (_css[_i] == '{')
            {
                depth++;
            }
            else if (_css[_i] == '}')
            {
                depth--;
            }

            _i++;
        }
    }

    private static readonly HashSet<string> FontFaceDescriptors = new(StringComparer.Ordinal)
    {
        "font-family", "src", "font-style", "font-weight", "font-stretch", "font-display", "unicode-range", "font-variation-settings",
        "font-feature-settings", "font-variant", "font-named-instance", "font-language-override", "ascent-override", "descent-override",
        "line-gap-override", "size-adjust",
    };

    // Reads declarations up to the matching '}' and writes the valid ones.
    private void Block(int errorAt, bool descriptors = false)
    {
        int start = _i;
        int depth = 1;
        int j = _i;
        char quote = '\0';
        for (; j < _css.Length; j++)
        {
            char c = _css[j];
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c == '"' || c == '\'')
            {
                quote = c;
            }
            else if (c == '{')
            {
                depth++;
            }
            else if (c == '}' && --depth == 0)
            {
                break;
            }
        }

        if (j >= _css.Length)
        {
            _issues.Add(new CssIssue(Diag.CssSyntax, errorAt, Math.Min(errorAt + 1, _css.Length), "Missing '}' for this rule"));
            j = _css.Length;
        }

        foreach ((string prop, string value, int ps, int vs) in Declarations(start, j))
        {
            if (value.IndexOf('{') >= 0)
            {
                _issues.Add(new CssIssue(Diag.CssUnsupported, ps, ps + prop.Length, "Nested rules are not supported yet; write the nested selector as its own rule"));
                continue;
            }

            int before = _issues.Count;
            if (descriptors)
            {
                // @font-face holds descriptors (CSS Fonts Level 4 section 4), which are not element properties and have their own list.
                if (FontFaceDescriptors.Contains(prop.Trim().ToLowerInvariant()) && value.Trim().Length > 0 && CssSupport.Balanced(value.Trim()))
                {
                    _out.Append(prop.Trim()).Append(':').Append(value.Trim()).Append(';');
                }
                else
                {
                    _issues.Add(new CssIssue(Diag.CssProperty, ps, ps + prop.Length, prop, "; @font-face takes " + string.Join(", ", FontFaceDescriptors.OrderBy(x => x, StringComparer.Ordinal))));
                }

                continue;
            }

            CssSupport.CheckDeclaration(prop, value, ps, vs, _issues);
            if (_issues.Count == before)
            {
                _out.Append(prop.Trim()).Append(':').Append(value.Trim()).Append(';');
            }
        }

        _i = Math.Min(j + 1, _css.Length);
    }

    private IEnumerable<(string Prop, string Value, int PropStart, int ValueStart)> Declarations(int start, int end)
    {
        int i = start;
        while (i < end)
        {
            while (i < end && (char.IsWhiteSpace(_css[i]) || _css[i] == ';'))
            {
                i++;
            }

            if (i >= end)
            {
                yield break;
            }

            if (_css[i] == '/' && i + 1 < end && _css[i + 1] == '*')
            {
                int ce = _css.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = ce < 0 ? end : ce + 2;
                continue;
            }

            int s = i;
            int depth = 0;
            char quote = '\0';
            int colon = -1;
            for (; i < end; i++)
            {
                char c = _css[i];
                if (quote != '\0')
                {
                    if (c == quote)
                    {
                        quote = '\0';
                    }

                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    quote = c;
                }
                else if (c == '(' || c == '{')
                {
                    depth++;
                }
                else if (c == ')' || c == '}')
                {
                    depth--;
                }
                else if (c == ':' && colon < 0 && depth == 0)
                {
                    colon = i;
                }
                else if (c == ';' && depth <= 0)
                {
                    break;
                }
            }

            if (colon < 0 && _css.IndexOf('{', s, i - s) >= 0)
            {
                // "selector { ... }" inside a rule block: a nested rule, not a malformed declaration.
                _issues.Add(new CssIssue(Diag.CssUnsupported, s, i, "Nested rules are not supported yet; write the nested selector as its own rule"));
                continue;
            }

            if (colon < 0)
            {
                _issues.Add(new CssIssue(Diag.CssSyntax, s, i, "Expected 'property: value' but found '" + _css.Substring(s, i - s).Trim() + "'"));
                continue;
            }

            yield return (_css.Substring(s, colon - s).Trim(), _css.Substring(colon + 1, i - colon - 1), s, colon + 1);
        }
    }

    private int FindTop(int from, char a, char b)
    {
        int depth = 0;
        char quote = '\0';
        for (int i = from; i < _css.Length; i++)
        {
            char c = _css[i];
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c == '"' || c == '\'')
            {
                quote = c;
            }
            else if (c == '(' || c == '[')
            {
                depth++;
            }
            else if (c == ')' || c == ']')
            {
                depth--;
            }
            else if (depth <= 0 && (c == a || c == b))
            {
                return i;
            }
        }

        return -1;
    }

    // Splits a selector list on top-level commas, checks the pseudo-classes and appends the scope attribute to each last compound.
    private string Scope(string prelude, int offset)
    {
        var parts = new List<string>();
        int depth = 0;
        int s = 0;
        for (int i = 0; i < prelude.Length; i++)
        {
            char c = prelude[i];
            if (c == '(' || c == '[')
            {
                depth++;
            }
            else if (c == ')' || c == ']')
            {
                depth--;
            }
            else if (c == ',' && depth == 0)
            {
                parts.Add(prelude.Substring(s, i - s));
                s = i + 1;
            }
        }

        parts.Add(prelude.Substring(s));
        var scoped = new List<string>();
        foreach (string part in parts)
        {
            string sel = part.Trim();
            if (sel.Length == 0)
            {
                _issues.Add(new CssIssue(Diag.CssSyntax, offset, offset + prelude.Length, "Empty selector in a selector list"));
                continue;
            }

            CheckPseudos(sel, offset + prelude.IndexOf(sel, StringComparison.Ordinal));
            scoped.Add(ScopeOne(sel));
        }

        return string.Join(",", scoped);
    }

    private void CheckPseudos(string sel, int offset)
    {
        for (int i = 0; i < sel.Length; i++)
        {
            if (sel[i] == '[')
            {
                int e = sel.IndexOf(']', i);
                i = e < 0 ? sel.Length : e;
                continue;
            }

            if (sel[i] != ':')
            {
                continue;
            }

            bool element = i + 1 < sel.Length && sel[i + 1] == ':';
            int ns = i + (element ? 2 : 1);
            int ne = ns;
            while (ne < sel.Length && (char.IsLetterOrDigit(sel[ne]) || sel[ne] == '-'))
            {
                ne++;
            }

            string name = sel.Substring(ns, ne - ns).ToLowerInvariant();
            bool ok = element ? PseudoElements.Contains(name) : (PseudoClasses.Contains(name) || PseudoElements.Contains(name));
            if (!ok)
            {
                _issues.Add(new CssIssue(Diag.CssUnsupported, offset + i, offset + ne, "Unsupported selector '" + sel.Substring(i, ne - i) + "'; supported pseudo-classes: " + string.Join(", ", PseudoClasses.OrderBy(x => x, StringComparer.Ordinal))));
            }

            i = ne - 1;
        }
    }

    private string ScopeOne(string sel)
    {
        string attr = "[" + _scopeAttr + "]";
        int g = sel.IndexOf(":global(", StringComparison.Ordinal);
        if (g >= 0)
        {
            // :global(x) removes the wrapper and leaves x unscoped.
            return UnwrapGlobal(sel);
        }

        // The subject is the last compound: insert the attribute before a trailing pseudo-element.
        int depth = 0;
        int lastCombinator = -1;
        for (int i = 0; i < sel.Length; i++)
        {
            char c = sel[i];
            if (c == '(' || c == '[')
            {
                depth++;
            }
            else if (c == ')' || c == ']')
            {
                depth--;
            }
            else if (depth == 0 && (char.IsWhiteSpace(c) || c == '>' || c == '+' || c == '~'))
            {
                lastCombinator = i;
            }
        }

        string head = sel.Substring(0, lastCombinator + 1);
        string last = sel.Substring(lastCombinator + 1);
        // The attribute goes before the first pseudo-class or pseudo-element of the subject: ".a:hover" becomes ".a[attr]:hover".
        int pe = -1;
        int d = 0;
        for (int i = 0; i < last.Length && pe < 0; i++)
        {
            char c = last[i];
            if (c == '(' || c == '[')
            {
                d++;
            }
            else if (c == ')' || c == ']')
            {
                d--;
            }
            else if (c == ':' && d == 0)
            {
                pe = i;
            }
        }

        return pe >= 0 ? head + last.Substring(0, pe) + attr + last.Substring(pe) : head + last + attr;
    }

    private static string UnwrapGlobal(string sel)
    {
        var sb = new StringBuilder();
        int i = 0;
        while (i < sel.Length)
        {
            if (string.CompareOrdinal(sel, i, ":global(", 0, 8) == 0)
            {
                int depth = 1;
                int j = i + 8;
                for (; j < sel.Length && depth > 0; j++)
                {
                    if (sel[j] == '(')
                    {
                        depth++;
                    }
                    else if (sel[j] == ')')
                    {
                        depth--;
                    }
                }

                sb.Append(sel, i + 8, j - i - 9);
                i = j;
            }
            else
            {
                sb.Append(sel[i++]);
            }
        }

        return sb.ToString();
    }
}
