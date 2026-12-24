using System.Collections.Generic;
using System.Text;

namespace OneUI.Generators.Template;

/// <summary>A piece of attribute value or text: literal text, or a C# expression written in braces.</summary>
internal readonly struct Part
{
    public Part(bool isExpr, string text, int start)
    {
        IsExpr = isExpr;
        Text = text;
        Start = start;
    }

    public bool IsExpr { get; }

    /// <summary>The literal (entities decoded) or the expression source.</summary>
    public string Text { get; }

    /// <summary>Offset of <see cref="Text"/> in the template file (for an expression; literals are approximate).</summary>
    public int Start { get; }
}

internal sealed class Attr
{
    public Attr(string name, int nameStart, bool hasValue, List<Part> parts, int valueStart, int end)
    {
        Name = name;
        NameStart = nameStart;
        HasValue = hasValue;
        Parts = parts;
        ValueStart = valueStart;
        End = end;
    }

    public string Name { get; }

    public int NameStart { get; }

    public bool HasValue { get; }

    public List<Part> Parts { get; }

    public int ValueStart { get; }

    public int End { get; }

    /// <summary>True when the value is exactly one <c>{expr}</c>.</summary>
    public bool IsPureExpr => Parts.Count == 1 && Parts[0].IsExpr;

    public bool HasExpr
    {
        get
        {
            foreach (Part p in Parts)
            {
                if (p.IsExpr)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>The value with expressions removed; for attributes that must be literal.</summary>
    public string Literal
    {
        get
        {
            var sb = new StringBuilder();
            foreach (Part p in Parts)
            {
                if (!p.IsExpr)
                {
                    sb.Append(p.Text);
                }
            }

            return sb.ToString();
        }
    }

    public int Colon => Name.IndexOf(':');

    public string? Prefix => Colon > 0 ? Name.Substring(0, Colon) : null;

    public string Local => Colon > 0 ? Name.Substring(Colon + 1) : Name;
}

internal abstract class TNode
{
    public int Start { get; set; }

    public int End { get; set; }
}

internal sealed class TElement : TNode
{
    public string Tag { get; set; } = "";

    public List<Attr> Attrs { get; } = new List<Attr>();

    public List<TNode> Kids { get; } = new List<TNode>();

    public bool IsComponent => Tag.Length > 0 && char.IsUpper(Tag[0]);

    public Attr? Get(string name)
    {
        foreach (Attr a in Attrs)
        {
            if (a.Name == name)
            {
                return a;
            }
        }

        return null;
    }
}

internal sealed class TText : TNode
{
    public List<Part> Parts { get; } = new List<Part>();
}

internal sealed class TemplateError
{
    public TemplateError(int start, int end, string message)
    {
        Start = start;
        End = end;
        Message = message;
    }

    public int Start { get; }

    public int End { get; }

    public string Message { get; }
}

/// <summary>
/// Parses a component template: HTML elements, attributes with <c>{expr}</c> values, text with <c>{expr}</c>, and nothing else. It
/// is its own small parser (not the browser's) because attribute names are case-sensitive for components, directives use colons,
/// and every node must keep its offsets for diagnostics.
/// </summary>
internal sealed class TemplateParser
{
    private static readonly HashSet<string> Void = new HashSet<string>
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr",
    };

    private readonly string _t;
    private int _i;

    private TemplateParser(string text)
    {
        _t = text;
    }

    public List<TNode> Roots { get; } = new List<TNode>();

    public List<TemplateError> Errors { get; } = new List<TemplateError>();

    public static TemplateParser Parse(string text)
    {
        var p = new TemplateParser(text);
        p.Run();
        return p;
    }

    private void Run()
    {
        var stack = new List<TElement>();
        while (_i < _t.Length)
        {
            if (_t[_i] == '<')
            {
                if (Starts("<!--"))
                {
                    int end = _t.IndexOf("-->", _i + 4, System.StringComparison.Ordinal);
                    if (end < 0)
                    {
                        Errors.Add(new TemplateError(_i, _t.Length, "Unterminated comment; add '-->'"));
                        return;
                    }

                    _i = end + 3;
                    continue;
                }

                if (_i + 1 < _t.Length && _t[_i + 1] == '/')
                {
                    CloseTag(stack);
                    continue;
                }

                if (_i + 1 < _t.Length && (char.IsLetter(_t[_i + 1])))
                {
                    OpenTag(stack);
                    continue;
                }

                Errors.Add(new TemplateError(_i, _i + 1, "A '<' must start a tag; write '&lt;' for a literal '<'"));
                _i++;
                continue;
            }

            Text(stack);
        }

        foreach (TElement open in stack)
        {
            Errors.Add(new TemplateError(open.Start, open.Start + 1 + open.Tag.Length, "Unclosed element '<" + open.Tag + ">'; add '</" + open.Tag + ">'"));
        }
    }

    private bool Starts(string s) => string.CompareOrdinal(_t, _i, s, 0, s.Length) == 0;

    private void Add(List<TElement> stack, TNode n)
    {
        if (stack.Count == 0)
        {
            Roots.Add(n);
        }
        else
        {
            stack[stack.Count - 1].Kids.Add(n);
        }
    }

    private void Text(List<TElement> stack)
    {
        int start = _i;
        while (_i < _t.Length && _t[_i] != '<')
        {
            if (_t[_i] == '{')
            {
                if (_i + 1 < _t.Length && _t[_i + 1] == '{')
                {
                    _i += 2;
                    continue;
                }

                int close = FindClose(_i);
                if (close < 0)
                {
                    // ParseParts reports the unterminated brace; the text ends at the next tag.
                    _i++;
                    continue;
                }

                _i = close + 1;
                continue;
            }

            _i++;
        }

        string raw = _t.Substring(start, _i - start);
        List<Part> parts = ParseParts(raw, start, collapse: true);
        if (parts.Count == 0)
        {
            return;
        }

        // Whitespace that sits against a tag and spans a line break is formatting, not content.
        bool leadingBreak = LeadingWhitespace(raw).IndexOf('\n') >= 0 || (start == 0);
        bool trailingBreak = TrailingWhitespace(raw).IndexOf('\n') >= 0 || (_i >= _t.Length);
        if (parts[0].IsExpr == false && leadingBreak)
        {
            string s = parts[0].Text.TrimStart();
            parts[0] = new Part(false, s, parts[0].Start);
        }

        int last = parts.Count - 1;
        if (parts[last].IsExpr == false && trailingBreak)
        {
            parts[last] = new Part(false, parts[last].Text.TrimEnd(), parts[last].Start);
        }

        parts.RemoveAll(p => !p.IsExpr && p.Text.Length == 0);
        if (parts.Count == 0)
        {
            return;
        }

        var node = new TText { Start = start, End = _i };
        node.Parts.AddRange(parts);
        Add(stack, node);
    }

    private static string LeadingWhitespace(string s)
    {
        int n = 0;
        while (n < s.Length && char.IsWhiteSpace(s[n]))
        {
            n++;
        }

        return s.Substring(0, n);
    }

    private static string TrailingWhitespace(string s)
    {
        int n = s.Length;
        while (n > 0 && char.IsWhiteSpace(s[n - 1]))
        {
            n--;
        }

        return s.Substring(n);
    }

    /// <summary>Finds the '}' that closes the '{' at <paramref name="open"/>, skipping C# literals and nested braces; -1 when there is none.</summary>
    private int FindClose(int open) => CloseIn(_t, open);

    /// <summary>
    /// Returns the index of the last character of the C# string or character literal whose opening quote is at <paramref name="i"/>, or -1
    /// when it is not closed. Understands regular, verbatim (<c>@"…"</c>), interpolated (<c>$"…"</c>, <c>$@"…"</c>, <c>@$"…"</c>) and raw
    /// (<c>"""…"""</c>, <c>$"""…"""</c>, <c>$$"""…"""</c>) strings; a hole of an interpolated string is scanned as code, so quotes and braces in it
    /// (<c>$"a {(x ? "b" : "c")}"</c>) do not end the literal.
    /// </summary>
    private static int SkipLiteral(string t, int i)
    {
        char quote = t[i];
        if (quote == '\'')
        {
            for (int j = i + 1; j < t.Length; j++)
            {
                if (t[j] == '\\')
                {
                    j++;
                }
                else if (t[j] == '\'')
                {
                    return j;
                }
            }

            return -1;
        }

        int dollars = 0;
        bool verbatim = false;
        for (int k = i - 1; k >= 0 && (t[k] == '$' || t[k] == '@'); k--)
        {
            if (t[k] == '$')
            {
                dollars++;
            }
            else
            {
                verbatim = true;
            }
        }

        int quotes = 1;
        while (i + quotes < t.Length && t[i + quotes] == '"')
        {
            quotes++;
        }

        if (quotes >= 3)
        {
            // Raw string: ends at a run of at least as many quotes; holes open with as many braces as there are dollars.
            int pos = i + quotes;
            for (; pos < t.Length; pos++)
            {
                if (t[pos] == '"')
                {
                    int run = 1;
                    while (pos + run < t.Length && t[pos + run] == '"')
                    {
                        run++;
                    }

                    if (run >= quotes)
                    {
                        return pos + run - 1;
                    }

                    pos += run - 1;
                }
                else if (dollars > 0 && t[pos] == '{')
                {
                    int braces = 1;
                    while (pos + braces < t.Length && t[pos + braces] == '{')
                    {
                        braces++;
                    }

                    if (braces >= dollars)
                    {
                        int end = CloseHole(t, pos + braces, dollars);
                        if (end < 0)
                        {
                            return -1;
                        }

                        pos = end;
                    }
                    else
                    {
                        pos += braces - 1;
                    }
                }
            }

            return -1;
        }

        if (quotes == 2)
        {
            return i + 1; // the empty string
        }

        for (int j = i + 1; j < t.Length; j++)
        {
            char c = t[j];
            if (c == '\\' && !verbatim)
            {
                j++;
            }
            else if (c == '"')
            {
                if (verbatim && j + 1 < t.Length && t[j + 1] == '"')
                {
                    j++;
                    continue;
                }

                return j;
            }
            else if (dollars > 0 && c == '{')
            {
                if (j + 1 < t.Length && t[j + 1] == '{')
                {
                    j++; // an escaped brace
                    continue;
                }

                int end = CloseHole(t, j + 1, 1);
                if (end < 0)
                {
                    return -1;
                }

                j = end;
            }
            else if (dollars > 0 && c == '}' && j + 1 < t.Length && t[j + 1] == '}')
            {
                j++;
            }
        }

        return -1;
    }

    // The index of the last '}' of an interpolation hole whose code starts at `start`; `closers` is how many braces close it (one, or the
    // dollar count of a raw string). The hole is code, so literals inside it are skipped.
    private static int CloseHole(string t, int start, int closers)
    {
        int depth = 1;
        for (int i = start; i < t.Length; i++)
        {
            char c = t[i];
            if (c == '"' || c == '\'')
            {
                i = SkipLiteral(t, i);
                if (i < 0)
                {
                    return -1;
                }
            }
            else if (c == '{')
            {
                depth++;
            }
            else if (c == '}' && --depth == 0)
            {
                return i + closers - 1 < t.Length ? i + closers - 1 : -1;
            }
        }

        return -1;
    }

    /// <summary>Splits raw text or an attribute value into literal and expression parts; <paramref name="baseOffset"/> is where <paramref name="raw"/> starts in the file.</summary>
    private List<Part> ParseParts(string raw, int baseOffset, bool collapse)
    {
        var parts = new List<Part>();
        var lit = new StringBuilder();
        int litStart = 0;

        void Flush()
        {
            if (lit.Length > 0)
            {
                string s = Decode(lit.ToString());
                parts.Add(new Part(false, collapse ? CollapseWhitespace(s) : s, baseOffset + litStart));
                lit.Clear();
            }
        }

        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (c == '{')
            {
                if (i + 1 < raw.Length && raw[i + 1] == '{')
                {
                    if (lit.Length == 0)
                    {
                        litStart = i;
                    }

                    lit.Append('{');
                    i++;
                    continue;
                }

                int close = CloseIn(raw, i);
                if (close < 0)
                {
                    Errors.Add(new TemplateError(baseOffset + i, baseOffset + raw.Length, "Unterminated '{'; close the expression with '}' or write '{{' for a literal brace"));
                    return parts;
                }

                Flush();
                string expr = DecodeOutsideLiterals(raw.Substring(i + 1, close - i - 1));
                if (expr.Trim().Length == 0)
                {
                    Errors.Add(new TemplateError(baseOffset + i, baseOffset + close + 1, "Empty expression '{}'; put a C# expression between the braces"));
                }

                parts.Add(new Part(true, expr, baseOffset + i + 1));
                i = close;
                continue;
            }

            if (c == '}' && i + 1 < raw.Length && raw[i + 1] == '}')
            {
                if (lit.Length == 0)
                {
                    litStart = i;
                }

                lit.Append('}');
                i++;
                continue;
            }

            if (lit.Length == 0)
            {
                litStart = i;
            }

            lit.Append(c);
        }

        Flush();
        return parts;
    }

    private static int CloseIn(string raw, int open)
    {
        int depth = 0;
        for (int i = open; i < raw.Length; i++)
        {
            char c = raw[i];
            if (c == '"' || c == '\'')
            {
                i = SkipLiteral(raw, i);
                if (i < 0)
                {
                    return -1;
                }
            }
            else if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static string CollapseWhitespace(string s)
    {
        var sb = new StringBuilder(s.Length);
        bool space = false;
        foreach (char c in s)
        {
            if (char.IsWhiteSpace(c))
            {
                if (!space)
                {
                    sb.Append(' ');
                }

                space = true;
            }
            else
            {
                sb.Append(c);
                space = false;
            }
        }

        return sb.ToString();
    }

    // Character references in an expression are HTML's (a quote written &quot; inside a quoted attribute), but the text of a C# string
    // or character literal is the author's and stays as written.
    private static string DecodeOutsideLiterals(string expr)
    {
        if (expr.IndexOf('&') < 0)
        {
            return expr;
        }

        var sb = new StringBuilder();
        int from = 0;
        for (int i = 0; i < expr.Length; i++)
        {
            if (expr[i] is '"' or '\'')
            {
                int end = SkipLiteral(expr, i);
                if (end < 0)
                {
                    break;
                }

                sb.Append(Decode(expr.Substring(from, i - from))).Append(expr, i, end - i + 1);
                from = end + 1;
                i = end;
            }
        }

        return sb.Append(Decode(expr.Substring(from))).ToString();
    }

    private static string Decode(string s)
    {
        if (s.IndexOf('&') < 0)
        {
            return s;
        }

        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '&')
            {
                int semi = s.IndexOf(';', i);
                if (semi > i && semi - i <= 10)
                {
                    string name = s.Substring(i + 1, semi - i - 1);
                    string? rep = name switch
                    {
                        "lt" => "<",
                        "gt" => ">",
                        "amp" => "&",
                        "quot" => "\"",
                        "apos" => "'",
                        "nbsp" => "\u00a0",
                        "lbrace" => "{",
                        "rbrace" => "}",
                        _ => null,
                    };
                    if (rep is null && name.Length > 1 && name[0] == '#')
                    {
                        bool hex = name[1] == 'x' || name[1] == 'X';
                        if (int.TryParse(name.Substring(hex ? 2 : 1), hex ? System.Globalization.NumberStyles.HexNumber : System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int cp) && cp > 0 && cp <= 0x10FFFF && (cp < 0xD800 || cp > 0xDFFF))
                        {
                            rep = char.ConvertFromUtf32(cp);
                        }
                    }

                    if (rep is not null)
                    {
                        sb.Append(rep);
                        i = semi;
                        continue;
                    }
                }
            }

            sb.Append(s[i]);
        }

        return sb.ToString();
    }

    private void OpenTag(List<TElement> stack)
    {
        int start = _i;
        _i++;
        int nameStart = _i;
        while (_i < _t.Length && (char.IsLetterOrDigit(_t[_i]) || _t[_i] == '-' || _t[_i] == '_' || _t[_i] == ':' || _t[_i] == '.'))
        {
            _i++;
        }

        var el = new TElement { Tag = _t.Substring(nameStart, _i - nameStart), Start = start };
        bool selfClose = false;
        while (true)
        {
            SkipWs();
            if (_i >= _t.Length)
            {
                Errors.Add(new TemplateError(start, _t.Length, "Unterminated tag '<" + el.Tag + "'; add '>'"));
                return;
            }

            if (_t[_i] == '>')
            {
                _i++;
                break;
            }

            if (Starts("/>"))
            {
                _i += 2;
                selfClose = true;
                break;
            }

            if (_t[_i] == '<')
            {
                Errors.Add(new TemplateError(start, _i, "Unterminated tag '<" + el.Tag + "'; add '>'"));
                break;
            }

            Attr? a = ParseAttr();
            if (a is null)
            {
                _i++;
                continue;
            }

            el.Attrs.Add(a);
        }

        el.End = _i;
        Add(stack, el);
        if (selfClose || (Void.Contains(el.Tag) && !el.IsComponent))
        {
            return;
        }

        stack.Add(el);
    }

    private void SkipWs()
    {
        while (_i < _t.Length && char.IsWhiteSpace(_t[_i]))
        {
            _i++;
        }
    }

    private Attr? ParseAttr()
    {
        int s = _i;
        while (_i < _t.Length && !char.IsWhiteSpace(_t[_i]) && _t[_i] != '=' && _t[_i] != '>' && _t[_i] != '/' && _t[_i] != '<')
        {
            _i++;
        }

        if (_i == s)
        {
            if (_t[_i] == '/')
            {
                _i++;
            }
            else
            {
                Errors.Add(new TemplateError(_i, _i + 1, "Unexpected '" + _t[_i] + "' in a tag"));
            }

            return null;
        }

        string name = _t.Substring(s, _i - s);
        int save = _i;
        SkipWs();
        if (_i >= _t.Length || _t[_i] != '=')
        {
            _i = save;
            return new Attr(name, s, false, new List<Part>(), _i, _i);
        }

        _i++;
        SkipWs();
        if (_i >= _t.Length)
        {
            Errors.Add(new TemplateError(s, _t.Length, "Attribute '" + name + "' has no value"));
            return null;
        }

        int vs;
        string raw;
        if (_t[_i] == '"' || _t[_i] == '\'')
        {
            char q = _t[_i];
            vs = _i + 1;
            // A quote inside a {expression} does not end the value.
            int j = vs;
            while (j < _t.Length && _t[j] != q)
            {
                if (_t[j] == '{' && !(j + 1 < _t.Length && _t[j + 1] == '{'))
                {
                    int close = FindClose(j);
                    if (close < 0)
                    {
                        break;
                    }

                    j = close + 1;
                    continue;
                }

                if (_t[j] == '{')
                {
                    j++;
                }

                j++;
            }

            if (j >= _t.Length)
            {
                Errors.Add(new TemplateError(s, _t.Length, "Unterminated value for attribute '" + name + "'; add the closing " + q));
                _i = _t.Length;
                return null;
            }

            raw = _t.Substring(vs, j - vs);
            _i = j + 1;
        }
        else
        {
            vs = _i;
            if (_t[_i] == '{')
            {
                int close = FindClose(_i);
                _i = close < 0 ? _t.Length : close + 1;
            }
            else
            {
                while (_i < _t.Length && !char.IsWhiteSpace(_t[_i]) && _t[_i] != '>')
                {
                    _i++;
                }
            }

            raw = _t.Substring(vs, _i - vs);
        }

        List<Part> parts = ParseParts(raw, vs, collapse: false);
        return new Attr(name, s, true, parts, vs, _i);
    }

    private void CloseTag(List<TElement> stack)
    {
        int start = _i;
        int end = _t.IndexOf('>', _i);
        if (end < 0)
        {
            Errors.Add(new TemplateError(start, _t.Length, "Unterminated closing tag; add '>'"));
            _i = _t.Length;
            return;
        }

        string name = _t.Substring(_i + 2, end - _i - 2).Trim();
        _i = end + 1;
        if (stack.Count == 0)
        {
            Errors.Add(new TemplateError(start, _i, "Closing tag '</" + name + ">' has no matching open tag"));
            return;
        }

        TElement top = stack[stack.Count - 1];
        if (top.Tag != name)
        {
            Errors.Add(new TemplateError(start, _i, "Closing tag '</" + name + ">' does not match '<" + top.Tag + ">'; close '" + top.Tag + "' first"));
            // Recover when an outer element matches, closing what is in between.
            int idx = stack.FindLastIndex(e => e.Tag == name);
            if (idx < 0)
            {
                return;
            }

            while (stack.Count > idx + 1)
            {
                stack.RemoveAt(stack.Count - 1);
            }

            top = stack[stack.Count - 1];
        }

        top.End = _i;
        stack.RemoveAt(stack.Count - 1);
    }
}
