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
            else if (ch == ':')
            {
                i++;
                string name = Ident(t, ref i).ToLowerInvariant();
                string? arg = null;
                if (i < t.Length && t[i] == '(')
                {
                    int close = t.IndexOf(')', i);
                    if (close < 0)
                    {
                        throw new SelectorSyntaxException($"Missing ')' in '{t}'.");
                    }

                    arg = t[(i + 1)..close].Trim();
                    i = close + 1;
                }

                c.Tests.Add(ParsePseudo(name, arg, t));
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

    private static Func<DomNode, bool> ParseAttribute(string t, ref int i)
    {
        int close = t.IndexOf(']', i);
        if (close < 0)
        {
            throw new SelectorSyntaxException($"Missing ']' in '{t}'.");
        }

        string body = t[(i + 1)..close].Trim();
        i = close + 1;
        int eq = body.IndexOf('=', StringComparison.Ordinal);
        if (eq < 0)
        {
            return n => n.GetAttribute(body) is not null;
        }

        char op = eq > 0 && "~|^$*".Contains(body[eq - 1], StringComparison.Ordinal) ? body[eq - 1] : '=';
        string name = body[..(op == '=' ? eq : eq - 1)].Trim();
        string val = body[(eq + 1)..].Trim().Trim('"', '\'');
        return n =>
        {
            string? a = n.GetAttribute(name);
            if (a is null)
            {
                return false;
            }

            return op switch
            {
                '=' => a == val,
                '~' => a.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(val),
                '|' => a == val || a.StartsWith(val + "-", StringComparison.Ordinal),
                '^' => val.Length > 0 && a.StartsWith(val, StringComparison.Ordinal),
                '$' => val.Length > 0 && a.EndsWith(val, StringComparison.Ordinal),
                _ => val.Length > 0 && a.Contains(val, StringComparison.Ordinal),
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
            case "checked":
                return n => n.GetProperty("checked") == "true";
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
