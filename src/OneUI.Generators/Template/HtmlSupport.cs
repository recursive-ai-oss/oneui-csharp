using System;
using System.Collections.Generic;

namespace OneUI.Generators.Template;

/// <summary>The HTML elements and attributes a template may use (WHATWG HTML, "Elements" and "Attributes" indices) and the DOM events it may bind.</summary>
internal static class HtmlSupport
{
    private static readonly HashSet<string> Elements = Set(
        "a abbr address area article aside audio b bdi bdo blockquote br button canvas caption cite code col colgroup data datalist dd del details dfn dialog div dl dt " +
        "em fieldset figcaption figure footer form h1 h2 h3 h4 h5 h6 header hgroup hr i img input ins kbd label legend li main map mark menu meter nav ol optgroup option " +
        "output p picture pre progress q rp rt ruby s samp search section select slot small source span strong sub summary sup table tbody td template textarea tfoot th " +
        "thead time tr track u ul var video wbr iframe");

    private static readonly Dictionary<string, string> Unsupported = new Dictionary<string, string>
    {
        ["script"] = "components are C# classes; put behavior in the class",
        ["style"] = "put styles in the component's .css file next to the template",
        ["link"] = "put styles in the component's .css file",
        ["meta"] = "a component is a fragment, not a document",
        ["base"] = "a component is a fragment, not a document",
        ["title"] = "a component is a fragment, not a document",
        ["head"] = "a component is a fragment, not a document",
        ["body"] = "a component is a fragment, not a document",
        ["html"] = "a component is a fragment, not a document",
        ["object"] = "embedded content is not supported",
        ["embed"] = "embedded content is not supported",
        ["noscript"] = "there is no scripting to turn off",
    };

    private static readonly HashSet<string> Global = Set(
        "id class style title lang dir hidden tabindex role accesskey contenteditable draggable spellcheck translate inert autofocus enterkeyhint inputmode nonce popover is part exportparts slot autocapitalize autocorrect writingsuggestions itemid itemprop itemref itemscope itemtype headingoffset headingreset");

    private static readonly Dictionary<string, HashSet<string>> PerElement = new Dictionary<string, HashSet<string>>
    {
        ["a"] = Set("href target rel download hreflang type referrerpolicy ping"),
        ["area"] = Set("alt coords shape href target download rel ping referrerpolicy"),
        ["audio"] = Set("src controls autoplay loop muted preload crossorigin controlslist disableremoteplayback loading"),
        ["video"] = Set("src controls autoplay loop muted preload crossorigin poster width height playsinline controlslist disableremoteplayback disablepictureinpicture loading"),
        ["blockquote"] = Set("cite"),
        ["q"] = Set("cite"),
        ["button"] = Set("type disabled name value form formaction formmethod formtarget formenctype formnovalidate popovertarget popovertargetaction command commandfor"),
        ["canvas"] = Set("width height"),
        ["col"] = Set("span"),
        ["colgroup"] = Set("span"),
        ["data"] = Set("value"),
        ["del"] = Set("cite datetime"),
        ["ins"] = Set("cite datetime"),
        ["details"] = Set("open name"),
        ["dialog"] = Set("open closedby"),
        ["fieldset"] = Set("disabled name form"),
        ["form"] = Set("action method enctype target novalidate autocomplete name accept-charset rel"),
        ["iframe"] = Set("src srcdoc name sandbox allow allowfullscreen loading referrerpolicy width height"),
        ["img"] = Set("src alt width height loading decoding srcset sizes crossorigin referrerpolicy usemap ismap fetchpriority controls"),
        ["input"] = Set("type name value checked disabled readonly required placeholder min max step minlength maxlength size pattern multiple accept autocomplete list form formaction formmethod formtarget formenctype formnovalidate src alt width height dirname capture popovertarget popovertargetaction command commandfor webkitdirectory colorspace alpha switch"),
        ["label"] = Set("for form"),
        ["li"] = Set("value"),
        ["map"] = Set("name"),
        ["meter"] = Set("value min max low high optimum"),
        ["ol"] = Set("start reversed type"),
        ["optgroup"] = Set("label disabled"),
        ["option"] = Set("value selected disabled label"),
        ["output"] = Set("for form name"),
        ["progress"] = Set("value max"),
        ["select"] = Set("name multiple disabled required size form autocomplete"),
        ["slot"] = Set("name"),
        ["source"] = Set("src srcset type media sizes width height"),
        ["td"] = Set("colspan rowspan headers"),
        ["th"] = Set("colspan rowspan headers scope abbr"),
        ["textarea"] = Set("name rows cols placeholder disabled readonly required maxlength minlength wrap autocomplete form dirname"),
        ["time"] = Set("datetime"),
        ["track"] = Set("src kind srclang label default"),
    };

    /// <summary>Boolean attributes: present or absent.</summary>
    public static readonly HashSet<string> BooleanAttributes = Set(
        "disabled checked readonly required selected multiple hidden autofocus open reversed controls autoplay loop muted default novalidate formnovalidate ismap inert playsinline itemscope disableremoteplayback disablepictureinpicture webkitdirectory alpha allowfullscreen headingreset switch");

    /// <summary>The DOM events markup may bind with <c>on:</c> and the payload class of each; must match <c>OneUI.Components.DomEvents</c>.</summary>
    public static readonly Dictionary<string, string> Events = BuildEvents();

    /// <summary>The events only the page's window carries, bound with <c>&lt;window on:type&gt;</c>; must match <c>OneUI.Components.DomEvents</c>. The window also takes every type in <see cref="Events"/>.</summary>
    public static readonly Dictionary<string, string> WindowEvents = new Dictionary<string, string>
    {
        ["resize"] = "ResizeEvent",
        ["visibilitychange"] = "VisibilityChangeEvent",
        ["beforeprint"] = "DomEvent",
        ["afterprint"] = "DomEvent",
        ["online"] = "DomEvent",
        ["offline"] = "DomEvent",
        ["languagechange"] = "DomEvent",
        ["pageshow"] = "DomEvent",
        ["pagehide"] = "DomEvent",
    };

    /// <summary>The events only the page's document carries, bound with <c>&lt;document on:type&gt;</c>. The document also takes every type in <see cref="Events"/>.</summary>
    public static readonly Dictionary<string, string> DocumentEvents = new Dictionary<string, string>
    {
        ["visibilitychange"] = "VisibilityChangeEvent",
        ["fullscreenchange"] = "DomEvent",
        ["fullscreenerror"] = "DomEvent",
    };

    public static bool IsKnownElement(string tag) => Elements.Contains(tag);

    private static readonly HashSet<string> ReservedCustomNames = Set(
        "annotation-xml color-profile font-face font-face-src font-face-uri font-face-format font-face-name missing-glyph");

    /// <summary>Whether a tag is written like a custom element: it has a hyphen, and (a capital first letter being a component) does not start with a capital.</summary>
    public static bool LooksLikeCustomElement(string tag) => tag.Length > 0 && !char.IsUpper(tag[0]) && tag.IndexOf('-') >= 0;

    /// <summary>
    /// Checks a tag against "valid custom element name" (HTML Standard 4.13.2): a lower-case ASCII letter, then PCENChar, with a hyphen
    /// somewhere, and not one of the names the platform reserves.
    /// </summary>
    /// <param name="tag">The tag as written.</param>
    /// <param name="problem">What is wrong, or null.</param>
    /// <returns>Whether the name is valid.</returns>
    public static bool IsValidCustomElementName(string tag, out string? problem)
    {
        problem = null;
        if (tag.Length == 0 || tag[0] < 'a' || tag[0] > 'z')
        {
            problem = "it must start with a lower-case ASCII letter";
            return false;
        }

        if (tag.IndexOf('-') < 0)
        {
            problem = "it must contain a hyphen";
            return false;
        }

        foreach (char c in tag)
        {
            if (!IsPcenChar(c))
            {
                problem = c >= 'A' && c <= 'Z' ? "it must be lower-case" : "'" + c + "' is not allowed in a custom element name";
                return false;
            }
        }

        if (ReservedCustomNames.Contains(tag))
        {
            problem = "'" + tag + "' is reserved by HTML and SVG";
            return false;
        }

        return true;
    }

    // PCENChar of the HTML Standard. Names are read a UTF-16 unit at a time and the parser only passes letters and digits through, so the astral range (U+10000 to U+EFFFF) never reaches here.
    private static bool IsPcenChar(char c) =>
        c == '-' || c == '.' || c == '_' || c == '\u00B7' || (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z')
        || (c >= '\u00C0' && c <= '\u00D6') || (c >= '\u00D8' && c <= '\u00F6') || (c >= '\u00F8' && c <= '\u037D') || (c >= '\u037F' && c <= '\u1FFF')
        || c == '\u200C' || c == '\u200D' || c == '\u203F' || c == '\u2040' || (c >= '\u2070' && c <= '\u218F') || (c >= '\u2C00' && c <= '\u2FEF')
        || (c >= '\u3001' && c <= '\uD7FF') || (c >= '\uF900' && c <= '\uFDCF') || (c >= '\uFDF0' && c <= '\uFFFD');

    public static bool TryUnsupported(string tag, out string reason) => Unsupported.TryGetValue(tag, out reason!);

    public static bool IsKnownAttribute(string tag, string name)
    {
        if (name.StartsWith("data-", StringComparison.Ordinal) || name.StartsWith("aria-", StringComparison.Ordinal) || Global.Contains(name))
        {
            return true;
        }

        return PerElement.TryGetValue(tag, out HashSet<string>? set) && set.Contains(name);
    }

    private static readonly HashSet<string> ReferrerPolicies = Set("no-referrer no-referrer-when-downgrade origin origin-when-cross-origin same-origin strict-origin strict-origin-when-cross-origin unsafe-url");

    private static readonly char[] AsciiSpace = { ' ', '\t', '\n', '\r', '\f' };

    private static readonly HashSet<string> SandboxTokens = Set(
        "allow-downloads allow-forms allow-modals allow-orientation-lock allow-pointer-lock allow-popups allow-popups-to-escape-sandbox allow-presentation allow-same-origin allow-scripts " +
        "allow-storage-access-by-user-activation allow-top-navigation allow-top-navigation-by-user-activation allow-top-navigation-to-custom-protocols");

    /// <summary>
    /// Checks a fixed value of an <c>iframe</c> attribute against the HTML Standard (the iframe element, "Referrer policy attributes", "Lazy loading attributes",
    /// "Dimension attributes"), so a typo is a build error rather than a silent default. Returns what is wrong, or null.
    /// </summary>
    public static string? IframeValueProblem(string name, string value)
    {
        switch (name)
        {
            case "loading":
                return value.Equals("eager", StringComparison.OrdinalIgnoreCase) || value.Equals("lazy", StringComparison.OrdinalIgnoreCase) ? null : "it must be 'eager' or 'lazy'";
            case "referrerpolicy":
                return value.Length == 0 || ReferrerPolicies.Contains(value.ToLowerInvariant()) ? null : "it must be one of " + string.Join(", ", ReferrerPolicies);
            case "sandbox":
                foreach (string t in value.Split(AsciiSpace, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!SandboxTokens.Contains(t.ToLowerInvariant()))
                    {
                        return "'" + t + "' is not a sandbox keyword; they are " + string.Join(", ", SandboxTokens);
                    }
                }

                return null;
            case "width":
            case "height":
                string v = value.Trim();
                if (v.EndsWith("%", StringComparison.Ordinal))
                {
                    v = v.Substring(0, v.Length - 1);
                }

                if (v.Length == 0 || v.Length > 9)
                {
                    return "it must be a whole number of pixels or a percentage";
                }

                foreach (char ch in v)
                {
                    if (ch is < '0' or > '9')
                    {
                        return "it must be a whole number of pixels or a percentage";
                    }
                }

                return null;
            default:
                return null;
        }
    }

    public static bool SupportsValueBinding(string tag) => tag == "input" || tag == "textarea" || tag == "select";

    private static Dictionary<string, string> BuildEvents()
    {
        var d = new Dictionary<string, string>();
        void Add(string payload, string types)
        {
            foreach (string t in types.Split(' '))
            {
                d[t] = payload;
            }
        }

        // Keep in step with OneUI.Components.DomEvents.PayloadOf; a test compares the two.
        Add("MouseEvent", "click dblclick auxclick contextmenu mousedown mouseup mousemove mouseenter mouseleave mouseover mouseout");
        Add("PointerEvent", "pointerdown pointerup pointermove pointerover pointerout pointerenter pointerleave pointercancel gotpointercapture lostpointercapture");
        Add("WheelEvent", "wheel");
        Add("KeyboardEvent", "keydown keyup keypress");
        Add("InputEvent", "input change beforeinput");
        Add("CompositionEvent", "compositionstart compositionupdate compositionend");
        Add("ClipboardEvent", "copy cut paste");
        Add("DragEvent", "drag dragstart dragend dragenter dragleave dragover drop");
        Add("TouchEvent", "touchstart touchmove touchend touchcancel");
        Add("FocusEvent", "focus blur focusin focusout");
        Add("DomEvent", "submit reset scroll load error toggle select selectstart selectionchange");
        Add("DomEvent", "loadstart durationchange loadedmetadata loadeddata progress canplay canplaythrough play playing pause waiting seeking seeked timeupdate volumechange ratechange ended emptied abort stalled");
        Add("DomEvent", "suspend command animationstart animationend animationiteration animationcancel transitionrun transitionstart transitionend transitioncancel");
        Add("DomEvent", "cancel close beforetoggle slotchange cuechange formdata invalid contextlost contextrestored scrollend beforematch fullscreenchange fullscreenerror enterpictureinpicture leavepictureinpicture");
        return d;
    }

    private static HashSet<string> Set(string words) => new HashSet<string>(words.Split(' '));
}
