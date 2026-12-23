using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OneUI.Generators.Css;

/// <summary>What a value check decided. <see cref="Unknown"/> is never an error: the matcher does not model every type, and a gap must not reject a valid declaration.</summary>
internal enum CssOutcome
{
    Match,
    NoMatch,
    Unknown,
}

/// <summary>
/// Checks a declaration's value against the property's value definition (CSS Values 4 section 2): keywords, <c>&lt;type&gt;</c>
/// references, juxtaposition, <c>|</c>, <c>||</c>, <c>&amp;&amp;</c>, brackets, the multipliers <c>? * + # {A,B} !</c>, functions and
/// <c>&lt;'property'&gt;</c> references. The definitions come from the style engine's property table (<c>CssGrammar.g.cs</c>); the matcher
/// carries, for each part of the grammar, the set of input positions reachable after it, so its cost is bounded by the grammar's size
/// times the input's and nothing recurses over the input. A type it has no definition for matches one component value and the answer
/// is then <see cref="CssOutcome.Unknown"/> unless the value matches anyway.
/// </summary>
internal static class CssValueSyntax
{
    private const int MaxComponents = 2048;
    private const int MaxSteps = 400_000;
    private const int MaxGrammarLength = 1024;
    private const int MaxAndOrKids = 10;
    private const int MaxRefDepth = 16;
    private const int MaxNesting = 24;

    // Functions whose result replaces part of the value before it is checked (CSS Values 5 arbitrary substitution functions, and the
    // ones that choose among values). What stands in their place is unknown at build time, so a value holding one anywhere passes.
    private static readonly HashSet<string> SubstitutionFunctions = new HashSet<string>(StringComparer.Ordinal)
    {
        "attr", "env", "if", "first-valid", "inherit", "toggle", "random", "random-item", "sibling-index", "sibling-count", "var",
    };

    private static readonly HashSet<string> MathFunctions = new HashSet<string>(StringComparer.Ordinal)
    {
        "calc", "min", "max", "clamp", "round", "mod", "rem", "sin", "cos", "tan", "asin", "acos", "atan", "atan2", "pow", "sqrt", "hypot", "log", "exp", "abs", "sign",
    };

    // Functions the type checks do not model: where a type rejects one of these, the answer is "unknown", not "no".
    private static readonly HashSet<string> OpaqueFunctions = new HashSet<string>(StringComparer.Ordinal)
    {
        "calc-size", "anchor", "anchor-size", "mix", "progress", "light-dark", "contrast-color",
    };

    private static readonly HashSet<string> ColorFunctions = new HashSet<string>(StringComparer.Ordinal)
    {
        "rgb", "rgba", "hsl", "hsla", "hwb", "lab", "lch", "oklab", "oklch", "color", "color-mix", "light-dark", "contrast-color",
    };

    private static readonly HashSet<string> WideKeywords = new HashSet<string>(StringComparer.Ordinal) { "inherit", "initial", "unset", "revert", "revert-layer" };

    private static readonly Dictionary<string, string> PropertyDefinitions = BuildMap(CssGrammar.Properties);
    private static readonly Dictionary<string, string> TypeDefinitions = BuildMap(CssGrammar.Types);
    private static readonly Dictionary<string, string> UnitDimensions = BuildMap(CssGrammar.Units);
    private static readonly HashSet<string> ColorKeywords = BuildColorKeywords();

    private static readonly char[] SChars = { 's', 'S' };
    private static readonly char[] Comma = { ',' };

    private static readonly ConcurrentDictionary<string, GNode?> Cache = new ConcurrentDictionary<string, GNode?>(StringComparer.Ordinal);

    private static Dictionary<string, string> BuildMap((string, string)[] pairs)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string k, string v) in pairs)
        {
            d[k] = v;
        }

        return d;
    }

    private static HashSet<string> BuildColorKeywords()
    {
        var s = new HashSet<string>(StringComparer.Ordinal) { "currentcolor", "transparent" };
        foreach (string n in CssGrammar.ColorNames)
        {
            s.Add(n);
        }

        foreach (string n in CssGrammar.SystemColors)
        {
            s.Add(n);
        }

        return s;
    }

    /// <summary>The value definition of a property, or null when the engine's table has none for it.</summary>
    public static string? DefinitionOf(string property) => PropertyDefinitions.TryGetValue(property, out string? d) ? d : null;

    /// <summary>Checks <paramref name="value"/> (no <c>!important</c>) against the value definition of <paramref name="property"/>.</summary>
    public static CssOutcome CheckProperty(string property, string value)
    {
        string? syntax = DefinitionOf(property);
        return syntax is null ? CssOutcome.Unknown : Check(syntax, value);
    }

    /// <summary>Checks <paramref name="value"/> against a value definition written in CSS Values 4 syntax.</summary>
    public static CssOutcome Check(string syntax, string value)
    {
        if (syntax.Length > MaxGrammarLength)
        {
            return CssOutcome.Unknown;
        }

        GNode? g = Cache.GetOrAdd(syntax, static s => Parse(s));
        List<Cv>? values = CssValueTokens.Parse(value);
        if (g is null || values is null || HasSubstitution(values))
        {
            return CssOutcome.Unknown;
        }

        if (values.Count == 1 && values[0].Kind == CvKind.Ident && WideKeywords.Contains(values[0].Text.ToLowerInvariant()))
        {
            return CssOutcome.Match;
        }

        return new Matcher().Run(g, values);
    }

    /// <summary>True when the value holds a function whose result is only known at run time.</summary>
    /// <summary>The first cubic-bezier() or steps() in a value whose numbers are out of range, as written; null when there is none.</summary>
    public static string? EasingOutOfRange(string value) => CssValueTokens.Parse(value) is { } values ? FirstBadEasing(value, values) : null;

    private static string? FirstBadEasing(string value, List<Cv> values)
    {
        foreach (Cv v in values)
        {
            if (v.Kind == CvKind.Function && !EasingInRange(v))
            {
                int at = value.IndexOf(v.Text + "(", StringComparison.OrdinalIgnoreCase);
                int close = at < 0 ? -1 : value.IndexOf(')', at);
                return close < 0 ? value : value.Substring(at, close - at + 1);
            }

            if (v.Kids is { } kids && FirstBadEasing(value, kids) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    // CSS Easing 1: the x coordinates of cubic-bezier() are in [0, 1]; steps() takes at least one step, two with jump-none. A math
    // function is left to the browser, which clamps its result.
    private static bool EasingInRange(Cv f)
    {
        bool bezier = string.Equals(f.Text, "cubic-bezier", StringComparison.OrdinalIgnoreCase);
        if (f.Kids is null || !(bezier || string.Equals(f.Text, "steps", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var args = new List<Cv>();
        foreach (Cv a in f.Kids)
        {
            if (a.Kind != CvKind.Comma)
            {
                args.Add(a);
            }
        }

        if (bezier)
        {
            for (int i = 0; i < args.Count; i += 2)
            {
                if (args[i].Kind == CvKind.Number && (args[i].Num < 0 || args[i].Num > 1))
                {
                    return false;
                }
            }

            return true;
        }

        int min = args.Count > 1 && string.Equals(args[1].Text, "jump-none", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
        return args.Count == 0 || args[0].Kind != CvKind.Number || args[0].Num >= min;
    }

    public static bool HasSubstitution(List<Cv> values)
    {
        foreach (Cv v in values)
        {
            if (v.Kind == CvKind.Function && SubstitutionFunctions.Contains(v.Text))
            {
                return true;
            }

            if (v.Kids is not null && HasSubstitution(v.Kids))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Every keyword the property's grammar names, for suggesting the nearest one to a misspelled word.</summary>
    public static HashSet<string> KeywordsOf(string property)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (DefinitionOf(property) is { } syntax)
        {
            Collect(Cache.GetOrAdd(syntax, static s => Parse(s)), set, 0);
        }

        return set;
    }

    private static void Collect(GNode? n, HashSet<string> set, int depth)
    {
        if (n is null || depth > 6)
        {
            return;
        }

        switch (n.Kind)
        {
            case GKind.Keyword:
                set.Add(n.Text.ToLowerInvariant());
                break;
            case GKind.Type when TypeDefinitions.TryGetValue(n.Text, out string? def) && def.Length <= MaxGrammarLength:
                Collect(Cache.GetOrAdd(def, static s => Parse(s)), set, depth + 1);
                break;
            case GKind.PropRef when DefinitionOf(n.Text) is { } pd && pd.Length <= MaxGrammarLength:
                Collect(Cache.GetOrAdd(pd, static s => Parse(s)), set, depth + 1);
                break;
            default:
                foreach (GNode k in n.Kids)
                {
                    if (n.Kind != GKind.Func)
                    {
                        Collect(k, set, depth);
                    }
                }

                break;
        }
    }

    // ---- grammar ----

    private enum GKind : byte
    {
        Seq,
        Alt,
        Or,
        And,
        Repeat,
        Keyword,
        Type,
        Func,
        Comma,
        Slash,
        PropRef,
        Block,
    }

    private sealed class GNode
    {
        public GKind Kind;
        public GNode[] Kids = Array.Empty<GNode>();
        public string Text = string.Empty;
        public int Min;
        public int Max;
        public bool CommaSeparated;
        public bool NonNegative;
        public double RangeMin = double.NegativeInfinity;
        public double RangeMax = double.PositiveInfinity;
    }

    private static GNode? NamedGrammar(string name) =>
        TypeDefinitions.TryGetValue(name, out string? def) && def.Length <= MaxGrammarLength ? Cache.GetOrAdd(def, static s => Parse(s)) : null;

    private static GNode? Parse(string text)
    {
        var p = new GParser(text);
        try
        {
            GNode g = p.ParseAlt(0);
            p.SkipWs();
            return p.AtEnd ? g : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private sealed class GParser
    {
        private readonly string _t;
        private int _i;

        public GParser(string t) => _t = t;

        public bool AtEnd => _i >= _t.Length;

        public void SkipWs()
        {
            while (_i < _t.Length && (_t[_i] == ' ' || _t[_i] == '\t' || _t[_i] == '\n' || _t[_i] == '\r'))
            {
                _i++;
            }
        }

        private bool Peek(string s) => string.CompareOrdinal(_t, _i, s, 0, s.Length) == 0;

        public GNode ParseAlt(int depth)
        {
            if (depth > 16)
            {
                throw new FormatException();
            }

            var kids = new List<GNode> { ParseOr(depth) };
            while (true)
            {
                SkipWs();
                if (Peek("|") && !Peek("||"))
                {
                    _i++;
                    kids.Add(ParseOr(depth));
                    continue;
                }

                break;
            }

            return kids.Count == 1 ? kids[0] : new GNode { Kind = GKind.Alt, Kids = kids.ToArray() };
        }

        private GNode ParseOr(int depth)
        {
            var kids = new List<GNode> { ParseAnd(depth) };
            while (true)
            {
                SkipWs();
                if (Peek("||"))
                {
                    _i += 2;
                    kids.Add(ParseAnd(depth));
                    continue;
                }

                break;
            }

            return kids.Count == 1 ? kids[0] : new GNode { Kind = GKind.Or, Kids = kids.ToArray() };
        }

        private GNode ParseAnd(int depth)
        {
            var kids = new List<GNode> { ParseSeq(depth) };
            while (true)
            {
                SkipWs();
                if (Peek("&&"))
                {
                    _i += 2;
                    kids.Add(ParseSeq(depth));
                    continue;
                }

                break;
            }

            return kids.Count == 1 ? kids[0] : new GNode { Kind = GKind.And, Kids = kids.ToArray() };
        }

        private GNode ParseSeq(int depth)
        {
            var kids = new List<GNode>();
            while (true)
            {
                SkipWs();
                if (AtEnd || _t[_i] == ']' || _t[_i] == ')' || Peek("|") || Peek("&&") || Peek("']'"))
                {
                    break;
                }

                kids.Add(ParseTerm(depth));
            }

            if (kids.Count == 0)
            {
                throw new FormatException();
            }

            return kids.Count == 1 ? kids[0] : new GNode { Kind = GKind.Seq, Kids = kids.ToArray() };
        }

        private GNode ParseTerm(int depth)
        {
            GNode n = ParsePrimary(depth);
            while (_i < _t.Length)
            {
                char c = _t[_i];
                if (c == '?')
                {
                    _i++;
                    n = Rep(n, 0, 1, false);
                }
                else if (c == '*')
                {
                    _i++;
                    n = Rep(n, 0, -1, false);
                }
                else if (c == '+')
                {
                    _i++;
                    n = Rep(n, 1, -1, false);
                }
                else if (c == '#')
                {
                    _i++;
                    if (_i < _t.Length && _t[_i] == '{')
                    {
                        (int a, int b) = Range();
                        n = Rep(n, a, b, true);
                    }
                    else
                    {
                        n = Rep(n, 1, -1, true);
                    }
                }
                else if (c == '{')
                {
                    (int a, int b) = Range();
                    n = Rep(n, a, b, false);
                }
                else if (c == '!')
                {
                    _i++;
                }
                else
                {
                    break;
                }
            }

            return n;
        }

        private (int Min, int Max) Range()
        {
            int close = _t.IndexOf('}', _i);
            if (close < 0)
            {
                throw new FormatException();
            }

            string body = _t.Substring(_i + 1, close - _i - 1);
            _i = close + 1;
            string[] parts = body.Split(',');
            if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int a))
            {
                throw new FormatException();
            }

            if (parts.Length == 1)
            {
                return (a, a);
            }

            if (parts[1].Length == 0)
            {
                return (a, -1);
            }

            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int b))
            {
                throw new FormatException();
            }

            return (a, b);
        }

        private static GNode Rep(GNode kid, int min, int max, bool comma) => new GNode { Kind = GKind.Repeat, Kids = new[] { kid }, Min = min, Max = max, CommaSeparated = comma };

        private static bool IsWordStart(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '-' || c == '_';

        private static bool IsWordChar(char c) => IsWordStart(c) || (c >= '0' && c <= '9');

        private GNode ParsePrimary(int depth)
        {
            char c = _t[_i];
            if (c == '\'')
            {
                // A literal square-bracket block, written '[' ... ']' as in the specifications' grammars.
                if (!Peek("'['"))
                {
                    throw new FormatException();
                }

                _i += 3;
                GNode body = ParseAlt(depth + 1);
                SkipWs();
                if (!Peek("']'"))
                {
                    throw new FormatException();
                }

                _i += 3;
                return new GNode { Kind = GKind.Block, Kids = new[] { body } };
            }

            if (c == '[')
            {
                _i++;
                GNode inner = ParseAlt(depth + 1);
                SkipWs();
                if (_i >= _t.Length || _t[_i] != ']')
                {
                    throw new FormatException();
                }

                _i++;
                return inner;
            }

            if (c == '<')
            {
                int close = _t.IndexOf('>', _i);
                if (close < 0)
                {
                    throw new FormatException();
                }

                string body = _t.Substring(_i + 1, close - _i - 1).Trim();
                _i = close + 1;
                if (body.Length > 2 && body[0] == '\'' && body[body.Length - 1] == '\'')
                {
                    return new GNode { Kind = GKind.PropRef, Text = body.Substring(1, body.Length - 2) };
                }

                if (body.EndsWith("()", StringComparison.Ordinal))
                {
                    return new GNode { Kind = GKind.Func, Text = body.Substring(0, body.Length - 2) };
                }

                var node = new GNode { Kind = GKind.Type };
                int sp = body.IndexOf('[');
                if (sp >= 0)
                {
                    node.Text = body.Substring(0, sp).Trim();
                    string range = body.Substring(sp + 1).TrimEnd(']');
                    string[] ends = range.Split(Comma, 2);
                    string lo = ends[0].Trim();
                    if (lo.Length > 0 && lo[0] != '-' && double.TryParse(lo.TrimEnd(SChars), NumberStyles.Float, CultureInfo.InvariantCulture, out double lov))
                    {
                        node.RangeMin = lov;
                        node.NonNegative = lov >= 0;
                    }

                    if (ends.Length > 1 && double.TryParse(ends[1].Trim().TrimEnd(SChars), NumberStyles.Float, CultureInfo.InvariantCulture, out double hiv))
                    {
                        node.RangeMax = hiv;
                    }
                }
                else
                {
                    node.Text = body;
                }

                return node;
            }

            if (c == ',')
            {
                _i++;
                return new GNode { Kind = GKind.Comma };
            }

            if (c == '/')
            {
                _i++;
                return new GNode { Kind = GKind.Slash };
            }

            if (IsWordStart(c))
            {
                int s = _i;
                while (_i < _t.Length && IsWordChar(_t[_i]))
                {
                    _i++;
                }

                string word = _t.Substring(s, _i - s);
                if (_i < _t.Length && _t[_i] == '(')
                {
                    _i++;
                    SkipWs();
                    GNode? body = null;
                    if (_i < _t.Length && _t[_i] != ')')
                    {
                        body = ParseAlt(depth + 1);
                        SkipWs();
                    }

                    if (_i >= _t.Length || _t[_i] != ')')
                    {
                        throw new FormatException();
                    }

                    _i++;
                    return new GNode { Kind = GKind.Func, Text = word, Kids = body is null ? Array.Empty<GNode>() : new[] { body } };
                }

                return new GNode { Kind = GKind.Keyword, Text = word };
            }

            // Anything else (a literal delimiter the table uses) is not modelled.
            throw new FormatException();
        }
    }

    // ---- matching ----

    private sealed class Matcher
    {
        private int _steps;
        private bool _imprecise;
        private bool _overrun;
        private int _refDepth;

        public CssOutcome Run(GNode g, List<Cv> values)
        {
            if (values.Count > MaxComponents)
            {
                return CssOutcome.Unknown;
            }

            bool[] start = new bool[values.Count + 1];
            start[0] = true;
            bool[] end = Eval(g, values, start);
            if (_overrun)
            {
                return CssOutcome.Unknown;
            }

            if (end[values.Count])
            {
                return CssOutcome.Match;
            }

            return _imprecise ? CssOutcome.Unknown : CssOutcome.NoMatch;
        }

        private bool[] Eval(GNode n, List<Cv> s, bool[] start)
        {
            if (++_steps > MaxSteps)
            {
                _overrun = true;
                return new bool[start.Length];
            }

            switch (n.Kind)
            {
                case GKind.Seq:
                {
                    bool[] cur = start;
                    foreach (GNode k in n.Kids)
                    {
                        cur = Eval(k, s, cur);
                        if (!Any(cur))
                        {
                            break;
                        }
                    }

                    return cur;
                }

                case GKind.Alt:
                {
                    var res = new bool[start.Length];
                    foreach (GNode k in n.Kids)
                    {
                        Or(res, Eval(k, s, start));
                    }

                    return res;
                }

                case GKind.Or:
                case GKind.And:
                    return EvalAndOr(n, s, start);
                case GKind.Repeat:
                    return EvalRepeat(n, s, start);
                case GKind.PropRef when _refDepth < MaxRefDepth && DefinitionOf(n.Text) is { } pd && pd.Length <= MaxGrammarLength && Cache.GetOrAdd(pd, static t => Parse(t)) is { } sub:
                {
                    // <'property'> stands for the property's whole value definition, which may span several component values.
                    _refDepth++;
                    bool[] res = Eval(sub, s, start);
                    _refDepth--;
                    return res;
                }

                case GKind.Type when _refDepth < MaxRefDepth && NamedGrammar(n.Text) is { } named:
                {
                    // A type defined in terms of the grammar stands for its definition, which may span several component values.
                    _refDepth++;
                    bool[] res = Eval(named, s, start);
                    _refDepth--;
                    return res;
                }

                case GKind.Block:
                    return EvalBlock(n, s, start);
                default:
                    return EvalLeaf(n, s, start);
            }
        }

        private bool[] EvalBlock(GNode n, List<Cv> s, bool[] start)
        {
            var res = new bool[start.Length];
            for (int p = 0; p < s.Count; p++)
            {
                if (!start[p] || s[p].Kind != CvKind.Bracket)
                {
                    continue;
                }

                List<Cv> inner = s[p].Kids ?? new List<Cv>();
                bool[] st = new bool[inner.Count + 1];
                st[0] = true;
                if (Eval(n.Kids[0], inner, st)[inner.Count])
                {
                    res[p + 1] = true;
                }
            }

            return res;
        }

        private bool[] EvalAndOr(GNode n, List<Cv> s, bool[] start)
        {
            int k = n.Kids.Length;
            if (k > MaxAndOrKids)
            {
                // Too many parts to order: accept any amount of input from here.
                _imprecise = true;
                return AnyFrom(start);
            }

            int masks = 1 << k;
            var sets = new bool[masks][];
            sets[0] = start;
            var result = new bool[start.Length];
            int full = masks - 1;
            for (int mask = 0; mask < masks; mask++)
            {
                bool[]? here = sets[mask];
                if (here is null || !Any(here))
                {
                    continue;
                }

                if (mask != 0 && (n.Kind == GKind.Or || mask == full))
                {
                    Or(result, here);
                }

                for (int j = 0; j < k; j++)
                {
                    if ((mask & (1 << j)) != 0)
                    {
                        continue;
                    }

                    bool[] next = Eval(n.Kids[j], s, here);
                    int nm = mask | (1 << j);
                    if (sets[nm] is null)
                    {
                        sets[nm] = new bool[start.Length];
                    }

                    Or(sets[nm]!, next);
                }
            }

            return result;
        }

        private bool[] EvalRepeat(GNode n, List<Cv> s, bool[] start)
        {
            GNode kid = n.Kids[0];
            int len = start.Length;
            var result = new bool[len];
            if (n.Min == 0)
            {
                Or(result, start);
            }

            bool[] cur = start;
            int max = n.Max < 0 ? len + 1 : n.Max;
            for (int k = 1; k <= max; k++)
            {
                bool[] from = cur;
                if (n.CommaSeparated && k > 1)
                {
                    from = AfterComma(s, cur);
                }

                bool[] next = Eval(kid, s, from);
                if (!Any(next) || _overrun)
                {
                    break;
                }

                if (k >= n.Min)
                {
                    bool grew = Or(result, next);
                    if (!grew && n.Max < 0)
                    {
                        break;
                    }
                }

                cur = next;
            }

            return result;
        }

        private static bool[] AfterComma(List<Cv> s, bool[] at)
        {
            var res = new bool[at.Length];
            for (int p = 0; p < s.Count; p++)
            {
                if (at[p] && s[p].Kind == CvKind.Comma)
                {
                    res[p + 1] = true;
                }
            }

            return res;
        }

        private bool[] EvalLeaf(GNode n, List<Cv> s, bool[] start)
        {
            var res = new bool[start.Length];
            for (int p = 0; p < s.Count; p++)
            {
                if (!start[p])
                {
                    continue;
                }

                Cv v = s[p];
                bool ok = false;
                switch (n.Kind)
                {
                    case GKind.Keyword:
                        ok = v.Kind == CvKind.Ident && string.Equals(v.Text, n.Text, StringComparison.OrdinalIgnoreCase);
                        break;
                    case GKind.Comma:
                        ok = v.Kind == CvKind.Comma;
                        break;
                    case GKind.Slash:
                        ok = v.Kind == CvKind.Delim && v.Text == "/";
                        break;
                    case GKind.Func:
                        ok = v.Kind == CvKind.Function && string.Equals(v.Text, n.Text, StringComparison.OrdinalIgnoreCase) && FunctionBody(n, v);
                        break;
                    case GKind.Type:
                        ok = TypeMatches(n, v);
                        break;
                    case GKind.PropRef:
                        ok = PropRefMatches(n, v);
                        break;
                }

                if (ok)
                {
                    res[p + 1] = true;
                }
            }

            return res;
        }

        private bool FunctionBody(GNode n, Cv f)
        {
            if (n.Kids.Length == 0)
            {
                return true; // name(): any arguments
            }

            List<Cv> inner = f.Kids ?? new List<Cv>();
            bool[] start = new bool[inner.Count + 1];
            start[0] = true;
            bool[] end = Eval(n.Kids[0], inner, start);
            return end[inner.Count];
        }

        private bool PropRefMatches(GNode n, Cv v)
        {
            if (DefinitionOf(n.Text) is { } syntax && _refDepth < MaxRefDepth && syntax.Length <= MaxGrammarLength && Cache.GetOrAdd(syntax, static t => Parse(t)) is { } g)
            {
                _refDepth++;
                var single = new List<Cv> { v };
                bool[] st = new bool[2];
                st[0] = true;
                bool ok = Eval(g, single, st)[1];
                _refDepth--;
                return ok;
            }

            _imprecise = true;
            return true;
        }

        private bool TypeMatches(GNode n, Cv v)
        {
            string name = n.Text;
            if (name == "custom-ident" || name == "dashed-ident" || name == "ident")
            {
                if (v.Kind != CvKind.Ident)
                {
                    return false;
                }

                if (name == "dashed-ident")
                {
                    return v.Text.StartsWith("--", StringComparison.Ordinal);
                }

                return name == "ident" || (!WideKeywords.Contains(v.Text.ToLowerInvariant()) && !string.Equals(v.Text, "default", StringComparison.OrdinalIgnoreCase));
            }

            if (name.StartsWith("ident-not:", StringComparison.Ordinal))
            {
                // <custom-ident> without the listed words (CSS Values 4 section 4.2: also without the CSS-wide keywords and "default").
                if (v.Kind != CvKind.Ident || WideKeywords.Contains(v.Text.ToLowerInvariant()) || string.Equals(v.Text, "default", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                foreach (string excluded in name.Substring("ident-not:".Length).Split(','))
                {
                    if (string.Equals(v.Text, excluded, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }

                return true;
            }

            switch (name)
            {
                case "angle-strict":
                    return v.Kind != CvKind.Number && NumericMatches("angle", n, v);
                case "nonzero-integer":
                    return v.Kind == CvKind.Number && v.IsInt && v.Num != 0;
                case "opentype-tag":
                    return v.Kind == CvKind.String && v.Text.Length == 4 && IsPrintableAscii(v.Text);
                case "lang-tag":
                    return v.Kind == CvKind.String && v.Text.Length >= 1 && v.Text.Length <= 4 && IsPrintableAscii(v.Text);
                case "area-string":
                    return v.Kind == CvKind.String && v.Text.Trim().Length > 0;
                case "svg-path":
                    return v.Kind == CvKind.String;
                case "string":
                    return v.Kind == CvKind.String;
                case "url":
                    return v.Kind == CvKind.Url || (v.Kind == CvKind.Function && v.Text == "url");
                case "color":
                    return ColorMatches(v);
                case "zero":
                    return v.Kind == CvKind.Number && v.Num == 0;
                case "length":
                case "length-percentage":
                case "percentage":
                case "number":
                case "integer":
                case "alpha-value":
                case "angle":
                case "angle-percentage":
                case "time":
                case "frequency":
                case "resolution":
                case "flex":
                    return NumericMatches(name, n, v);
            }

            // A type with no definition here (<inset-value>, ...): it matches one component value.
            _imprecise = true;
            return true;
        }

        private bool NumericMatches(string type, GNode n, Cv v)
        {
            if (v.Kind == CvKind.Function)
            {
                // A math function's type is only known once it is evaluated; accept it for every numeric type (CSS Values 4 section 10).
                if (MathFunctions.Contains(v.Text) || OpaqueFunctions.Contains(v.Text) || v.Text.StartsWith("-", StringComparison.Ordinal))
                {
                    _imprecise = true;
                    return true;
                }

                return false;
            }

            if (v.Kind != CvKind.Number && v.Kind != CvKind.Percent && v.Kind != CvKind.Dimension)
            {
                return false;
            }

            if (n.NonNegative && v.Num < 0)
            {
                return false;
            }

            if ((v.Kind == CvKind.Number || v.Kind == CvKind.Percent) && ((n.RangeMin > 0 && v.Num < n.RangeMin) || v.Num > n.RangeMax))
            {
                return false;
            }

            string dim = string.Empty;
            if (v.Kind == CvKind.Dimension && !UnitDimensions.TryGetValue(v.Unit.ToLowerInvariant(), out dim!))
            {
                return false;
            }

            switch (type)
            {
                case "number":
                    return v.Kind == CvKind.Number;
                case "integer":
                    return v.Kind == CvKind.Number && v.IsInt;
                case "percentage":
                    return v.Kind == CvKind.Percent;
                case "alpha-value":
                    return v.Kind == CvKind.Number || v.Kind == CvKind.Percent;
                case "length":
                    return (v.Kind == CvKind.Dimension && dim == "Length") || (v.Kind == CvKind.Number && v.Num == 0);
                case "length-percentage":
                    return v.Kind == CvKind.Percent || (v.Kind == CvKind.Dimension && dim == "Length") || (v.Kind == CvKind.Number && v.Num == 0);
                case "angle":
                    return (v.Kind == CvKind.Dimension && dim == "Angle") || (v.Kind == CvKind.Number && v.Num == 0);
                case "angle-percentage":
                    return v.Kind == CvKind.Percent || (v.Kind == CvKind.Dimension && dim == "Angle");
                case "time":
                    return v.Kind == CvKind.Dimension && dim == "Time";
                case "frequency":
                    return v.Kind == CvKind.Dimension && dim == "Frequency";
                case "resolution":
                    return v.Kind == CvKind.Dimension && dim == "Resolution";
                case "flex":
                    return v.Kind == CvKind.Dimension && dim == "Flex";
                default:
                    return false;
            }
        }

        private bool ColorMatches(Cv v)
        {
            switch (v.Kind)
            {
                case CvKind.Hash:
                    return IsHexColor(v.Text);
                case CvKind.Ident:
                    return ColorKeywords.Contains(v.Text.ToLowerInvariant());
                case CvKind.Function:
                    if (ColorFunctions.Contains(v.Text.ToLowerInvariant()))
                    {
                        // The arguments are not checked; the function's name is what tells a colour from anything else.
                        _imprecise = true;
                        return v.Kids is { Count: > 0 };
                    }

                    if (v.Text.StartsWith("-", StringComparison.Ordinal))
                    {
                        _imprecise = true;
                        return true;
                    }

                    return false;
                default:
                    return false;
            }
        }

        private static bool Any(bool[] a)
        {
            foreach (bool b in a)
            {
                if (b)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Or(bool[] into, bool[] from)
        {
            bool grew = false;
            for (int i = 0; i < into.Length; i++)
            {
                if (from[i] && !into[i])
                {
                    into[i] = true;
                    grew = true;
                }
            }

            return grew;
        }

        private static bool[] AnyFrom(bool[] start)
        {
            var res = new bool[start.Length];
            int first = Array.IndexOf(start, true);
            if (first >= 0)
            {
                for (int i = first; i < res.Length; i++)
                {
                    res[i] = true;
                }
            }

            return res;
        }
    }

    /// <summary>True for the text of a hash token (after the '#') that is a CSS hex colour: 3, 4, 6 or 8 hex digits.</summary>
    public static bool IsHexColor(string digits)
    {
        if (digits.Length != 3 && digits.Length != 4 && digits.Length != 6 && digits.Length != 8)
        {
            return false;
        }

        foreach (char c in digits)
        {
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsPrintableAscii(string s)
    {
        foreach (char c in s)
        {
            if (c < ' ' || c > '~')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when <paramref name="unit"/> names a CSS unit the engine knows.</summary>
    public static bool IsUnit(string unit) => UnitDimensions.ContainsKey(unit.ToLowerInvariant());

    internal static int MaxNestingDepth => MaxNesting;
}

internal enum CvKind : byte
{
    Ident,
    Function,
    Number,
    Percent,
    Dimension,
    Hash,
    String,
    Url,
    Comma,
    Delim,
    Bracket,
    Paren,
}

/// <summary>One component value (CSS Syntax 3 section 5): a token, or a function or block with the component values inside it.</summary>
internal sealed class Cv
{
    public CvKind Kind;

    /// <summary>The identifier, function name, string body, hash digits or delimiter.</summary>
    public string Text = string.Empty;

    public double Num;

    /// <summary>True for a number written without a fraction or exponent.</summary>
    public bool IsInt;

    public string Unit = string.Empty;

    public List<Cv>? Kids;

    public int Start;

    public int End;
}

/// <summary>Splits a declaration value into component values. Returns null for text it cannot split safely (unbalanced, absurdly deep or long).</summary>
internal static class CssValueTokens
{
    private const int MaxTokens = 4096;

    public static List<Cv>? Parse(string text)
    {
        int i = 0;
        int count = 0;
        List<Cv>? list = ParseList(text, ref i, 0, '\0', ref count);
        return list is not null && i >= text.Length ? list : null;
    }

    private static bool IsIdentStart(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_' || c > 127 || c == '\\';

    private static bool IsIdentChar(char c) => IsIdentStart(c) || (c >= '0' && c <= '9') || c == '-';

    private static bool IsDigit(char c) => c >= '0' && c <= '9';

    private static List<Cv>? ParseList(string t, ref int i, int depth, char close, ref int count)
    {
        if (depth > 24)
        {
            return null;
        }

        var list = new List<Cv>();
        while (i < t.Length)
        {
            char c = t[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (c == '/' && i + 1 < t.Length && t[i + 1] == '*')
            {
                int end = t.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? t.Length : end + 2;
                continue;
            }

            if (++count > MaxTokens)
            {
                return null;
            }

            int start = i;
            if (c == close)
            {
                i++;
                return list;
            }

            if (c == ')' || c == ']' || c == '}')
            {
                return null;
            }

            Cv? v;
            if (c == '"' || c == '\'')
            {
                int e = i + 1;
                var sb = new StringBuilder();
                while (e < t.Length && t[e] != c)
                {
                    if (t[e] == '\\' && e + 1 < t.Length)
                    {
                        e++;
                    }

                    sb.Append(t[e]);
                    e++;
                }

                if (e >= t.Length)
                {
                    return null;
                }

                i = e + 1;
                v = new Cv { Kind = CvKind.String, Text = sb.ToString() };
            }
            else if (c == '(' || c == '[')
            {
                i++;
                List<Cv>? kids = ParseList(t, ref i, depth + 1, c == '(' ? ')' : ']', ref count);
                if (kids is null)
                {
                    return null;
                }

                v = new Cv { Kind = c == '(' ? CvKind.Paren : CvKind.Bracket, Kids = kids };
            }
            else if (c == '{')
            {
                return null;
            }
            else if (c == ',')
            {
                i++;
                v = new Cv { Kind = CvKind.Comma, Text = "," };
            }
            else if (c == '#' && i + 1 < t.Length && (IsIdentChar(t[i + 1])))
            {
                int e = i + 1;
                while (e < t.Length && IsIdentChar(t[e]))
                {
                    e++;
                }

                v = new Cv { Kind = CvKind.Hash, Text = t.Substring(i + 1, e - i - 1) };
                i = e;
            }
            else if (IsDigit(c) || ((c == '+' || c == '-' || c == '.') && StartsNumber(t, i)))
            {
                v = Number(t, ref i);
            }
            else if (IsIdentStart(c) || (c == '-' && i + 1 < t.Length && (IsIdentStart(t[i + 1]) || t[i + 1] == '-')))
            {
                int e = i;
                while (e < t.Length && IsIdentChar(t[e]))
                {
                    if (t[e] == '\\' && e + 1 < t.Length)
                    {
                        e++;
                    }

                    e++;
                }

                string name = t.Substring(i, e - i);
                if (e < t.Length && t[e] == '(')
                {
                    i = e + 1;
                    string lower = name.ToLowerInvariant();
                    if (lower == "url")
                    {
                        int p = i;
                        while (p < t.Length && char.IsWhiteSpace(t[p]))
                        {
                            p++;
                        }

                        if (p < t.Length && t[p] != '"' && t[p] != '\'')
                        {
                            int close2 = t.IndexOf(')', p);
                            if (close2 < 0)
                            {
                                return null;
                            }

                            i = close2 + 1;
                            list.Add(new Cv { Kind = CvKind.Url, Text = t.Substring(p, close2 - p).Trim(), Start = start, End = i });
                            continue;
                        }
                    }

                    List<Cv>? kids = ParseList(t, ref i, depth + 1, ')', ref count);
                    if (kids is null)
                    {
                        return null;
                    }

                    v = new Cv { Kind = CvKind.Function, Text = lower, Kids = kids };
                }
                else
                {
                    i = e;
                    v = new Cv { Kind = CvKind.Ident, Text = name };
                }
            }
            else
            {
                i++;
                v = new Cv { Kind = CvKind.Delim, Text = c.ToString() };
            }

            v.Start = start;
            v.End = i;
            list.Add(v);
        }

        // End of text: fine at the top level, an unclosed block otherwise.
        return close == '\0' ? list : null;
    }

    private static bool StartsNumber(string t, int i)
    {
        int p = i;
        if (t[p] == '+' || t[p] == '-')
        {
            p++;
        }

        if (p < t.Length && t[p] == '.')
        {
            p++;
        }

        return p < t.Length && IsDigit(t[p]);
    }

    private static Cv Number(string t, ref int i)
    {
        int s = i;
        int e = i;
        if (t[e] == '+' || t[e] == '-')
        {
            e++;
        }

        bool isInt = true;
        while (e < t.Length && IsDigit(t[e]))
        {
            e++;
        }

        if (e < t.Length && t[e] == '.' && e + 1 < t.Length && IsDigit(t[e + 1]))
        {
            isInt = false;
            e++;
            while (e < t.Length && IsDigit(t[e]))
            {
                e++;
            }
        }

        if (e < t.Length && (t[e] == 'e' || t[e] == 'E'))
        {
            int p = e + 1;
            if (p < t.Length && (t[p] == '+' || t[p] == '-'))
            {
                p++;
            }

            if (p < t.Length && IsDigit(t[p]))
            {
                isInt = false;
                while (p < t.Length && IsDigit(t[p]))
                {
                    p++;
                }

                e = p;
            }
        }

        double.TryParse(t.Substring(s, e - s), NumberStyles.Float, CultureInfo.InvariantCulture, out double num);
        if (e < t.Length && t[e] == '%')
        {
            i = e + 1;
            return new Cv { Kind = CvKind.Percent, Num = num, IsInt = isInt };
        }

        if (e < t.Length && IsIdentStart(t[e]) && t[e] != '\\')
        {
            int u = e;
            while (u < t.Length && IsIdentChar(t[u]))
            {
                u++;
            }

            i = u;
            return new Cv { Kind = CvKind.Dimension, Num = num, IsInt = isInt, Unit = t.Substring(e, u - e) };
        }

        i = e;
        return new Cv { Kind = CvKind.Number, Num = num, IsInt = isInt };
    }
}
