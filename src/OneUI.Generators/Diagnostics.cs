using Microsoft.CodeAnalysis;

namespace OneUI.Generators;

/// <summary>The diagnostics the markup compiler reports. Ids are stable; docs/diagnostics.md lists each with its fix.</summary>
internal static class Diag
{
    private const string Category = "OneUI.Markup";

    /// <summary>The docs folder of the release that ships this generator (tag <c>v&lt;version&gt;</c>), so a diagnostic never explains behavior of a later version. The version is the assembly's, set from the package version at build time.</summary>
    internal static readonly string Docs = "https://github.com/recursive-ai-oss/oneui-csharp/blob/v" + ReleaseVersion() + "/docs/";

    private static string ReleaseVersion()
    {
        System.Version v = typeof(Diag).Assembly.GetName().Version!;
        return v.Major + "." + v.Minor + "." + System.Math.Max(v.Build, 0);
    }

    // Each diagnostic links to its row in docs/diagnostics.md; the CSS ones to the CSS support page, which lists what is accepted.
    private static DiagnosticDescriptor E(string id, string title, string message, DiagnosticSeverity sev = DiagnosticSeverity.Error) =>
        new(id, title, message, Category, sev, isEnabledByDefault: true,
            helpLinkUri: string.CompareOrdinal(id, "OUI0100") >= 0 && string.CompareOrdinal(id, "OUI0109") <= 0 ? Docs + "css-support.md" : Docs + "diagnostics.md#" + id.ToLowerInvariant());

    public static readonly DiagnosticDescriptor NoClass = E("OUI0001", "Template has no component class",
        "Template '{0}' has no class named '{1}'; declare 'public partial class {1}' next to it");
    public static readonly DiagnosticDescriptor AmbiguousClass = E("OUI0002", "Template matches several classes",
        "Template '{0}' matches several classes named '{1}'; keep the template in the same folder as the class you mean");
    public static readonly DiagnosticDescriptor BadClass = E("OUI0003", "Class cannot be a markup component",
        "Class '{0}' {1}");
    public static readonly DiagnosticDescriptor TemplateSyntax = E("OUI0004", "Template syntax error", "{0}");
    public static readonly DiagnosticDescriptor BadState = E("OUI0005", "State property cannot be generated", "{0}");

    public static readonly DiagnosticDescriptor UnknownElement = E("OUI0010", "Unknown element",
        "Unknown element '<{0}>'; use an HTML element, or a component class name (capitalised, e.g. '<TodoItem>') defined in this project or a referenced assembly");
    public static readonly DiagnosticDescriptor UnknownAttribute = E("OUI0011", "Unknown attribute",
        "'<{0}>' has no attribute '{1}'; check the spelling, or use a data-* or aria-* attribute");
    public static readonly DiagnosticDescriptor UnknownDirective = E("OUI0012", "Unknown directive",
        "Unknown directive '{0}:'; the directives are on:, bind:, class: and style:");
    public static readonly DiagnosticDescriptor UnsupportedElement = E("OUI0013", "Element not supported in a template",
        "'<{0}>' is not supported in a component template: {1}");
    public static readonly DiagnosticDescriptor InlineEventAttribute = E("OUI0014", "Inline event attribute",
        "'{0}' is an HTML event attribute; bind the event with 'on:{1}=\"Handler\"'");
    public static readonly DiagnosticDescriptor DynamicStyle = E("OUI0015", "Dynamic style attribute",
        "A 'style' attribute cannot contain '{{...}}'; bind one property at a time with 'style:color=\"{{expr}}\"'");

    public static readonly DiagnosticDescriptor UnknownEvent = E("OUI0020", "Unknown event",
        "Unknown DOM event '{0}'; known events: {1}");
    public static readonly DiagnosticDescriptor HandlerNotFound = E("OUI0021", "Handler not found",
        "Class '{0}' has no method '{1}'; declare 'void {1}()' or 'void {1}({2} e)', or write an expression in braces: on:{3}=\"{{count++}}\"");
    public static readonly DiagnosticDescriptor HandlerSignature = E("OUI0022", "Handler signature mismatch",
        "Method '{0}' cannot handle '{1}': it must return void and take no parameters or one parameter of type {2}");

    public static readonly DiagnosticDescriptor ExpressionSyntax = E("OUI0030", "Invalid expression", "Invalid C# expression in binding: {0}");
    public static readonly DiagnosticDescriptor UnknownName = E("OUI0031", "Unknown name in binding", "{0}; declare it in the component class or fix the name");
    public static readonly DiagnosticDescriptor TypeMismatch = E("OUI0032", "Binding type mismatch", "{0}");

    public static readonly DiagnosticDescriptor BindUnsupported = E("OUI0040", "Cannot bind this", "'bind:{0}' is not supported on '<{1}>': {2}");
    public static readonly DiagnosticDescriptor BindTarget = E("OUI0041", "Binding target not assignable",
        "A two-way binding needs a settable property or field of the component, such as a [State] property: {0}");

    public static readonly DiagnosticDescriptor ElseWithoutIf = E("OUI0050", "else without if",
        "'<template {0}>' must directly follow a '<template if=\"{{...}}\">' or '<template else-if=\"{{...}}\">' sibling");
    public static readonly DiagnosticDescriptor EachSyntax = E("OUI0051", "Invalid each",
        "{0}; write '<template each=\"{{Items}}\" item=\"todo\" key=\"{{todo.Id}}\">'");
    public static readonly DiagnosticDescriptor ControlAttribute = E("OUI0052", "Invalid control attribute", "{0}");

    public static readonly DiagnosticDescriptor UnknownParameter = E("OUI0060", "Unknown component parameter",
        "Component '{0}' has no parameter '{1}'; mark a property with [Param] to accept it (parameters: {2})");
    public static readonly DiagnosticDescriptor MissingParameter = E("OUI0061", "Missing required parameter",
        "Component '{0}' requires parameter '{1}'");
    public static readonly DiagnosticDescriptor LiteralParameter = E("OUI0062", "Parameter literal not supported",
        "Parameter '{0}' is {1}; pass it as an expression in braces: {0}=\"{{...}}\"");
    public static readonly DiagnosticDescriptor UnknownSlot = E("OUI0063", "Unknown slot",
        "Component '{0}' has no slot '{1}'");

    public static readonly DiagnosticDescriptor AmbiguousComponent = E("OUI0064", "Component name matches several referenced components",
        "Component '{0}' is declared in several referenced assemblies ({1}); rename one, or declare a component of that name in this project to choose it");

    public static readonly DiagnosticDescriptor InvalidCustomElementName = E("OUI0080", "Invalid custom element name",
        "'{0}' is not a valid custom element name: {1}; names are lower-case, contain a hyphen and are not reserved (HTML Standard, valid custom element name)");
    public static readonly DiagnosticDescriptor UnknownProxyProperty = E("OUI0081", "Unknown property of a script element",
        "Script element '<{0}>' ({1}) has no settable public property '{2}' (properties: {3}); HTML global attributes, 'data-*' and 'aria-*' are always allowed");
    public static readonly DiagnosticDescriptor UnknownProxyEvent = E("OUI0082", "Unknown event of a script element",
        "Script element '<{0}>' ({1}) has no event '{2}'{3}");
    public static readonly DiagnosticDescriptor ProxyPropertyValue = E("OUI0083", "Property value not supported",
        "Property '{1}' of '<{0}>' {2}");
    public static readonly DiagnosticDescriptor UnknownProxySlot = E("OUI0084", "Unknown slot of a script element",
        "Script element '<{0}>' ({1}) declares no slot '{2}' (slots: {3})", DiagnosticSeverity.Warning);

    public static readonly DiagnosticDescriptor TemplateDirective = E("OUI0085", "Templates take no '@' directives",
        "A template takes no '@' directives, so '{0}' would be shown as text; component namespaces come from the C# class's 'using' directives and the project's types, not from the template");

    public static readonly DiagnosticDescriptor PageTarget = E("OUI0087", "Invalid window or document element", "{0}");
    public static readonly DiagnosticDescriptor ForwardTarget = E("OUI0088", "Invalid forward-attrs target", "{0}");
    public static readonly DiagnosticDescriptor ForwardedAttribute = E("OUI0089", "Attribute cannot be forwarded",
        "'{1}' is not a parameter of '{0}', and '{0}' forwards its other attributes to its <{2}>, which {3}");
    public static readonly DiagnosticDescriptor CanvasSize = E("OUI0086", "Invalid canvas size",
        "'{0}=\"{1}\"' on '<canvas>' is not a non-negative integer; the bitmap size is a whole number of pixels (HTML Standard, canvas element), and anything else would silently become the default of {2}");

    public static readonly DiagnosticDescriptor IframeValue = E("OUI0090", "Invalid iframe attribute value",
        "'{0}=\"{1}\"' on '<iframe>' is not valid: {2}; a browser would ignore it and use the default");

    public static readonly DiagnosticDescriptor RefAttribute = E("OUI0070", "Invalid ref", "{0}");

    public static readonly DiagnosticDescriptor CssSyntax = E("OUI0100", "CSS syntax error", "{0}");
    public static readonly DiagnosticDescriptor CssProperty = E("OUI0101", "Unsupported CSS property",
        "CSS property '{0}' is not supported by the renderer{1}");
    public static readonly DiagnosticDescriptor CssValue = E("OUI0102", "Invalid CSS value", "'{0}' is not a valid value for '{1}'; expected {2}");
    public static readonly DiagnosticDescriptor CssUnsupported = E("OUI0103", "Unsupported CSS construct", "{0}");

    // Checks added after 1.6.1 under the same ids. They warn and leave the output alone, so that an update does not break a build.
    public static readonly DiagnosticDescriptor CssValueWarning = E("OUI0102", "Invalid CSS value",
        "'{0}' is not a valid value for '{1}'; expected {2}", DiagnosticSeverity.Warning);
    public static readonly DiagnosticDescriptor CssUnsupportedWarning = E("OUI0103", "Unsupported CSS construct", "{0}", DiagnosticSeverity.Warning);

    public static readonly DiagnosticDescriptor CssPseudoProperty = E("OUI0104", "CSS property not allowed in a pseudo-element",
        "'{0}' does not apply to '{1}': {2}");

    public static readonly DiagnosticDescriptor CssContainer = E("OUI0105", "Invalid @container query", "{0}");
    public static readonly DiagnosticDescriptor CssRule = E("OUI0106", "Invalid @property or @counter-style rule", "{0}");

    public static readonly DiagnosticDescriptor Internal = E("OUI0110", "Generated code error",
        "The markup compiler produced code that does not compile: {0}");
}
