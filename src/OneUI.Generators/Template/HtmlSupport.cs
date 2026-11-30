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
        "thead time tr track u ul var video wbr");

    private static readonly Dictionary<string, string> Unsupported = new Dictionary<string, string>
    {
        ["script"] = "components are C# classes; put behaviour in the class",
        ["style"] = "put styles in the component's .css file next to the template",
        ["link"] = "put styles in the component's .css file",
        ["meta"] = "a component is a fragment, not a document",
        ["base"] = "a component is a fragment, not a document",
        ["title"] = "a component is a fragment, not a document",
        ["head"] = "a component is a fragment, not a document",
        ["body"] = "a component is a fragment, not a document",
        ["html"] = "a component is a fragment, not a document",
        ["iframe"] = "embedded documents are not supported",
        ["object"] = "embedded content is not supported",
        ["embed"] = "embedded content is not supported",
        ["noscript"] = "there is no scripting to turn off",
        ["svg"] = "SVG is not supported yet",
    };

    private static readonly HashSet<string> Global = Set(
        "id class style title lang dir hidden tabindex role accesskey contenteditable draggable spellcheck translate inert autofocus enterkeyhint inputmode nonce popover is part exportparts");

    private static readonly Dictionary<string, HashSet<string>> PerElement = new Dictionary<string, HashSet<string>>
    {
        ["a"] = Set("href target rel download hreflang type referrerpolicy ping"),
        ["area"] = Set("alt coords shape href target download rel"),
        ["audio"] = Set("src controls autoplay loop muted preload crossorigin"),
        ["video"] = Set("src controls autoplay loop muted preload crossorigin poster width height playsinline"),
        ["blockquote"] = Set("cite"),
        ["q"] = Set("cite"),
        ["button"] = Set("type disabled name value form formaction formmethod formtarget formenctype formnovalidate popovertarget popovertargetaction"),
        ["canvas"] = Set("width height"),
        ["col"] = Set("span"),
        ["colgroup"] = Set("span"),
        ["data"] = Set("value"),
        ["del"] = Set("cite datetime"),
        ["ins"] = Set("cite datetime"),
        ["details"] = Set("open name"),
        ["dialog"] = Set("open"),
        ["fieldset"] = Set("disabled name form"),
        ["form"] = Set("action method enctype target novalidate autocomplete name accept-charset"),
        ["img"] = Set("src alt width height loading decoding srcset sizes crossorigin referrerpolicy usemap ismap"),
        ["input"] = Set("type name value checked disabled readonly required placeholder min max step minlength maxlength size pattern multiple accept autocomplete list form formaction formmethod formtarget formenctype formnovalidate src alt width height dirname capture"),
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
        "disabled checked readonly required selected multiple hidden autofocus open reversed controls autoplay loop muted default novalidate formnovalidate ismap inert playsinline");

    /// <summary>The DOM events markup may bind with <c>on:</c> and the payload class of each; must match <c>OneUI.Components.DomEvents</c>.</summary>
    public static readonly Dictionary<string, string> Events = BuildEvents();

    public static bool IsKnownElement(string tag) => Elements.Contains(tag);

    public static bool TryUnsupported(string tag, out string reason) => Unsupported.TryGetValue(tag, out reason!);

    public static bool IsKnownAttribute(string tag, string name)
    {
        if (name.StartsWith("data-", StringComparison.Ordinal) || name.StartsWith("aria-", StringComparison.Ordinal) || Global.Contains(name))
        {
            return true;
        }

        return PerElement.TryGetValue(tag, out HashSet<string>? set) && set.Contains(name);
    }

    public static bool SupportsValueBinding(string tag) => tag == "input" || tag == "textarea" || tag == "select";

    private static Dictionary<string, string> BuildEvents()
    {
        var d = new Dictionary<string, string>();
        foreach (string t in "click dblclick auxclick contextmenu mousedown mouseup mousemove mouseenter mouseleave mouseover mouseout pointerdown pointerup pointermove wheel".Split(' '))
        {
            d[t] = "MouseEvent";
        }

        d["keydown"] = "KeyboardEvent";
        d["keyup"] = "KeyboardEvent";
        d["input"] = "InputEvent";
        d["change"] = "InputEvent";
        foreach (string t in "focus blur focusin focusout".Split(' '))
        {
            d[t] = "FocusEvent";
        }

        foreach (string t in "submit reset scroll load error toggle select".Split(' '))
        {
            d[t] = "DomEvent";
        }

        return d;
    }

    private static HashSet<string> Set(string words) => new HashSet<string>(words.Split(' '));
}
