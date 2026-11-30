using System;
using System.Collections.Generic;

namespace OneUI.Generators.Template;

/// <summary>
/// The SVG elements and attributes a template may use inside <c>&lt;svg&gt;</c> (SVG 2: "Element index", "Attribute index" and the
/// presentation attributes). The set is what the native renderer draws as inline SVG; names are case-sensitive (<c>viewBox</c>).
/// </summary>
internal static class SvgSupport
{
    private static readonly HashSet<string> Elements = Set(
        "svg g defs symbol use path circle ellipse rect line polyline polygon linearGradient radialGradient stop clipPath mask title desc");

    private static readonly Dictionary<string, string> Unsupported = new Dictionary<string, string>
    {
        ["text"] = "the native renderer does not draw text inside an inline SVG yet; put the text in an HTML element beside the icon",
        ["tspan"] = "the native renderer does not draw text inside an inline SVG yet; put the text in an HTML element beside the icon",
        ["textPath"] = "the native renderer does not draw text inside an inline SVG yet",
        ["foreignObject"] = "HTML cannot be embedded inside an SVG; place the HTML element beside it",
        ["style"] = "put styles in the component's .css file or in a style attribute",
        ["script"] = "components are C# classes; put behaviour in the class",
        ["image"] = "use an HTML <img> element",
        ["a"] = "links inside an SVG are not supported; wrap the <svg> in an HTML <a>",
        ["animate"] = "SVG animation is not supported; animate with CSS or component state",
        ["animateTransform"] = "SVG animation is not supported; animate with CSS or component state",
        ["animateMotion"] = "SVG animation is not supported; animate with CSS or component state",
        ["set"] = "SVG animation is not supported; animate with CSS or component state",
        ["filter"] = "SVG filters are not supported; use the CSS filter property on the <svg>",
        ["pattern"] = "SVG patterns are not supported; use a gradient or a CSS background",
        ["marker"] = "SVG markers are not supported; draw the marker as a shape",
    };

    private static readonly HashSet<string> Global = Set("id class style tabindex role lang xmlns");

    /// <summary>SVG 2 presentation attributes the renderer understands, valid on every supported element.</summary>
    private static readonly HashSet<string> Presentation = Set(
        "fill fill-opacity fill-rule stroke stroke-width stroke-linecap stroke-linejoin stroke-miterlimit stroke-dasharray stroke-dashoffset " +
        "stroke-opacity opacity color transform transform-origin clip-path clip-rule mask display visibility overflow vector-effect paint-order " +
        "shape-rendering stop-color stop-opacity");

    private static readonly Dictionary<string, HashSet<string>> PerElement = new Dictionary<string, HashSet<string>>
    {
        ["svg"] = Set("viewBox width height preserveAspectRatio x y focusable"),
        ["symbol"] = Set("viewBox preserveAspectRatio x y width height"),
        ["use"] = Set("href x y width height"),
        ["path"] = Set("d pathLength"),
        ["circle"] = Set("cx cy r pathLength"),
        ["ellipse"] = Set("cx cy rx ry pathLength"),
        ["rect"] = Set("x y width height rx ry pathLength"),
        ["line"] = Set("x1 y1 x2 y2 pathLength"),
        ["polyline"] = Set("points pathLength"),
        ["polygon"] = Set("points pathLength"),
        ["linearGradient"] = Set("x1 y1 x2 y2 gradientUnits gradientTransform spreadMethod href"),
        ["radialGradient"] = Set("cx cy r fx fy fr gradientUnits gradientTransform spreadMethod href"),
        ["stop"] = Set("offset"),
        ["clipPath"] = Set("clipPathUnits"),
        ["mask"] = Set("maskUnits maskContentUnits x y width height"),
    };

    public static bool IsKnownElement(string tag) => Elements.Contains(tag);

    public static bool TryUnsupported(string tag, out string reason) => Unsupported.TryGetValue(tag, out reason!);

    public static string ElementList => "svg, g, defs, symbol, use, path, circle, ellipse, rect, line, polyline, polygon, linearGradient, radialGradient, stop, clipPath, mask, title, desc";

    public static bool IsKnownAttribute(string tag, string name)
    {
        if (name.StartsWith("data-", StringComparison.Ordinal) || name.StartsWith("aria-", StringComparison.Ordinal) || Global.Contains(name) || Presentation.Contains(name))
        {
            return true;
        }

        return PerElement.TryGetValue(tag, out HashSet<string>? set) && set.Contains(name);
    }

    private static HashSet<string> Set(string words) => new HashSet<string>(words.Split(' '), StringComparer.Ordinal);
}
