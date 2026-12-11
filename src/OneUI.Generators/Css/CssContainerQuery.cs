using System;
using System.Collections.Generic;
using System.Linq;

namespace OneUI.Generators.Css;

/// <summary>
/// Checks the prelude of an <c>@container</c> rule (CSS Conditional 5 section 3): an optional container name, then a condition made of
/// size features in parentheses joined by <c>and</c>, <c>or</c> and <c>not</c>. Only what the renderer evaluates is accepted: the
/// size features of the container's content box, and <c>style()</c> queries on custom properties. <c>scroll-state()</c> is refused,
/// because the renderer never answers it, so its rules would never apply.
/// </summary>
internal static class CssContainerQuery
{
    private static readonly string[] SizeFeatures = { "width", "height", "inline-size", "block-size", "aspect-ratio" };

    private static readonly string[] AllFeatures = { "width", "height", "inline-size", "block-size", "aspect-ratio", "orientation" };

    private static readonly string[] Words = { "not", "and", "or", "only" };

    /// <summary>Returns a message naming the problem and the fix, or null when the prelude is a query the renderer evaluates.</summary>
    public static string? Check(string prelude)
    {
        string text = prelude.Trim();
        if (text.Length == 0)
        {
            return "'@container' needs a condition, for example '@container (min-width: 400px)'";
        }

        List<Cv>? tokens = CssValueTokens.Parse(text);
        if (tokens is null || tokens.Count == 0)
        {
            return "Unbalanced parentheses or quotes in the '@container' condition '" + text + "'";
        }

        int i = 0;
        if (tokens[0].Kind == CvKind.Ident && Array.IndexOf(Words, tokens[0].Text.ToLowerInvariant()) < 0)
        {
            if (string.Equals(tokens[0].Text, "none", StringComparison.OrdinalIgnoreCase))
            {
                return "'none' is not a container name; name the container with 'container-name' and use that name here";
            }

            i = 1;
        }

        if (i >= tokens.Count)
        {
            return "'@container " + text + "' names a container but has no condition; add one such as '(min-width: 400px)'";
        }

        string? error = Condition(text, tokens, ref i);
        if (error is not null)
        {
            return error;
        }

        return i < tokens.Count ? "Unexpected '" + text.Substring(tokens[i].Start, tokens[i].End - tokens[i].Start) + "' in the '@container' condition; join conditions with 'and', 'or' or 'not'" : null;
    }

    private static string? Condition(string text, List<Cv> tokens, ref int i)
    {
        if (tokens[i].Kind == CvKind.Ident && string.Equals(tokens[i].Text, "not", StringComparison.OrdinalIgnoreCase))
        {
            i++;
            if (i >= tokens.Count)
            {
                return "'not' needs a condition in parentheses after it";
            }

            return InParens(text, tokens[i++]);
        }

        string? error = InParens(text, tokens[i++]);
        if (error is not null)
        {
            return error;
        }

        string? joiner = null;
        while (i < tokens.Count && tokens[i].Kind == CvKind.Ident)
        {
            string word = tokens[i].Text.ToLowerInvariant();
            if (word != "and" && word != "or")
            {
                return "Unexpected '" + tokens[i].Text + "' in the '@container' condition; join conditions with 'and' or 'or'";
            }

            if (joiner is not null && joiner != word)
            {
                return "'and' and 'or' cannot be mixed without parentheses in an '@container' condition";
            }

            joiner = word;
            i++;
            if (i >= tokens.Count)
            {
                return "'" + word + "' needs a condition in parentheses after it";
            }

            error = InParens(text, tokens[i++]);
            if (error is not null)
            {
                return error;
            }
        }

        return null;
    }

    private static string? InParens(string text, Cv v)
    {
        if (v.Kind == CvKind.Function)
        {
            if (v.Text == "style")
            {
                return v.Kids is { Count: > 0 } ? null : "'style()' needs a custom property query, for example 'style(--theme: dark)'";
            }

            if (v.Text == "scroll-state")
            {
                return "'scroll-state()' container queries are not evaluated by the renderer, so their rules would never apply; use a size query, or a class the component toggles";
            }

            return "'" + v.Text + "()' is not a container query; use a feature in parentheses such as '(min-width: 400px)', 'style()' or a nested condition";
        }

        if (v.Kind != CvKind.Paren || v.Kids is null || v.Kids.Count == 0)
        {
            return "Expected a condition in parentheses in the '@container' query, such as '(min-width: 400px)'";
        }

        List<Cv> inner = v.Kids;
        if (inner[0].Kind == CvKind.Paren || inner[0].Kind == CvKind.Function || (inner[0].Kind == CvKind.Ident && string.Equals(inner[0].Text, "not", StringComparison.OrdinalIgnoreCase)))
        {
            int j = 0;
            string? error = Condition(text, inner, ref j);
            return error ?? (j < inner.Count ? "Unexpected '" + text.Substring(inner[j].Start, inner[j].End - inner[j].Start) + "' inside parentheses of the '@container' condition" : null);
        }

        return Feature(text, inner);
    }

    // (width), (min-width: 400px), (width >= 400px), (400px <= width < 800px)
    private static string? Feature(string text, List<Cv> t)
    {
        int colon = t.FindIndex(x => x.Kind == CvKind.Delim && x.Text == ":");
        int op = t.FindIndex(x => x.Kind == CvKind.Delim && (x.Text == "<" || x.Text == ">" || x.Text == "="));
        if (colon >= 0)
        {
            if (colon != 1 || t[0].Kind != CvKind.Ident || t.Count < 3)
            {
                return "A container feature is written '(name: value)'; found '(" + Slice(text, t, 0, t.Count) + ")'";
            }

            string name = t[0].Text.ToLowerInvariant();
            string bare = name.StartsWith("min-", StringComparison.Ordinal) || name.StartsWith("max-", StringComparison.Ordinal) ? name.Substring(4) : name;
            string? bad = FeatureName(bare, name != bare, t[0].Text);
            return bad ?? Value(bare, Slice(text, t, 2, t.Count), t[0].Text);
        }

        if (op < 0)
        {
            if (t.Count != 1 || t[0].Kind != CvKind.Ident)
            {
                return "A container feature is written '(name)', '(name: value)' or '(name >= value)'; found '(" + Slice(text, t, 0, t.Count) + ")'";
            }

            return FeatureName(t[0].Text.ToLowerInvariant(), false, t[0].Text);
        }

        // Range context: the feature name is the one identifier that is not a keyword of a value, and sits beside the comparison.
        var parts = new List<(string Kind, string Text)>();
        int p = 0;
        string? feature = null;
        var values = new List<string>();
        while (p < t.Count)
        {
            if (t[p].Kind == CvKind.Delim && (t[p].Text == "<" || t[p].Text == ">" || t[p].Text == "="))
            {
                p++;
                if (p < t.Count && t[p].Kind == CvKind.Delim && t[p].Text == "=")
                {
                    p++;
                }

                parts.Add(("op", string.Empty));
                continue;
            }

            int start = p;
            while (p < t.Count && !(t[p].Kind == CvKind.Delim && (t[p].Text == "<" || t[p].Text == ">" || t[p].Text == "=")))
            {
                p++;
            }

            string operand = Slice(text, t, start, p);
            if (p - start == 1 && t[start].Kind == CvKind.Ident && Array.IndexOf(SizeFeatures, t[start].Text.ToLowerInvariant()) >= 0 || (p - start == 1 && t[start].Kind == CvKind.Ident && string.Equals(t[start].Text, "orientation", StringComparison.OrdinalIgnoreCase)))
            {
                if (feature is not null)
                {
                    return "A range container feature names the feature once; found '(" + Slice(text, t, 0, t.Count) + ")'";
                }

                feature = t[start].Text.ToLowerInvariant();
            }
            else
            {
                values.Add(operand);
            }

            parts.Add(("operand", operand));
        }

        if (feature is null)
        {
            string guess = t.Where(x => x.Kind == CvKind.Ident).Select(x => x.Text.ToLowerInvariant()).FirstOrDefault() ?? string.Empty;
            return FeatureName(guess, false, guess) ?? "A range container feature has to name one of " + string.Join(", ", SizeFeatures) + "; found '(" + Slice(text, t, 0, t.Count) + ")'";
        }

        if (feature == "orientation")
        {
            return "'orientation' is compared with ':' ('(orientation: landscape)'), not with a range operator";
        }

        foreach (string v in values)
        {
            string? bad = Value(feature, v, feature);
            if (bad is not null)
            {
                return bad;
            }
        }

        return null;
    }

    private static string? FeatureName(string name, bool prefixed, string written)
    {
        if (name == "orientation")
        {
            return prefixed ? "'" + written + "' does not exist; 'orientation' takes no 'min-' or 'max-' prefix" : null;
        }

        if (Array.IndexOf(SizeFeatures, name) >= 0)
        {
            return null;
        }

        string? near = null;
        int best = 3;
        foreach (string f in AllFeatures)
        {
            int d = Edit(name, f);
            if (d < best)
            {
                best = d;
                near = f;
            }
        }

        return "'" + written + "' is not a container feature the renderer evaluates; use " + string.Join(", ", SizeFeatures) + " or orientation" + (near is null ? string.Empty : " (did you mean '" + near + "'?)");
    }

    private static string? Value(string feature, string value, string written)
    {
        string syntax = feature == "orientation" ? "portrait | landscape"
            : feature == "aspect-ratio" ? "<number [0,\u221E]> [ / <number [0,\u221E]> ]?"
            : "<length [0,\u221E]>";
        if (CssValueSyntax.Check(syntax, value) != CssOutcome.NoMatch)
        {
            return null;
        }

        string expected = feature == "orientation" ? "'portrait' or 'landscape'" : feature == "aspect-ratio" ? "a ratio such as '16 / 9'" : "a non-negative length such as '400px'";
        return "'" + value + "' is not a value for the container feature '" + written + "'; expected " + expected;
    }

    private static string Slice(string text, List<Cv> t, int from, int to) =>
        from >= to ? string.Empty : text.Substring(t[from].Start, t[to - 1].End - t[from].Start);

    private static int Edit(string a, string b)
    {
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

            int[] tmp = prev;
            prev = cur;
            cur = tmp;
        }

        return prev[b.Length];
    }
}
