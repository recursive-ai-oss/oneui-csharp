using System;

namespace OneUI.Generators.Css;

/// <summary>
/// Which properties a pseudo-element's rule may set. CSS Pseudo-Elements 4 lists them for the highlight pseudo-elements (section 3.2),
/// <c>::first-line</c> (2.1.2), <c>::first-letter</c> (2.2.4) and <c>::placeholder</c> (4.3, the <c>::first-line</c> set); CSS Lists 3 lists
/// them for <c>::marker</c>. A property outside the list is parsed and then ignored by every engine, so the build refuses it instead.
/// The generated and element-backed pseudo-elements (<c>::before</c>, <c>::after</c>, <c>::backdrop</c>, <c>::file-selector-button</c>,
/// the range parts) take every property.
/// </summary>
internal static class PseudoElementProperties
{
    private static readonly string[] HighlightNames = { "color", "background-color", "text-shadow", "text-underline-position", "text-underline-offset", "fill", "stroke", "stroke-width", "fill-color", "stroke-color" };
    private static readonly string[] HighlightPrefixes = { "text-decoration" };

    private static readonly string[] MarkerNames = { "color", "white-space", "text-combine-upright", "unicode-bidi", "direction", "content", "text-shadow" };
    private static readonly string[] MarkerPrefixes = { "font", "animation", "transition" };

    private static readonly string[] InlineNames =
    {
        "color", "opacity", "word-spacing", "letter-spacing", "line-height", "white-space", "white-space-collapse", "word-break", "line-break", "overflow-wrap",
        "word-wrap", "hyphens", "hyphenate-character", "hyphenate-limit-chars", "tab-size", "text-transform", "text-shadow", "text-rendering", "text-wrap",
        "text-wrap-mode", "text-wrap-style", "text-justify", "text-spacing-trim", "text-autospace", "vertical-align", "ruby-position", "baseline-shift",
        "alignment-baseline", "dominant-baseline", "baseline-source", "line-fit-edge", "inline-sizing", "text-box", "text-box-trim", "text-box-edge",
        "-webkit-text-fill-color", "-webkit-font-smoothing", "-webkit-text-stroke", "-webkit-text-stroke-color", "-webkit-text-stroke-width",
    };

    private static readonly string[] InlinePrefixes = { "font", "background", "text-decoration", "text-underline", "text-emphasis", "animation", "transition" };

    private static readonly string[] LetterNames = { "box-shadow", "float", "clear" };
    private static readonly string[] LetterPrefixes = { "margin", "padding", "border", "initial-letter" };

    /// <summary>True when <paramref name="property"/> may be set in a rule whose subject is <c>::<paramref name="pseudoElement"/></c>.</summary>
    public static bool Allows(string pseudoElement, string property)
    {
        string p = property.Trim().ToLowerInvariant();
        if (p.StartsWith("--", StringComparison.Ordinal))
        {
            return true;
        }

        switch (pseudoElement)
        {
            case "selection":
            case "spelling-error":
            case "grammar-error":
                return Matches(p, HighlightNames, HighlightPrefixes);
            case "marker":
                return Matches(p, MarkerNames, MarkerPrefixes);
            case "first-line":
            case "placeholder":
                return Matches(p, InlineNames, InlinePrefixes);
            case "first-letter":
                return Matches(p, InlineNames, InlinePrefixes) || Matches(p, LetterNames, LetterPrefixes);
            default:
                return true;
        }
    }

    /// <summary>The sentence the diagnostic uses to say what the pseudo-element does take.</summary>
    public static string Describe(string pseudoElement) => pseudoElement switch
    {
        "selection" or "spelling-error" or "grammar-error" =>
            "a highlight pseudo-element takes color, background-color, text-decoration and its longhands, text-underline-position, text-underline-offset, text-shadow, fill, stroke, stroke-width, fill-color, stroke-color and custom properties (CSS Pseudo-Elements 4, section 3.2)",
        "marker" => "::marker takes font properties, color, white-space, text-combine-upright, unicode-bidi, direction, content, text-shadow, animation and transition properties and custom properties (CSS Lists 3)",
        "first-line" => "::first-line takes font, color, opacity, background, inline text, text-decoration, vertical-align and ruby-position properties and custom properties (CSS Pseudo-Elements 4, section 2.1.2)",
        "placeholder" => "::placeholder takes what ::first-line takes: font, color, opacity, background, inline text and text-decoration properties and custom properties (CSS Pseudo-Elements 4, section 4.3)",
        _ => "::first-letter takes what ::first-line takes, plus margin, padding, border, box-shadow, initial-letter and float (CSS Pseudo-Elements 4, section 2.2.4)",
    };

    private static bool Matches(string p, string[] names, string[] prefixes)
    {
        foreach (string n in names)
        {
            if (p == n)
            {
                return true;
            }
        }

        foreach (string prefix in prefixes)
        {
            if (p == prefix || p.StartsWith(prefix + "-", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
