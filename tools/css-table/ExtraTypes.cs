namespace CssTable;

/// <summary>
/// Value types the property table names but the engine's matcher does not define (it checks those properties with typed code instead).
/// Written from the specifications named beside each group, so the generator can check the same properties. The engine's own
/// definitions win where both exist.
/// </summary>
internal static class ExtraTypes
{
    /// <summary>Properties whose table entry cannot be matched as written; the value definition from the specification replaces it.</summary>
    public static readonly Dictionary<string, string> Properties = new(StringComparer.Ordinal)
    {
        // CSS Backgrounds 3 section 2.10 writes the layers as "[ <bg-layer> , ]* <final-bg-layer>"; the table has "<bg-layer>#? , <final-bg-layer>".
        ["background"] = "[ <bg-layer> , ]* <final-bg-layer>",
    };

    public static readonly Dictionary<string, string> All = new(StringComparer.Ordinal)
    {
        // CSS Display 3 section 2.
        ["display-outside"] = "block | inline | run-in",
        ["display-inside"] = "flow | flow-root | table | flex | grid | ruby",
        ["display-listitem"] = "<display-outside>? && [ flow | flow-root ]? && list-item",
        ["display-internal"] = "table-row-group | table-header-group | table-footer-group | table-row | table-cell | table-column-group | table-column | table-caption | ruby-base | ruby-text | ruby-base-container | ruby-text-container",
        ["display-box"] = "contents | none",
        // The legacy two-keyword forms of CSS Display 3 section 2.7, and the prefixed box types browsers still accept.
        ["display-legacy"] = "inline-block | inline-table | inline-flex | inline-grid | -webkit-box | -webkit-inline-box",
        // CSS Box Alignment 3 section 4.
        ["self-position"] = "center | start | end | self-start | self-end | flex-start | flex-end",
        ["content-distribution"] = "space-between | space-around | space-evenly | stretch",
        ["content-position"] = "center | start | end | flex-start | flex-end",
        ["overflow-position"] = "unsafe | safe",
        ["baseline-position"] = "[ first | last ]? && baseline",
        // CSS Easing 2 section 2 and CSS Transitions 2 and CSS Animations 2.
        ["easing-function"] = "linear | ease | ease-in | ease-out | ease-in-out | step-start | step-end | <linear()> | cubic-bezier(<number>#{4}) | steps(<integer> [ , [ jump-start | jump-end | jump-none | jump-both | start | end ] ]?)",
        ["single-animation-direction"] = "normal | reverse | alternate | alternate-reverse",
        ["single-animation-fill-mode"] = "none | forwards | backwards | both",
        ["single-animation-iteration-count"] = "infinite | <number [0,\u221E]>",
        ["single-animation-play-state"] = "running | paused",
        ["single-animation-composition"] = "replace | add | accumulate",
        ["single-animation-timeline"] = "auto | none | <dashed-ident> | <scroll()> | <view()>",
        ["keyframes-name"] = "<custom-ident> | <string>",
        ["single-animation"] = "<time> || <easing-function> || <time> || <single-animation-iteration-count> || <single-animation-direction> || <single-animation-fill-mode> || <single-animation-play-state> || [ none | <keyframes-name> ] || <single-animation-timeline>",
        ["single-transition-property"] = "all | <custom-ident>",
        ["transition-behavior-value"] = "normal | allow-discrete",
        ["single-transition"] = "[ none | <single-transition-property> ] || <time> || <easing-function> || <time> || <transition-behavior-value>",
        // CSS Backgrounds 3 section 3 and CSS Images 4.
        ["bg-image"] = "none | <image>",
        ["bg-position"] = "<position>",
        ["bg-layer"] = "<bg-image> || <position> [ / <bg-size> ]? || <repeat-style> || [ scroll | fixed | local ] || <visual-box> || <visual-box>",
        ["final-bg-layer"] = "<color> || <bg-image> || <position> [ / <bg-size> ]? || <repeat-style> || [ scroll | fixed | local ] || <visual-box> || <visual-box>",
        ["repetition"] = "repeat | space | round | no-repeat",
        ["image-1D"] = "<image>",
        ["mask-reference"] = "none | <image> | <url>",
        ["opacity-value"] = "<number> | <percentage>",
        // CSS Fonts 4.
        ["absolute-size"] = "xx-small | x-small | small | medium | large | x-large | xx-large | xxx-large",
        ["relative-size"] = "larger | smaller",
        ["font-weight-absolute"] = "normal | bold | <number [1,1000]>",
        ["font-family-name"] = "<string> | <custom-ident>+",
        ["generic-font-family"] = "serif | sans-serif | cursive | fantasy | monospace | system-ui | ui-serif | ui-sans-serif | ui-monospace | ui-rounded | emoji | math | fangsong",
        ["system-font-family-name"] = "caption | icon | menu | message-box | small-caption | status-bar",
        ["font-variant-css2"] = "normal | small-caps",
        ["font-width-css3"] = "normal | ultra-condensed | extra-condensed | condensed | semi-condensed | semi-expanded | expanded | extra-expanded | ultra-expanded",
        ["common-lig-values"] = "common-ligatures | no-common-ligatures",
        ["discretionary-lig-values"] = "discretionary-ligatures | no-discretionary-ligatures",
        ["historical-lig-values"] = "historical-ligatures | no-historical-ligatures",
        ["contextual-alt-values"] = "contextual | no-contextual",
        ["numeric-figure-values"] = "lining-nums | oldstyle-nums",
        ["numeric-spacing-values"] = "proportional-nums | tabular-nums",
        ["numeric-fraction-values"] = "diagonal-fractions | stacked-fractions",
        ["east-asian-variant-values"] = "jis78 | jis83 | jis90 | jis04 | simplified | traditional",
        ["east-asian-width-values"] = "full-width | proportional-width",
        ["font-feature-value-name"] = "<custom-ident>",
        // CSS Basic UI 4 section 4.
        ["outline-line-style"] = "none | dotted | dashed | solid | double | groove | ridge | inset | outset",
        // SVG 2 section 13.
        ["paint"] = "none | <color> | <url> [ none | <color> ]? | context-fill | context-stroke",
        ["marker-ref"] = "none | <url>",
        // CSS Anchor Positioning 1.
        ["anchor-name"] = "<dashed-ident>",
    };
}
