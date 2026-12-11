# Diagnostics

The markup compiler reports every problem with a stable id, at the line and column in the `.html` or `.css` file. A template that has any error still produces a stub class, so the only errors you see are the ones listed here. A diagnostic about an element is reported at the element's opening `<`.

| Id | Meaning | Fix |
|---|---|---|
| <a id="oui0001"></a>OUI0001 | A template has no class with its file name. | Declare `public partial class Name` for `Name.html`. |
| <a id="oui0002"></a>OUI0002 | Several classes match the template's name. | Put the template in the same folder as the class you mean. |
| <a id="oui0003"></a>OUI0003 | The class cannot be a markup component: not `partial`, generic, nested, static, or it derives from something other than `Component`. | Make it a top-level, non-generic `partial class` and drop the base. |
| <a id="oui0004"></a>OUI0004 | The template is not well formed: unclosed or mismatched tag, unterminated `{`, bad attribute. | Close the tag or brace; write `{{` for a literal brace. |
| <a id="oui0005"></a>OUI0005 | A `[State]` or `[Param]` property cannot be generated: not `partial`, static, no setter, or more than 63. | `[State] public partial int Count { get; set; }`. |
| <a id="oui0010"></a>OUI0010 | Unknown element or component. | Use an HTML element, a component class name starting with a capital letter, or a custom element (a lower-case name with a hyphen, such as `<x-chart>`). |
| <a id="oui0011"></a>OUI0011 | The element has no such attribute. | Fix the spelling; `data-*` and `aria-*` are always allowed. |
| <a id="oui0012"></a>OUI0012 | Unknown directive prefix. | The directives are `on:`, `bind:`, `class:` and `style:`. |
| <a id="oui0013"></a>OUI0013 | The element is not allowed in a component template (`script`, `style`, `iframe`, ...), or not allowed inside `<svg>` (SVG text, HTML elements, components, slots, animation, filters). | Use the class for behavior and the `.css` file for styles; inside `<svg>` use the shapes listed in `markup.md`; put text in an HTML element beside the icon. |
| <a id="oui0014"></a>OUI0014 | An HTML event attribute such as `onclick`. | Use `on:click="Handler"`. |
| <a id="oui0015"></a>OUI0015 | `style="..."` contains `{...}`. | Bind one property at a time: `style:color="{expr}"`. |
| <a id="oui0020"></a>OUI0020 | Unknown DOM event in `on:`. | The message lists the events; [events.md](events.md) has the table by family. |
| <a id="oui0021"></a>OUI0021 | The handler method does not exist. | Declare it, or write an expression in braces: `on:click="{count++}"`. |
| <a id="oui0022"></a>OUI0022 | The handler must return `void` and take no parameter or the event payload type. | `void M()` or `void M(MouseEvent e)`. |
| <a id="oui0030"></a>OUI0030 | A binding is not a valid C# expression. | Fix the expression. |
| <a id="oui0031"></a>OUI0031 | A binding names something that does not exist. | Declare the member in the class, or fix the name. |
| <a id="oui0032"></a>OUI0032 | A binding has the wrong type (a condition that is not `bool`, a parameter of another type). | Convert the value. |
| <a id="oui0040"></a>OUI0040 | `bind:` on an element that cannot be bound. | `bind:value` on `input`, `textarea`, `select`; `bind:checked` on checkbox and radio inputs. |
| <a id="oui0041"></a>OUI0041 | The `bind:` target cannot be assigned. | Bind a `[State]` property or a settable member. |
| <a id="oui0050"></a>OUI0050 | `else` or `else-if` without a preceding `if`. | Put it directly after the `<template if>` sibling. |
| <a id="oui0051"></a>OUI0051 | `each` is malformed or has no `key`. | `<template each="{Items}" item="x" key="{x.Id}">`. |
| <a id="oui0052"></a>OUI0052 | A control attribute is malformed (`if` without a condition, plain `<template>`, a `slot` template outside a component). | Give it a condition in braces. |
| <a id="oui0060"></a>OUI0060 | The component has no such parameter. | Mark the property `[Param]`. |
| <a id="oui0061"></a>OUI0061 | A required parameter is missing. | Pass it. |
| <a id="oui0062"></a>OUI0062 | A literal cannot become the parameter's type. | Use `Name="{expr}"`. |
| <a id="oui0063"></a>OUI0063 | The component has no such slot. | Use a name from its `<slot name="...">`. |
| <a id="oui0064"></a>OUI0064 | Two referenced assemblies declare a component with this name, and the project declares none. | Rename one, or declare a component of that name in the project to choose it. |
| <a id="oui0070"></a>OUI0070 | `ref` is not `ref="{Member}"`, or is on a component tag. | Bind an element: `<input ref="{Search}" />` with `ElementRef Search { get; } = new();`. |
| <a id="oui0080"></a>OUI0080 | A tag with a hyphen is not a valid custom element name: it must start with a lower-case ASCII letter, be lower-case throughout, and not be one of the names HTML and SVG reserve (`annotation-xml`, `color-profile`, `font-face`, `font-face-src`, `font-face-uri`, `font-face-format`, `font-face-name`, `missing-glyph`). | Rename the element: `<x-chart>`, `<my-player>`. |
| <a id="oui0081"></a>OUI0081 | An attribute on a custom element with a typed proxy is neither an HTML global attribute (`id`, `class`, `slot`, `data-*`, `aria-*`, ...) nor a public settable property of the proxy class. | Fix the spelling (`max-items` and `maxItems` both find `MaxItems`), or add the property to the proxy. |
| <a id="oui0082"></a>OUI0082 | `on:` names an event the proxy class does not declare (and that is not a standard DOM event), or the declared event is not a delegate that returns `void`. | Declare `public event Action<Args>? Name;` on the proxy; the message lists its events. |
| <a id="oui0083"></a>OUI0083 | A proxy property cannot be set from markup: its type is not string, bool, a number or an enum, the text is not a value of its type, or text and expressions are mixed in a non-string property. | Pass an expression in braces, or give the property one of those types. |
| <a id="oui0084"></a>OUI0084 | Warning: a child's `slot="name"` names a slot the proxy does not declare with `JsSlot`. | Fix the name, or declare the slot on the proxy. |
| <a id="oui0085"></a>OUI0085 | A line at the top of the template starts with `@` and a letter (`@using OneApp.Kit`, `@inherits X`): directives of another template language, which would be shown as text. An `@` inside text is ordinary text. | Delete the line. Templates take no `@` directives; component namespaces come from the `using` directives of the component's C# class and the project's types. |
| <a id="oui0086"></a>OUI0086 | A `<canvas>` has a literal `width` or `height` that is not a non-negative whole number (`width="abc"`, `height="1.5"`), which the browser would turn into the default size. | Write digits (`width="320"`) or bind the size: `width="{W}"`. See [canvas.md](canvas.md). |
| <a id="oui0087"></a>OUI0087 | `<window>` or `<document>` has an attribute other than `on:event`, or has content. | Write `<window on:resize="OnResize" />`; the message names the problem. An event the target does not carry is `OUI0020`. See [events.md](events.md). |
| <a id="oui0100"></a>OUI0100 | CSS syntax error. | Fix the declaration or rule. |
| <a id="oui0101"></a>OUI0101 | The CSS property is not supported by the renderer. | The message suggests the closest name; [css-properties.md](css-properties.md) lists every property accepted. |
| <a id="oui0102"></a>OUI0102 | The value is not valid for the property: a keyword the property does not take, a length with an unknown unit, a malformed hex colour, a number where a length is needed, a function with the wrong arguments. The value is matched against the property's specification grammar, the same one the renderer uses. | The message names the grammar and its keywords and, for a misspelt keyword, the nearest one (`stickyy` is `did you mean 'sticky'?`). Values with `var()`, `env()`, `attr()` or a binding are not checked. See [css-support.md](css-support.md). |
| <a id="oui0103"></a>OUI0103 | A CSS construct is not supported in a component stylesheet (`@import`, `@scope`, `@starting-style`, `@page`, an at-rule that cannot nest inside a style rule, `&` with no parent rule, a rule nested under a pseudo-element that does not start from `&`, unknown pseudo-classes and pseudo-elements, a pseudo-element inside `:is()`/`:not()`, a pseudo-element chain the specification does not allow, a `::scroll-button()` direction that is not one of the ten keywords or `*`, `:target-current` after a pseudo-element other than `::scroll-marker`). | Move it to the app's global styles, or use a name from [css-support.md](css-support.md). |
| <a id="oui0104"></a>OUI0104 | A property that does not apply to the pseudo-element the rule styles (for example `padding` in `::selection`). | The message lists what the pseudo-element takes; move the declaration to the element's own rule. |
| <a id="oui0105"></a>OUI0105 | An `@container` query is not one the renderer evaluates: no condition, an unknown feature (`min-widht`), a value of the wrong type (`min-width: banana`), `and` mixed with `or` without parentheses, `scroll-state()` (never answered, so its rules would never apply), a name that is `none`. | The message names the problem. Features: `width`, `height`, `inline-size`, `block-size`, `aspect-ratio`, `orientation`, with `min-`/`max-` or range syntax, and `style()` on custom properties. |
| <a id="oui0106"></a>OUI0106 | An `@property` or `@counter-style` rule the renderer would drop without a word: a name that is not `--custom` (or an identifier for `@counter-style`), a `syntax` that is not a quoted string, an `inherits` that is not `true` or `false`, a missing `syntax`, `inherits` or `initial-value` (unless the syntax is `"*"`). | Fix the descriptor the message names. |
| <a id="oui0110"></a>OUI0110 | The compiler produced code that does not compile. This is a bug in the compiler. | Report it with the template. |
