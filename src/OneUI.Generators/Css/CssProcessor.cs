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

    /// <summary>Whether an error, not just a warning, was added from <paramref name="from"/> on: an error drops the declaration.</summary>
    public static bool AnyError(List<CssIssue> issues, int from)
    {
        for (int i = from; i < issues.Count; i++)
        {
            if (issues[i].Descriptor.DefaultSeverity == DiagnosticSeverity.Error)
            {
                return true;
            }
        }

        return false;
    }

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

    /// <summary>Where the CSS support pages live; diagnostics name a page there so a developer can reach it from the build output.</summary>
    public static readonly string DocsUrl = Diag.Docs;

    public static bool IsWideKeyword(string word) => WideKeywords.Contains(word.ToLowerInvariant());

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
            issues.Add(new CssIssue(Diag.CssProperty, propStart, propStart + property.Length, property, s is null ? "; the properties it draws are listed in " + CssSupport.DocsUrl + "css-properties.md" : "; did you mean '" + s + "'?"));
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

        if (WideKeywords.Contains(v.ToLowerInvariant()))
        {
            return;
        }

        if (KeywordSets.TryGetValue(name, out HashSet<string>? allowed))
        {
            foreach (string ident in TopLevelIdents(v))
            {
                string lower = ident.ToLowerInvariant();
                if (!allowed.Contains(lower) && !WideKeywords.Contains(lower))
                {
                    int at = v.IndexOf(ident, StringComparison.Ordinal);
                    string expected = "one of: " + string.Join(", ", allowed.OrderBy(k => k, StringComparer.Ordinal));
                    string? near = Nearest(lower, allowed);
                    issues.Add(new CssIssue(Diag.CssValue, vs + at, vs + at + ident.Length, ident, property, near is null ? expected : expected + "; did you mean '" + near + "'?"));
                    return;
                }
            }
        }

        // The property's whole value definition, from the engine's table: lengths, numbers, colours, functions and the rest.
        if (CssValueSyntax.CheckProperty(name, v) == CssOutcome.NoMatch)
        {
            string syntax = CssValueSyntax.DefinitionOf(name) ?? "";
            var words = CssValueSyntax.KeywordsOf(name).Where(k => !k.StartsWith("-", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
            string keywords = words.Count == 0 ? "" : "; keywords: " + string.Join(", ", words.Take(14)) + (words.Count > 14 ? ", ..." : "");
            string expected = "a value matching '" + (syntax.Length > 200 ? syntax.Substring(0, 200) + "..." : syntax) + "' (CSS value syntax" + keywords + ")";
            string? hint = ValueHint(name, v);
            issues.Add(new CssIssue(Diag.CssValue, vs, vs + v.Length, v, property, hint is null ? expected : expected + "; " + hint));
        }
        else if (CssValueSyntax.EasingOutOfRange(v) is { } easing)
        {
            int at = vs + v.IndexOf(easing, StringComparison.Ordinal);
            issues.Add(new CssIssue(Diag.CssValueWarning, at, at + easing.Length, easing, property,
                "cubic-bezier() with x coordinates from 0 to 1, or steps() with at least one step (two with jump-none); the browser drops this declaration"));
        }
    }

    // The nearest keyword within two edits, so a typo reads as "did you mean 'sticky'?".
    private static string? Nearest(string word, IEnumerable<string> candidates)
    {
        string? best = null;
        int bestDistance = Math.Min(3, word.Length / 2 + 1);
        foreach (string c in candidates)
        {
            int d = Distance(word, c);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = c;
            }
        }

        return best;
    }

    // What most likely went wrong in a value the grammar rejected: a misspelled keyword, a bad hex colour, an unknown unit.
    private static string? ValueHint(string property, string value)
    {
        List<Cv>? tokens = CssValueTokens.Parse(value);
        if (tokens is null)
        {
            return null;
        }

        HashSet<string>? keywords = null;
        foreach (Cv t in tokens)
        {
            switch (t.Kind)
            {
                case CvKind.Ident:
                    keywords ??= CssValueSyntax.KeywordsOf(property);
                    string lower = t.Text.ToLowerInvariant();
                    if (keywords.Count > 0 && !keywords.Contains(lower) && Nearest(lower, keywords) is { } near)
                    {
                        return "did you mean '" + near + "'?";
                    }

                    break;
                case CvKind.Hash when !CssValueSyntax.IsHexColor(t.Text):
                    return "'#" + t.Text + "' is not a hex colour; write #rgb, #rgba, #rrggbb or #rrggbbaa";
                case CvKind.Dimension when !CssValueSyntax.IsUnit(t.Unit):
                    return "'" + t.Unit + "' is not a CSS unit";
            }
        }

        return null;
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
    // The names come from the engine's selector parser (tools/css-table); ":global" is ours and takes a selector. Single-colon spellings of
    // ::before, ::after, ::first-line and ::first-letter are the legacy syntax (CSS Pseudo-Elements 4, compatibility syntax).
    private static readonly HashSet<string> PseudoClasses = new HashSet<string>(CssSupport.PseudoClasses, StringComparer.Ordinal);
    private static readonly HashSet<string> FunctionalPseudoClasses = new HashSet<string>(CssSupport.FunctionalPseudoClasses, StringComparer.Ordinal) { "global" };
    private static readonly HashSet<string> PseudoElements = new HashSet<string>(CssSupport.PseudoElements, StringComparer.Ordinal);
    private static readonly HashSet<string> LegacyPseudoElements = new HashSet<string>(StringComparer.Ordinal) { "before", "after", "first-line", "first-letter" };

    // After a pseudo-element only the user-action pseudo-classes may follow (Selectors 4 section 3.6).
    private static readonly HashSet<string> AfterPseudoElement = new HashSet<string>(StringComparer.Ordinal)
    {
        "hover", "active", "focus", "focus-visible", "focus-within", "target", "target-within",
    };

    private static readonly HashSet<string> ScrollButtonDirections = new HashSet<string>(CssSupport.ScrollButtonDirections, StringComparer.Ordinal);

    // Pseudo-classes whose argument is a selector list.
    private static readonly HashSet<string> SelectorArguments = new HashSet<string>(StringComparer.Ordinal) { "not", "is", "where", "has", "global" };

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

            if (!CssIssue.AnyError(local, 0))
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
                if (stmt.StartsWith("@", StringComparison.Ordinal) && AtName(stmt).Equals("@layer", StringComparison.OrdinalIgnoreCase) && stmt.Length > "@layer".Length)
                {
                    // "@layer a, b;" orders the layers (CSS Cascade 5 section 6.4.2).
                    _out.Append(stmt).Append(';');
                }
                else
                {
                    _issues.Add(new CssIssue(Diag.CssUnsupported, preStart, end, stmt.StartsWith("@", StringComparison.Ordinal)
                        ? "'" + AtName(stmt) + "' is not supported in a component stylesheet; put it in the app's global styles"
                        : "Expected a rule block '{ ... }' after '" + stmt + "'"));
                }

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

            StyleRule(prelude, preStart, null);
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
        int at = preStart + (prelude.Length - prelude.TrimStart().Length);
        int endAt = preStart + prelude.TrimEnd().Length;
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
            case "@container":
                CheckContainer(trimmed, at, endAt);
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
                Block(preStart, descriptors: FontFaceDescriptors);
                _out.Append('}');
                break;
            case "@property":
                PropertyRule(trimmed, at, endAt, preStart);
                break;
            case "@counter-style":
                if (!IsRuleName(trimmed.Substring(name.Length)))
                {
                    _issues.Add(new CssIssue(Diag.CssRule, at, endAt, "'@counter-style' takes one name, for example '@counter-style thumbs { ... }'"));
                }

                _out.Append(trimmed).Append('{');
                Block(preStart, descriptors: CounterStyleDescriptors);
                _out.Append('}');
                break;
            case "@scope":
                _issues.Add(new CssIssue(Diag.CssUnsupported, at, endAt, "'@scope' is not supported: the renderer parses it but never applies its rules. Component styles are already scoped to the component, so write the selector as a descendant selector instead"));
                SkipBlock();
                break;
            case "@starting-style":
                _issues.Add(new CssIssue(Diag.CssUnsupported, at, endAt, "'@starting-style' is not supported: the renderer does not start transitions from it, so its rules would never apply. Set the starting values with a class the component adds on the next frame"));
                SkipBlock();
                break;
            default:
                _issues.Add(new CssIssue(Diag.CssUnsupported, at, endAt,
                    "'" + name + "' is not supported in a component stylesheet; use @media, @supports, @container, @layer, @keyframes, @font-face, @property or @counter-style"));
                SkipBlock();
                break;
        }
    }

    private void CheckContainer(string trimmed, int at, int endAt)
    {
        string? problem = CssContainerQuery.Check(trimmed.Substring("@container".Length));
        if (problem is not null)
        {
            _issues.Add(new CssIssue(Diag.CssContainer, at, endAt, problem));
        }
    }

    private static bool IsRuleName(string text)
    {
        string t = text.Trim();
        if (t.Length == 0)
        {
            return false;
        }

        foreach (char c in t)
        {
            if (!(char.IsLetterOrDigit(c) || c == '-' || c == '_'))
            {
                return false;
            }
        }

        return !CssSupport.IsWideKeyword(t) && !t.Equals("none", StringComparison.OrdinalIgnoreCase);
    }

    private static readonly HashSet<string> CounterStyleDescriptors = new(StringComparer.Ordinal)
    {
        "system", "symbols", "additive-symbols", "negative", "prefix", "suffix", "range", "pad", "speak-as", "fallback",
    };

    private static readonly HashSet<string> PropertyDescriptors = new(StringComparer.Ordinal) { "syntax", "inherits", "initial-value" };

    // @property --name { syntax: "<length>"; inherits: false; initial-value: 0px } (CSS Properties and Values 1 section 2.1). The renderer
    // drops a rule with a bad name or descriptor without a word, so each mistake is reported here instead.
    private void PropertyRule(string trimmed, int at, int endAt, int preStart)
    {
        string name = trimmed.Substring("@property".Length).Trim();
        if (!name.StartsWith("--", StringComparison.Ordinal) || name.Length < 3 || name.Any(c => !(char.IsLetterOrDigit(c) || c == '-' || c == '_')))
        {
            _issues.Add(new CssIssue(Diag.CssRule, at, endAt, "'@property' takes a custom property name starting with '--', for example '@property --accent { ... }'"));
        }

        _out.Append(trimmed).Append('{');
        int before = _issues.Count;
        string? syntax = null;
        string? inherits = null;
        bool hasInitial = false;
        int start = _i;
        Block(preStart, descriptors: PropertyDescriptors, onDeclaration: (prop, value, ps) =>
        {
            string v = value.Trim();
            switch (prop.Trim().ToLowerInvariant())
            {
                case "syntax":
                    syntax = v;
                    if (v.Length < 2 || (v[0] != '"' && v[0] != '\'') || v[v.Length - 1] != v[0])
                    {
                        _issues.Add(new CssIssue(Diag.CssRule, ps, ps + prop.Length, "'syntax' takes a quoted string such as \"<length>\" or \"*\""));
                    }

                    break;
                case "inherits":
                    inherits = v;
                    if (v != "true" && v != "false")
                    {
                        _issues.Add(new CssIssue(Diag.CssRule, ps, ps + prop.Length, "'inherits' is 'true' or 'false', not '" + v + "'"));
                    }

                    break;
                case "initial-value":
                    hasInitial = true;
                    break;
            }
        });
        _out.Append('}');
        if (_issues.Count == before)
        {
            if (syntax is null)
            {
                _issues.Add(new CssIssue(Diag.CssRule, at, endAt, "'@property' needs a 'syntax' descriptor, for example syntax: \"<length>\""));
            }

            if (inherits is null)
            {
                _issues.Add(new CssIssue(Diag.CssRule, at, endAt, "'@property' needs an 'inherits' descriptor: 'inherits: true' or 'inherits: false'"));
            }

            if (!hasInitial && syntax is not null && syntax.Trim('"', '\'') != "*")
            {
                _issues.Add(new CssIssue(Diag.CssRule, at, endAt, "'@property' needs an 'initial-value' descriptor unless its syntax is \"*\""));
            }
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

    // Reads declarations up to the matching '}' and writes the valid ones. Used for keyframe blocks and for rules that hold descriptors
    // (@font-face, @property, @counter-style); style rules go through BlockContent, which also takes nested rules.
    private void Block(int errorAt, HashSet<string>? descriptors = null, Action<string, string, int>? onDeclaration = null)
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
                _issues.Add(new CssIssue(Diag.CssUnsupported, ps, ps + prop.Length, "Nested rules can only be written inside a style rule"));
                continue;
            }

            if (descriptors is not null)
            {
                // Descriptors (CSS Fonts 4 section 4 for @font-face, CSS Properties and Values 1 for @property, CSS Counter Styles 3 for
                // @counter-style) are not element properties and have their own lists.
                if (descriptors.Contains(prop.Trim().ToLowerInvariant()) && value.Trim().Length > 0 && CssSupport.Balanced(value.Trim()))
                {
                    _out.Append(prop.Trim()).Append(':').Append(value.Trim()).Append(';');
                    onDeclaration?.Invoke(prop, value, ps);
                }
                else
                {
                    _issues.Add(new CssIssue(Diag.CssProperty, ps, ps + prop.Length, prop, "; this rule takes " + string.Join(", ", descriptors.OrderBy(x => x, StringComparer.Ordinal))));
                }

                continue;
            }

            int before = _issues.Count;
            CssSupport.CheckDeclaration(prop, value, ps, vs, _issues);
            if (!CssIssue.AnyError(_issues, before))
            {
                _out.Append(prop.Trim()).Append(':').Append(value.Trim()).Append(';');
            }
        }

        _i = Math.Min(j + 1, _css.Length);
    }

    /// <summary>The selectors a style rule resolves to, once its parent rules are substituted for <c>&amp;</c>, and what its subject is.</summary>
    private sealed class StyleScope
    {
        public List<string> Resolved = new();
        public string Scoped = string.Empty;
        public List<string>? Pseudos;
        public bool Emitted;
    }

    // A style rule, top level or nested (CSS Nesting 1). Nesting is flattened here: each nested selector is resolved against its parent's
    // and then scoped like any other, so the scope attribute lands on the element the resolved selector styles (the last compound), not on
    // the parents. Declarations that follow a nested rule become their own rule after it, which keeps the cascade order the nesting
    // specification gives them. Flat output also means the page needs no nesting support from the engine.
    private void StyleRule(string prelude, int preStart, StyleScope? parent)
    {
        var scope = new StyleScope();
        var subjects = new List<string>();
        foreach (string part in SplitTop(prelude, ','))
        {
            string sel = part.Trim();
            if (sel.Length == 0)
            {
                _issues.Add(new CssIssue(Diag.CssSyntax, preStart, preStart + prelude.Length, "Empty selector in a selector list"));
                continue;
            }

            int offset = preStart + prelude.IndexOf(sel, StringComparison.Ordinal);
            string? subject = CheckSelector(sel, offset, nested: false);
            if (subject is not null && !subjects.Contains(subject))
            {
                subjects.Add(subject);
            }

            scope.Resolved.Add(Resolve(sel, offset, parent));
        }

        if (subjects.Count == 0 && parent?.Pseudos is not null)
        {
            subjects.AddRange(parent.Pseudos);
        }

        scope.Pseudos = subjects.Count > 0 ? subjects : null;
        scope.Scoped = string.Join(",", scope.Resolved.Select(ScopeOne));
        if (parent is not null)
        {
            parent.Emitted = true;
        }

        BlockContent(scope);
    }

    // Reads the body of a style rule (or of a group at-rule inside one) up to its closing brace: declarations, nested style rules and nested
    // group at-rules, in order.
    private void BlockContent(StyleScope scope)
    {
        int errorAt = _i - 1; // the opening brace, which an unclosed block is reported at
        var decls = new StringBuilder();
        while (true)
        {
            Skip();
            while (_i < _css.Length && _css[_i] == ';')
            {
                _i++;
                Skip();
            }

            if (_i >= _css.Length)
            {
                _issues.Add(new CssIssue(Diag.CssSyntax, errorAt, Math.Min(errorAt + 1, _css.Length), "Missing '}' for this rule"));
                Flush(scope, decls, final: true);
                return;
            }

            if (_css[_i] == '}')
            {
                _i++;
                Flush(scope, decls, final: true);
                return;
            }

            int s = _i;
            int stop = FindItemEnd(s);
            char at = stop < _css.Length ? _css[stop] : '\0';
            string head = _css.Substring(s, stop - s);
            string trimmed = head.TrimStart();
            if (at == '{' && !IsCustomPropertyStart(trimmed))
            {
                Flush(scope, decls);
                _i = stop + 1;
                if (trimmed.StartsWith("@", StringComparison.Ordinal))
                {
                    NestedAtRule(head, s, scope);
                }
                else
                {
                    StyleRule(head, s, scope);
                }

                continue;
            }

            if (trimmed.StartsWith("@", StringComparison.Ordinal))
            {
                _issues.Add(new CssIssue(Diag.CssUnsupported, s, stop, "'" + AtName(trimmed.TrimEnd()) + "' needs a block here, or belongs outside the rule"));
                _i = at == '\0' ? _css.Length : stop + 1;
                continue;
            }

            // A declaration: it ends at ';' or at the rule's closing brace, and may hold balanced braces (a custom property's value).
            int end = FindDeclarationEnd(s);
            int colon = FindColon(s, end);
            string text = _css.Substring(s, end - s);
            _i = end < _css.Length && _css[end] == ';' ? end + 1 : end;
            if (colon < 0)
            {
                _issues.Add(new CssIssue(Diag.CssSyntax, s, end, "Expected 'property: value' but found '" + text.Trim() + "'"));
                continue;
            }

            string prop = _css.Substring(s, colon - s).Trim();
            string value = _css.Substring(colon + 1, end - colon - 1);
            int before = _issues.Count;
            CssSupport.CheckDeclaration(prop, value, s, colon + 1, _issues);
            if (!CssIssue.AnyError(_issues, before) && scope.Pseudos is not null)
            {
                foreach (string pe in scope.Pseudos)
                {
                    if (!PseudoElementProperties.Allows(pe, prop))
                    {
                        _issues.Add(new CssIssue(Diag.CssPseudoProperty, s, s + prop.Length, prop.Trim(), "::" + pe, PseudoElementProperties.Describe(pe)));
                        break;
                    }
                }
            }

            if (!CssIssue.AnyError(_issues, before))
            {
                decls.Append(prop).Append(':').Append(value.Trim()).Append(';');
            }
        }
    }

    // Writes the declarations gathered so far as one rule. A rule with nothing in it at all is still written once (as it was before
    // nesting), but one whose content was all nested rules is not: it would be an empty rule in front of them.
    private void Flush(StyleScope scope, StringBuilder decls, bool final = false)
    {
        if (decls.Length == 0 && (!final || scope.Emitted))
        {
            return;
        }

        _out.Append(scope.Scoped).Append('{').Append(decls).Append('}');
        decls.Clear();
        scope.Emitted = true;
    }

    // A group at-rule inside a style rule (CSS Nesting 1 section 3.2): its declarations apply to the parent's selector, and the rules
    // nested in it nest under the parent as well.
    private void NestedAtRule(string head, int s, StyleScope parent)
    {
        string trimmed = head.Trim();
        string name = AtName(trimmed).ToLowerInvariant();
        int at = s + (head.Length - head.TrimStart().Length);
        int endAt = s + head.TrimEnd().Length;
        if (name is "@media" or "@supports" or "@layer" or "@container")
        {
            if (name == "@container")
            {
                CheckContainer(trimmed, at, endAt);
            }

            parent.Emitted = true;
            _out.Append(trimmed).Append('{');
            var inner = new StyleScope { Resolved = parent.Resolved, Scoped = parent.Scoped, Pseudos = parent.Pseudos };
            BlockContent(inner);
            _out.Append('}');
            return;
        }

        string why = name switch
        {
            "@scope" => "'@scope' is not supported: the renderer parses it but never applies its rules",
            "@starting-style" => "'@starting-style' is not supported: the renderer does not start transitions from it",
            _ => "'" + name + "' cannot be nested inside a style rule; nest @media, @supports, @container or @layer, or move it out of the rule",
        };
        _issues.Add(new CssIssue(Diag.CssUnsupported, at, endAt, why));
        SkipBlock();
    }

    // ---- nesting: resolving a selector against its parent rule ----

    private string Resolve(string sel, int offset, StyleScope? parent)
    {
        List<int> amps = Ampersands(sel);
        if (parent is null)
        {
            if (amps.Count > 0)
            {
                _issues.Add(new CssIssue(Diag.CssUnsupported, offset + amps[0], offset + amps[0] + 1, "'&' stands for the parent rule's selector and there is no parent rule here; write the selector without it, or nest this rule inside another"));
            }

            return sel;
        }

        if (amps.Count == 0)
        {
            if (parent.Pseudos is not null)
            {
                _issues.Add(new CssIssue(Diag.CssUnsupported, offset, offset + sel.Length, "A rule nested under a pseudo-element has to start from '&', for example '&:hover'"));
                return sel;
            }

            // Relative selector: the parent comes first, joined with the combinator the selector starts with, or a descendant combinator.
            return ParentSelector(parent) + " " + sel;
        }

        string wrapped = AmpersandText(parent);
        var sb = new StringBuilder();
        int from = 0;
        foreach (int a in amps)
        {
            // At the start of the selector '&' can be the parent as written: whatever follows attaches to the parent's last compound, which
            // is what :is(parent) followed by the same text would match. Anywhere else the wrapper keeps the parent one compound.
            string amp = a == 0 && parent.Resolved.Count == 1 ? parent.Resolved[0] : wrapped;
            sb.Append(sel, from, a - from).Append(amp);
            from = a + 1;
        }

        return sb.Append(sel, from, sel.Length - from).ToString();
    }

    private static string ParentSelector(StyleScope parent) =>
        parent.Resolved.Count == 1 ? parent.Resolved[0] : ":is(" + string.Join(", ", parent.Resolved) + ")";

    // '&' is the parent's selector as one compound (CSS Nesting 1 section 3.1: it behaves as :is(parent)). A parent that is a single class,
    // id, attribute or pseudo-class compound is substituted as written, which is the same thing without the wrapper; any other parent is
    // wrapped, so '.x &' and '& > b' still mean what they say when the parent is "div" or "a b".
    private static string AmpersandText(StyleScope parent)
    {
        if (parent.Resolved.Count == 1 && IsSingleCompound(parent.Resolved[0]))
        {
            return parent.Resolved[0];
        }

        return parent.Pseudos is not null && parent.Resolved.Count == 1 ? parent.Resolved[0] : ":is(" + string.Join(", ", parent.Resolved) + ")";
    }

    private static bool IsSingleCompound(string sel)
    {
        if (sel.Length == 0 || !(sel[0] == '.' || sel[0] == '#' || sel[0] == '[' || sel[0] == ':'))
        {
            return false;
        }

        int depth = 0;
        foreach (char c in sel)
        {
            if (c == '(' || c == '[')
            {
                depth++;
            }
            else if (c == ')' || c == ']')
            {
                depth--;
            }
            else if (depth == 0 && (char.IsWhiteSpace(c) || c == '>' || c == '+' || c == '~' || c == ','))
            {
                return false;
            }
        }

        return true;
    }

    // Offsets of every '&' that is a nesting selector: not inside a string or an attribute selector.
    private static List<int> Ampersands(string sel)
    {
        var list = new List<int>();
        char quote = '\0';
        int bracket = 0;
        for (int i = 0; i < sel.Length; i++)
        {
            char c = sel[i];
            if (quote != '\0')
            {
                if (c == '\\')
                {
                    i++;
                }
                else if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c == '"' || c == '\'')
            {
                quote = c;
            }
            else if (c == '[')
            {
                bracket++;
            }
            else if (c == ']')
            {
                bracket--;
            }
            else if (c == '&' && bracket == 0)
            {
                list.Add(i);
            }
        }

        return list;
    }

    private static readonly char[] Blanks = { ' ', '\t', '\r', '\n' };

    // "--name: { ... }": a custom property whose value holds braces, not a nested rule.
    private static bool IsCustomPropertyStart(string trimmed)
    {
        int colon = trimmed.IndexOf(':');
        if (!trimmed.StartsWith("--", StringComparison.Ordinal) || colon < 0)
        {
            return false;
        }

        string name = trimmed.Substring(0, colon).Trim();
        return name.Length > 2 && name.IndexOfAny(Blanks) < 0;
    }

    // The first ';', '{' or '}' outside parentheses, brackets and strings, or the end of the text.
    private int FindItemEnd(int from)
    {
        int depth = 0;
        char quote = '\0';
        for (int i = from; i < _css.Length; i++)
        {
            char c = _css[i];
            if (quote != '\0')
            {
                if (c == '\\')
                {
                    i++;
                }
                else if (c == quote)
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
            else if (depth <= 0 && (c == ';' || c == '{' || c == '}'))
            {
                return i;
            }
        }

        return _css.Length;
    }

    // The ';' that ends a declaration, or the '}' that closes its rule; braces inside the value (a custom property) are balanced first.
    private int FindDeclarationEnd(int from)
    {
        int depth = 0;
        int braces = 0;
        char quote = '\0';
        for (int i = from; i < _css.Length; i++)
        {
            char c = _css[i];
            if (quote != '\0')
            {
                if (c == '\\')
                {
                    i++;
                }
                else if (c == quote)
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
            else if (c == '{')
            {
                braces++;
            }
            else if (c == '}')
            {
                if (braces == 0 && depth <= 0)
                {
                    return i;
                }

                braces--;
            }
            else if (c == ';' && depth <= 0 && braces == 0)
            {
                return i;
            }
        }

        return _css.Length;
    }

    private int FindColon(int from, int to)
    {
        int depth = 0;
        char quote = '\0';
        for (int i = from; i < to; i++)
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
            else if (c == ':' && depth <= 0)
            {
                return i;
            }
        }

        return -1;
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
                _issues.Add(new CssIssue(Diag.CssUnsupported, s, i, "Nested rules can only be written inside a style rule"));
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

    // Splits text on top-level occurrences of a separator (not inside parentheses or brackets).
    private static List<string> SplitTop(string text, char separator)
    {
        var parts = new List<string>();
        int depth = 0;
        int s = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '(' || c == '[')
            {
                depth++;
            }
            else if (c == ')' || c == ']')
            {
                depth--;
            }
            else if (c == separator && depth == 0)
            {
                parts.Add(text.Substring(s, i - s));
                s = i + 1;
            }
        }

        parts.Add(text.Substring(s));
        return parts;
    }

    // Checks every pseudo-class and pseudo-element of one complex selector, and those inside :not(), :is(), :where(), :has() and
    // :nth-child(... of S). Returns the pseudo-element the selector styles (its subject), or null when it styles an element.
    private string? CheckSelector(string sel, int offset, bool nested)
    {
        string? subject = null;
        int subjectEnd = 0;
        for (int i = 0; i < sel.Length; i++)
        {
            char c = sel[i];
            if (c == '[')
            {
                int e = sel.IndexOf(']', i);
                i = e < 0 ? sel.Length : e;
                continue;
            }

            if (c == '(')
            {
                // A parenthesis that is not a pseudo-class argument (for example inside an attribute value) holds no selector.
                i = MatchParen(sel, i);
                continue;
            }

            if (c != ':')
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
            bool functional = ne < sel.Length && sel[ne] == '(';
            int close = functional ? MatchParen(sel, ne) : ne - 1;
            string written = sel.Substring(i, Math.Min(close + 1, sel.Length) - i);
            int at = offset + i;
            int end = offset + ne;

            if (element || (!functional && LegacyPseudoElements.Contains(name)))
            {
                if (nested)
                {
                    _issues.Add(new CssIssue(Diag.CssUnsupported, at, end, "A pseudo-element ('" + sel.Substring(i, ne - i) + "') cannot appear inside a selector argument"));
                }
                else if (functional && name == "scroll-button")
                {
                    // CSS Overflow 5 section 3.1: ::scroll-button( <direction> | * ).
                    string direction = sel.Substring(ne + 1, Math.Max(0, close - ne - 1)).Trim().ToLowerInvariant();
                    if (!ScrollButtonDirections.Contains(direction))
                    {
                        _issues.Add(new CssIssue(Diag.CssUnsupported, at, offset + close + 1, "'" + direction + "' is not a ::scroll-button() direction; use " + string.Join(", ", ScrollButtonDirections.OrderBy(x => x, StringComparer.Ordinal))));
                    }
                    else if (subject is not null)
                    {
                        _issues.Add(new CssIssue(Diag.CssUnsupported, at, end, "'::" + subject + "' cannot be followed by '::scroll-button()'; only '::before::marker' and '::after::marker' chain pseudo-elements"));
                    }
                    else
                    {
                        subject = "scroll-button";
                        subjectEnd = close + 1;
                    }

                    i = close;
                    continue;
                }
                else if (!PseudoElements.Contains(name) || functional)
                {
                    _issues.Add(new CssIssue(Diag.CssUnsupported, at, end, "Unsupported pseudo-element '" + sel.Substring(i, ne - i) + "'; supported: " + string.Join(", ", PseudoElements.OrderBy(x => x, StringComparer.Ordinal).Select(x => "::" + x)) + ", ::scroll-button(<direction>)"));
                }
                else if (subject is not null && !((subject is "before" or "after") && name == "marker"))
                {
                    _issues.Add(new CssIssue(Diag.CssUnsupported, at, end, "'::" + subject + "' cannot be followed by '::" + name + "'; only '::before::marker' and '::after::marker' chain pseudo-elements"));
                }
                else
                {
                    subject = name;
                    subjectEnd = ne;
                }

                i = ne - 1;
                continue;
            }

            if (!functional && name == "target-current")
            {
                // CSS Overflow 5 section 3.3.1: a scroll marker, or an element a scroll-target-group: auto container makes into one. It does
                // not follow any other pseudo-element.
                if (subject is not null && subject != "scroll-marker")
                {
                    _issues.Add(new CssIssue(Diag.CssUnsupported, at, end, "':target-current' cannot follow '::" + subject + "'; use it on an element or after '::scroll-marker'"));
                }
            }
            else if (!functional && subject == "scroll-button" && name is "enabled" or "disabled")
            {
                // CSS Overflow 5 section 3.4: a scroll button is :disabled when its container cannot scroll that way.
            }
            else if (functional ? !FunctionalPseudoClasses.Contains(name) : !PseudoClasses.Contains(name))
            {
                bool known = functional ? PseudoClasses.Contains(name) : FunctionalPseudoClasses.Contains(name);
                string why = known
                    ? (functional ? "':" + name + "' takes no argument" : "':" + name + "' needs an argument: ':" + name + "(...)'")
                    : "Unsupported selector '" + sel.Substring(i, ne - i) + "'; supported pseudo-classes: " + string.Join(", ", PseudoClasses.Concat(FunctionalPseudoClasses).OrderBy(x => x, StringComparer.Ordinal));
                _issues.Add(new CssIssue(Diag.CssUnsupported, at, end, why));
            }
            else if (subject is not null && !AfterPseudoElement.Contains(name) && !nested)
            {
                _issues.Add(new CssIssue(Diag.CssUnsupported, at, end, "':" + name + "' cannot follow '::" + subject + "'; only " + string.Join(", ", AfterPseudoElement.OrderBy(x => x, StringComparer.Ordinal).Select(x => ":" + x)) + " can"));
            }
            else if (functional && SelectorArguments.Contains(name))
            {
                CheckArguments(sel, ne + 1, close, offset, nested: name != "global");
            }
            else if (functional && name.StartsWith("nth-", StringComparison.Ordinal))
            {
                // ":nth-child(2n+1 of .a)": the part after "of" is a selector list.
                int of = sel.IndexOf(" of ", ne, Math.Max(0, close - ne), StringComparison.Ordinal);
                if (of >= 0)
                {
                    CheckArguments(sel, of + 4, close, offset, nested: true);
                }
            }

            i = functional ? close : ne - 1;
        }

        if (subject is not null)
        {
            CheckNothingFollows(sel, subjectEnd, offset, subject);
        }

        return subject;
    }

    // A pseudo-element is only allowed in the last compound selector (Selectors 4 section 3.6): it has no descendants or siblings.
    private void CheckNothingFollows(string sel, int from, int offset, string subject)
    {
        for (int i = from; i < sel.Length; i++)
        {
            char c = sel[i];
            if (c == '(')
            {
                i = MatchParen(sel, i);
            }
            else if (c == '[')
            {
                int e = sel.IndexOf(']', i);
                i = e < 0 ? sel.Length : e;
            }
            else if (c == '/' && i + 1 < sel.Length && sel[i + 1] == '*')
            {
                int e = sel.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = e < 0 ? sel.Length : e + 1;
            }
            else if (c is '>' or '+' or '~' || (char.IsWhiteSpace(c) && HasMoreSelector(sel, i)))
            {
                _issues.Add(new CssIssue(Diag.CssUnsupportedWarning, offset + i, offset + sel.Length, "Nothing can be selected after '::" + subject + "': a pseudo-element has no descendants or siblings, so this selector matches nothing"));
                return;
            }
        }
    }

    // Whether anything but white space and comments follows.
    private static bool HasMoreSelector(string sel, int from)
    {
        for (int i = from; i < sel.Length; i++)
        {
            if (sel[i] == '/' && i + 1 < sel.Length && sel[i + 1] == '*')
            {
                int close = sel.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = close < 0 ? sel.Length : close + 1;
            }
            else if (!char.IsWhiteSpace(sel[i]))
            {
                return true;
            }
        }

        return false;
    }

    private void CheckArguments(string sel, int from, int to, int offset, bool nested)
    {
        int depth = 0;
        int s = from;
        for (int i = from; i <= to && i <= sel.Length; i++)
        {
            char c = i < to ? sel[i] : ',';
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
                string item = sel.Substring(s, i - s);
                int lead = item.Length - item.TrimStart().Length;
                if (item.Trim().Length > 0)
                {
                    CheckSelector(item.Trim(), offset + s + lead, nested);
                }

                s = i + 1;
            }
        }
    }

    // The index of the ')' that closes the '(' at <paramref name="open"/>, or the last index when it never closes.
    private static int MatchParen(string sel, int open)
    {
        int depth = 0;
        char quote = '\0';
        for (int i = open; i < sel.Length; i++)
        {
            char c = sel[i];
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
            else if (c == '(')
            {
                depth++;
            }
            else if (c == ')' && --depth == 0)
            {
                return i;
            }
        }

        return sel.Length - 1;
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
