using System.Linq;
using System.Globalization;

namespace OneUI.Components.Reference;

/// <summary>Thrown for a selector the reference document cannot parse.</summary>
public sealed class SelectorSyntaxException : FormatException
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">What was wrong.</param>
    public SelectorSyntaxException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// Matches the CSS selectors that tests and the harness use: type, <c>*</c>, <c>.class</c>, <c>#id</c>, attribute tests
/// (<c>[a]</c>, <c>=</c>, <c>~=</c>, <c>|=</c>, <c>^=</c>, <c>$=</c>, <c>*=</c>), <c>:first-child</c>, <c>:last-child</c>,
/// <c>:nth-child(n)</c> with a number or <c>an+b</c>, <c>:not(simple)</c>, <c>:checked</c>, <c>:disabled</c>, <c>:empty</c>, the combinators
/// descendant, <c>&gt;</c>, <c>+</c>, <c>~</c> and selector lists (Selectors Level 4).
/// </summary>
internal sealed class SelectorMatcher
{
    private readonly List<List<(char Combinator, Compound Compound)>> _alternatives = [];

    private SelectorMatcher()
    {
    }

    public static SelectorMatcher Parse(string text)
    {
        var m = new SelectorMatcher();
        int i = 0;
        while (true)
        {
            var chain = new List<(char, Compound)>();
            char comb = ' ';
            SkipSpace(text, ref i);
            while (true)
            {
                Compound c = ParseCompound(text, ref i);
                chain.Add((comb, c));
                int before = i;
                SkipSpace(text, ref i);
                if (i >= text.Length || text[i] == ',')
                {
                    break;
                }

                if (text[i] is '>' or '+' or '~')
                {
                    comb = text[i++];
                    SkipSpace(text, ref i);
                }
                else if (i > before)
                {
                    comb = ' ';
                }
                else
                {
                    throw new SelectorSyntaxException($"Unexpected '{text[i]}' in selector '{text}'.");
                }
            }

            m._alternatives.Add(chain);
            if (i >= text.Length)
            {
                break;
            }

            i++; // the comma
        }

        return m;
    }

    public bool Matches(DomNode node)
    {
        foreach (List<(char, Compound)> chain in _alternatives)
        {
            if (MatchChain(chain, chain.Count - 1, node))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchChain(List<(char Combinator, Compound Compound)> chain, int index, DomNode node)
    {
        if (!chain[index].Compound.Matches(node))
        {
            return false;
        }

        if (index == 0)
        {
            return true;
        }

        char comb = chain[index].Combinator;
        switch (comb)
        {
            case '>':
                return node.Parent is { IsElement: true } p && MatchChain(chain, index - 1, p);
            case ' ':
                for (DomNode? a = node.Parent; a is { IsElement: true }; a = a.Parent)
                {
                    if (MatchChain(chain, index - 1, a))
                    {
                        return true;
                    }
                }

                return false;
            case '+':
                return PreviousElement(node) is { } prev && MatchChain(chain, index - 1, prev);
            default:
                for (DomNode? s = PreviousElement(node); s is not null; s = PreviousElement(s))
                {
                    if (MatchChain(chain, index - 1, s))
                    {
                        return true;
                    }
                }

                return false;
        }
    }

    internal static DomNode? PreviousElement(DomNode node)
    {
        if (node.Parent is null)
        {
            return null;
        }

        DomNode? prev = null;
        foreach (DomNode s in node.Parent.Children)
        {
            if (ReferenceEquals(s, node))
            {
                return prev;
            }

            if (s.IsElement)
            {
                prev = s;
            }
        }

        return null;
    }

    private static void SkipSpace(string t, ref int i)
    {
        while (i < t.Length && char.IsWhiteSpace(t[i]))
        {
            i++;
        }
    }

    private static string Ident(string t, ref int i)
    {
        int s = i;
        while (i < t.Length && (char.IsLetterOrDigit(t[i]) || t[i] is '-' or '_'))
        {
            i++;
        }

        if (i == s)
        {
            throw new SelectorSyntaxException($"Expected a name at position {s} of '{t}'.");
        }

        return t[s..i];
    }

    private static Compound ParseCompound(string t, ref int i)
    {
        var c = new Compound();
        bool any = false;
        if (i < t.Length && t[i] == '*')
        {
            i++;
            any = true;
        }
        else if (i < t.Length && (char.IsLetter(t[i]) || t[i] == '_'))
        {
            c.Tag = Ident(t, ref i);
            any = true;
        }

        while (i < t.Length)
        {
            char ch = t[i];
            if (ch == '.')
            {
                i++;
                string cls = Ident(t, ref i);
                c.Tests.Add(n => n.Classes.Contains(cls));
            }
            else if (ch == '#')
            {
                i++;
                string id = Ident(t, ref i);
                c.Tests.Add(n => n.GetAttribute("id") == id);
            }
            else if (ch == '[')
            {
                c.Tests.Add(ParseAttribute(t, ref i));
            }
            else if (ch == ':' && i + 1 < t.Length && t[i + 1] == ':')
            {
                // A pseudo-element is valid in a selector but is not an element, so a query with one matches nothing (Selectors Level 4 section 3.6).
                i += 2;
                string pe = Ident(t, ref i).ToLowerInvariant();
                if (!PseudoElements.Contains(pe))
                {
                    throw new SelectorSyntaxException($"Unknown pseudo-element '::{pe}' in '{t}'.");
                }

                c.Tests.Add(static _ => false);
            }
            else if (ch == ':')
            {
                i++;
                string name = Ident(t, ref i).ToLowerInvariant();
                string? arg = null;
                if (i < t.Length && t[i] == '(')
                {
                    // A function still open at the end of the input is closed there (CSS Syntax Level 3 section 5.4.9).
                    int close = t.IndexOf(')', i);
                    int argEnd = close < 0 ? t.Length : close;
                    arg = t[(i + 1)..argEnd].Trim();
                    i = Math.Min(argEnd + 1, t.Length);
                }

                c.Tests.Add(LegacyPseudoElements.Contains(name) && arg is null ? static _ => false : ParsePseudo(name, arg, t));
            }
            else
            {
                break;
            }

            any = true;
        }

        if (!any)
        {
            throw new SelectorSyntaxException($"Expected a selector at position {i} of '{t}'.");
        }

        return c;
    }

    // Attribute selector, Selectors Level 4 section 6.1. A block still open at the end of the input is closed there (CSS Syntax Level 3
    // section 5.4.8), so "[a" is "[a]". Unquoted values must be identifiers.
    private static readonly HashSet<string> PseudoElements =
    [
        "before", "after", "first-line", "first-letter", "marker", "placeholder", "selection", "backdrop", "file-selector-button",
    ];

    // The four pseudo-elements that may be written with one colon (Selectors Level 4 section 3.6).
    private static readonly HashSet<string> LegacyPseudoElements = ["before", "after", "first-line", "first-letter"];

    private static Func<DomNode, bool> ParseAttribute(string t, ref int i)
    {
        int p = i + 1;
        SkipSpace(t, ref p);
        int nameStart = p;
        while (p < t.Length && (char.IsLetterOrDigit(t[p]) || t[p] is '-' or '_' or ':' or '.'))
        {
            p++;
        }

        if (p == nameStart)
        {
            throw new SelectorSyntaxException($"An attribute selector needs an attribute name in '{t}'.");
        }

        string name = t[nameStart..p];
        SkipSpace(t, ref p);
        if (p >= t.Length || t[p] == ']')
        {
            i = Math.Min(p + 1, t.Length);
            return n => n.GetAttribute(name) is not null;
        }

        char op = '=';
        if (t[p] == '=')
        {
            p++;
        }
        else if (t[p] is '~' or '|' or '^' or '$' or '*' && p + 1 < t.Length && t[p + 1] == '=')
        {
            op = t[p];
            p += 2;
        }
        else
        {
            throw new SelectorSyntaxException($"Unexpected '{t[p]}' in the attribute selector in '{t}'; the matchers are =, ~=, |=, ^=, $= and *=.");
        }

        SkipSpace(t, ref p);
        string val;
        if (p < t.Length && t[p] is '"' or '\'')
        {
            char q = t[p++];
            var sb = new System.Text.StringBuilder();
            while (p < t.Length && t[p] != q)
            {
                if (t[p] == '\\' && p + 1 < t.Length)
                {
                    p++;
                }

                sb.Append(t[p++]);
            }

            if (p < t.Length)
            {
                p++; // the closing quote; an unterminated string ends at the end of the input
            }

            val = sb.ToString();
        }
        else
        {
            int vs = p;
            while (p < t.Length && (char.IsLetterOrDigit(t[p]) || t[p] is '-' or '_'))
            {
                p++;
            }

            val = t[vs..p];
            if (val.Length == 0)
            {
                throw new SelectorSyntaxException($"The attribute selector needs a value after the matcher in '{t}'.");
            }

            if (char.IsDigit(val[0]) || (val[0] == '-' && val.Length > 1 && char.IsDigit(val[1])))
            {
                throw new SelectorSyntaxException($"The unquoted value '{val}' in '{t}' is not an identifier; quote it.");
            }
        }

        SkipSpace(t, ref p);
        bool ignoreCase = false;
        if (p < t.Length && t[p] is 'i' or 'I' or 's' or 'S')
        {
            ignoreCase = t[p] is 'i' or 'I';
            p++;
            SkipSpace(t, ref p);
        }

        if (p < t.Length && t[p] != ']')
        {
            throw new SelectorSyntaxException($"Unexpected '{t[p]}' in the attribute selector in '{t}'.");
        }

        i = Math.Min(p + 1, t.Length);
        StringComparison cmp = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return n =>
        {
            string? a = n.GetAttribute(name);
            if (a is null)
            {
                return false;
            }

            return op switch
            {
                '=' => string.Equals(a, val, cmp),
                '~' => val.Length > 0 && a.Split([' ', '\t', '\n', '\r', '\f'], StringSplitOptions.RemoveEmptyEntries).Any(w => string.Equals(w, val, cmp)),
                '|' => string.Equals(a, val, cmp) || a.StartsWith(val + "-", cmp),
                '^' => val.Length > 0 && a.StartsWith(val, cmp),
                '$' => val.Length > 0 && a.EndsWith(val, cmp),
                _ => val.Length > 0 && a.Contains(val, cmp),
            };
        };
    }

    private static Func<DomNode, bool> ParsePseudo(string name, string? arg, string whole)
    {
        switch (name)
        {
            case "first-child":
                return n => n.Parent is not null && n.Parent.ElementChildren().FirstOrDefault() == n;
            case "last-child":
                return n => n.Parent is not null && n.Parent.ElementChildren().LastOrDefault() == n;
            case "empty":
                return n => n.Children.Count == 0;
            case "popover-open":
                return n => n.IsPopoverOpen;
            case "modal":
                return n => n.IsModal;
            case "checked":
                // The checked property once a script or a click has set it; before that the checked attribute is the default checkedness.
                return n => n.GetProperty("checked") is { } v ? v == "true" : string.Equals(n.Tag, "input", StringComparison.OrdinalIgnoreCase) && n.GetAttribute("checked") is not null;
            case "disabled":
                return n => n.GetAttribute("disabled") is not null;
            case "nth-child":
                if (arg is null)
                {
                    throw new SelectorSyntaxException($"':nth-child' needs an argument in '{whole}'.");
                }

                (int a, int b) = ParseNth(arg, whole);
                return n =>
                {
                    if (n.Parent is null)
                    {
                        return false;
                    }

                    int pos = 1;
                    foreach (DomNode s in n.Parent.ElementChildren())
                    {
                        if (s == n)
                        {
                            break;
                        }

                        pos++;
                    }

                    return a == 0 ? pos == b : (pos - b) % a == 0 && (pos - b) / a >= 0;
                };
            case "not":
                if (arg is null)
                {
                    throw new SelectorSyntaxException($"':not' needs an argument in '{whole}'.");
                }

                SelectorMatcher inner = Parse(arg);
                return n => !inner.Matches(n);
            default:
                throw new SelectorSyntaxException($"Unsupported pseudo-class ':{name}' in '{whole}'.");
        }
    }

    private static (int A, int B) ParseNth(string s, string whole)
    {
        s = s.Replace(" ", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        if (s == "odd")
        {
            return (2, 1);
        }

        if (s == "even")
        {
            return (2, 0);
        }

        int n = s.IndexOf('n', StringComparison.Ordinal);
        try
        {
            if (n < 0)
            {
                return (0, int.Parse(s, CultureInfo.InvariantCulture));
            }

            string aText = s[..n];
            int a = aText is "" or "+" ? 1 : aText == "-" ? -1 : int.Parse(aText, CultureInfo.InvariantCulture);
            int b = n + 1 < s.Length ? int.Parse(s[(n + 1)..], CultureInfo.InvariantCulture) : 0;
            return (a, b);
        }
        catch (FormatException)
        {
            throw new SelectorSyntaxException($"Bad ':nth-child' argument in '{whole}'.");
        }
    }

    private sealed class Compound
    {
        public string? Tag { get; set; }

        public List<Func<DomNode, bool>> Tests { get; } = [];

        public bool Matches(DomNode n)
        {
            if (!n.IsElement || (Tag is not null && !string.Equals(n.Tag, Tag, n.IsSvg ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            foreach (Func<DomNode, bool> t in Tests)
            {
                if (!t(n))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
