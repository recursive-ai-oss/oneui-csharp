using System.Globalization;

namespace OneUI.Canvas;

/// <summary>
/// Checks the CSS values the canvas setters take, so a context can ignore an invalid one the way the HTML Standard says (the setter does
/// nothing and the old value stays). Grammar only: it does not resolve relative units or look colours up.
/// </summary>
internal static class CanvasCssValues
{
    private static readonly string[] LengthUnits =
    [
        "px", "em", "rem", "ex", "rex", "ch", "rch", "cap", "rcap", "ic", "ric", "lh", "rlh", "vw", "vh", "vi", "vb", "vmin", "vmax",
        "svw", "svh", "lvw", "lvh", "dvw", "dvh", "cqw", "cqh", "cqi", "cqb", "cqmin", "cqmax", "cm", "mm", "q", "in", "pt", "pc",
    ];

    private static readonly string[] AngleUnits = ["deg", "grad", "rad", "turn"];

    private static readonly string[] ColorFunctions = ["rgb", "rgba", "hsl", "hsla", "hwb", "lab", "lch", "oklab", "oklch", "color", "color-mix", "light-dark"];

    /// <summary>A CSS <c>&lt;length&gt;</c>: a number with a unit, or a bare 0, or a <c>calc()</c>-style function (not evaluated).</summary>
    public static bool IsLength(ReadOnlySpan<char> text)
    {
        text = text.Trim();
        if (IsMathFunction(text))
        {
            return true;
        }

        return TryNumber(text, out double value, out ReadOnlySpan<char> unit) && (unit.Length == 0 ? value == 0 : IsUnit(unit, LengthUnits));
    }

    /// <summary>Whether a language tag is well formed (BCP 47 shape: alphanumeric subtags of one to eight characters, the first alphabetic) or <c>inherit</c>.</summary>
    public static bool IsLanguage(string text)
    {
        if (text == "inherit")
        {
            return true;
        }

        if (text.Length == 0)
        {
            return false;
        }

        string[] subtags = text.Split('-');
        for (int i = 0; i < subtags.Length; i++)
        {
            string t = subtags[i];
            if (t.Length is < 1 or > 8)
            {
                return false;
            }

            foreach (char c in t)
            {
                if (!char.IsAsciiLetterOrDigit(c) || (i == 0 && !char.IsAsciiLetter(c)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Checks a CSS filter value (Filter Effects Module Level 1): <c>none</c>, or a list of <c>blur()</c>, <c>brightness()</c>, <c>contrast()</c>,
    /// <c>drop-shadow()</c>, <c>grayscale()</c>, <c>hue-rotate()</c>, <c>invert()</c>, <c>opacity()</c>, <c>saturate()</c>, <c>sepia()</c> and
    /// <c>url()</c>, with the arguments each takes.
    /// </summary>
    public static bool IsFilter(string text)
    {
        ReadOnlySpan<char> s = text.AsSpan().Trim();
        if (s.IsEmpty)
        {
            return false;
        }

        if (s.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        int i = 0;
        int count = 0;
        while (i < s.Length)
        {
            while (i < s.Length && IsSpace(s[i]))
            {
                i++;
            }

            if (i >= s.Length)
            {
                break;
            }

            int nameStart = i;
            while (i < s.Length && (char.IsAsciiLetter(s[i]) || s[i] == '-'))
            {
                i++;
            }

            if (i == nameStart || i >= s.Length || s[i] != '(')
            {
                return false;
            }

            string name = s[nameStart..i].ToString().ToLowerInvariant();
            int close = Matching(s, i);
            if (close < 0)
            {
                return false;
            }

            ReadOnlySpan<char> args = s[(i + 1)..close].Trim();
            if (!FilterFunction(name, args))
            {
                return false;
            }

            i = close + 1;
            count++;
        }

        return count > 0;
    }

    private static bool FilterFunction(string name, ReadOnlySpan<char> args)
    {
        switch (name)
        {
            case "url":
                return args.Length > 0;
            case "blur":
                return args.IsEmpty || (IsLength(args) && args[0] != '-');
            case "hue-rotate":
                return args.IsEmpty || IsAngleOrZero(args);
            case "brightness" or "contrast" or "grayscale" or "invert" or "opacity" or "saturate" or "sepia":
                if (args.IsEmpty)
                {
                    return true;
                }

                if (IsMathFunction(args))
                {
                    return true;
                }

                // <number> | <percentage>, never negative.
                return TryNumber(args, out double v, out ReadOnlySpan<char> unit) && v >= 0 && (unit.Length == 0 || unit.SequenceEqual("%"));
            case "drop-shadow":
                return DropShadow(args);
            default:
                return false;
        }
    }

    private static bool DropShadow(ReadOnlySpan<char> args)
    {
        // [ <color>? && <length>{2,3} ]: the colour may come first or last, the lengths stay together.
        List<string> tokens = Tokens(args);
        if (tokens.Count < 2 || tokens.Count > 4)
        {
            return false;
        }

        int lengths = 0;
        int colors = 0;
        int lastLength = -1;
        int firstLength = -1;
        for (int k = 0; k < tokens.Count; k++)
        {
            if (IsLength(tokens[k]))
            {
                lengths++;
                firstLength = firstLength < 0 ? k : firstLength;
                lastLength = k;
            }
            else if (IsColor(tokens[k]))
            {
                colors++;
            }
            else
            {
                return false;
            }
        }

        if (lengths is < 2 or > 3 || colors > 1 || lastLength - firstLength + 1 != lengths)
        {
            return false;
        }

        // A negative blur radius is invalid; the offsets may be negative.
        int blurIndex = firstLength + 2;
        return lengths < 3 || !tokens[blurIndex].StartsWith('-');
    }

    private static bool IsColor(string t)
    {
        if (t.Length == 0)
        {
            return false;
        }

        if (t[0] == '#')
        {
            return t.Length is 4 or 5 or 7 or 9 && IsHexTail(t.AsSpan(1));
        }

        int paren = t.IndexOf('(', StringComparison.Ordinal);
        if (paren > 0)
        {
            return t.EndsWith(')') && Array.IndexOf(ColorFunctions, t[..paren].ToLowerInvariant()) >= 0;
        }

        // A colour keyword: letters only (the engine knows which names exist).
        foreach (char c in t)
        {
            if (!char.IsAsciiLetter(c))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsHexTail(ReadOnlySpan<char> s)
    {
        foreach (char c in s)
        {
            if (!char.IsAsciiHexDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsAngleOrZero(ReadOnlySpan<char> s)
    {
        s = s.Trim();
        if (IsMathFunction(s))
        {
            return true;
        }

        return TryNumber(s, out double v, out ReadOnlySpan<char> unit) && (unit.Length == 0 ? v == 0 : IsUnit(unit, AngleUnits));
    }

    private static bool IsMathFunction(ReadOnlySpan<char> s)
    {
        foreach (string f in (ReadOnlySpan<string>)["calc(", "min(", "max(", "clamp("])
        {
            if (s.StartsWith(f, StringComparison.OrdinalIgnoreCase) && s[^1] == ')' && Matching(s, f.Length - 1) == s.Length - 1)
            {
                return true;
            }
        }

        return false;
    }

    private static List<string> Tokens(ReadOnlySpan<char> s)
    {
        var tokens = new List<string>();
        int i = 0;
        while (i < s.Length)
        {
            if (IsSpace(s[i]))
            {
                i++;
                continue;
            }

            int start = i;
            int depth = 0;
            while (i < s.Length && (depth > 0 || !IsSpace(s[i])))
            {
                if (s[i] == '(')
                {
                    depth++;
                }
                else if (s[i] == ')')
                {
                    depth--;
                }

                i++;
            }

            tokens.Add(s[start..i].ToString());
        }

        return tokens;
    }

    private static int Matching(ReadOnlySpan<char> s, int open)
    {
        int depth = 0;
        for (int i = open; i < s.Length; i++)
        {
            if (s[i] == '(')
            {
                depth++;
            }
            else if (s[i] == ')' && --depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\r' or '\f';

    private static bool IsUnit(ReadOnlySpan<char> unit, string[] units)
    {
        foreach (string u in units)
        {
            if (unit.Equals(u, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryNumber(ReadOnlySpan<char> s, out double value, out ReadOnlySpan<char> unit)
    {
        value = 0;
        unit = default;
        int i = 0;
        if (i < s.Length && (s[i] is '+' or '-'))
        {
            i++;
        }

        int digits = 0;
        while (i < s.Length && char.IsAsciiDigit(s[i]))
        {
            i++;
            digits++;
        }

        if (i < s.Length && s[i] == '.')
        {
            i++;
            while (i < s.Length && char.IsAsciiDigit(s[i]))
            {
                i++;
                digits++;
            }
        }

        if (digits == 0)
        {
            return false;
        }

        if (i < s.Length && (s[i] is 'e' or 'E'))
        {
            int j = i + 1;
            if (j < s.Length && (s[j] is '+' or '-'))
            {
                j++;
            }

            if (j < s.Length && char.IsAsciiDigit(s[j]))
            {
                while (j < s.Length && char.IsAsciiDigit(s[j]))
                {
                    j++;
                }

                i = j;
            }
        }

        if (!double.TryParse(s[..i], NumberStyles.Float, CultureInfo.InvariantCulture, out value) || !double.IsFinite(value))
        {
            return false;
        }

        unit = s[i..];
        return true;
    }
}
