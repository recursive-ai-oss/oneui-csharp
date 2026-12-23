# CSS support in component stylesheets

A component stylesheet, a `style:prop` directive and a static `style="…"` attribute are checked at build time against what the renderer draws. [css-properties.md](css-properties.md) lists the properties: the ones onerender computes plus the SVG presentation properties its SVG renderer takes from the page cascade (`fill`, `stroke`, …), the shorthands onerender or OneHtml expand, and `container-name` and `scroll-target-group`, which the engine reads from the cascade by name. Custom properties (`--x`) take any value. An unknown property is `OUI0101` with the closest name suggested.

## Values

Every declaration's value is matched against the property's value definition from the engine's specification-derived property table (CSS Values 4 syntax: keywords, `<length>`, `<percentage>`, `<number>`, `<integer>`, `<angle>`, `<time>`, `<color>`, `<image>`, `<string>`, `<url>`, juxtaposition, `|`, `||`, `&&`, brackets, `?`, `*`, `+`, `#`, `{A,B}`, functions and references to other properties' values). A value that does not match is `OUI0102`, reported on the value, with the grammar the property takes and, for a misspelt keyword, the nearest one (`position: stickyy` → `did you mean 'sticky'?`); a malformed hex colour (`#xyz`) and an unknown unit (`10pxx`) are named too. A range in the grammar (`<length [0,∞]>`, `<integer [1,∞]>`) rejects a literal outside it.

What is not decided at build time passes: values with `var()`, `env()`, `attr()`, `if()`, `toggle()` or another substitution function anywhere in them, values bound with `{expr}`, and the arguments of math functions (`calc()`, `min()`, `max()`, `clamp()`, …: their type is only known once evaluated, so a math function matches any numeric type) and of colour functions (`rgb()`, `oklch()`, `color-mix()`: the name tells a colour from anything else; the components are not checked). A type the property table names but the matcher has no definition for matches one component value without being checked, so a gap in the matcher can never reject a valid declaration. The checker has the same scope as the engine's own value check, and a value the engine accepts leniently (a few rarely used shorthands it has no check for) is rejected here when the specification says so.

`tools/css-table` regenerates the grammar data (`CssGrammar.g.cs`) and runs the checker against the engine over a corpus: `css-table --diff <css files or folders>` asks the engine's own `CSS.supports` condition and the checker about every declaration found, plus probe values for every property, and fails on any declaration the engine accepts and the checker rejects (the last run: 53,380 declarations from the kit, samples and the renderer's test pages plus probe values for every property, 99.5 % the same answer; the 16 it rejects are cases where the engine is lenient and the specification is not, such as `column-span: 0` and `container: none none`). Differences from Chrome are noted, not guessed: the engine's table follows the specification, and a value Chrome accepts that the specification does not (vendor-prefixed keywords) is accepted here only where the engine accepts it (`display: -webkit-box`, `cursor: hand`).

## Rules, nesting and at-rules

Selectors: type, class, id, attribute, combinators, `:global(...)` and the pseudo-classes and pseudo-elements below.

- **Nesting** (CSS Nesting 1): a style rule may hold declarations, nested style rules (with `&`, or relative like `> .b` and `.b`), and nested `@media`, `@supports`, `@container` and `@layer` rules. The compiler flattens nesting and scopes each resolved selector, so the scope attribute lands on the element the nested rule styles, never on its parents: `.card { .title { &:hover { … } } }` becomes `.card .title[scope]:hover`. `&` is the parent as written where it starts a selector (`&:hover`, `&.on`) and `:is(parent)` elsewhere (`.x &`, `.z > &`) and whenever the parent is a selector list. A declaration after a nested rule becomes its own rule after it, which is the order the specification gives it. A rule nested under a pseudo-element has to start from `&`; `&` with no parent rule is `OUI0103`.
- **`@container`** (CSS Conditional 5): `@container [name] (condition)`, with `width`, `height`, `inline-size`, `block-size`, `aspect-ratio` and `orientation` (plain, `min-`/`max-`, and range syntax such as `(400px <= width < 800px)`), `and`/`or`/`not`, nested parentheses, and `style(--custom: value)`. Declare the container with `container-type` (`normal`, `size`, `inline-size`) and `container-name`, or the `container` shorthand. A mistake in the query is `OUI0105`; `scroll-state()` is refused because the renderer never answers it. `cq*` units are lengths.
- **`@media`, `@supports`, `@layer`** (blocks and the `@layer a, b;` statement), **`@keyframes`**, **`@font-face`** (descriptors checked), **`@property`** and **`@counter-style`** (descriptors checked, `OUI0106`).
- **Refused with a reason (`OUI0103`):** `@scope` (the engine parses it and never applies it), `@starting-style` (the renderer does not start transitions from it), `@import`, `@namespace`, `@page`, `@position-try`, `@view-transition`, and any at-rule nested in a style rule other than the four above.

## Pseudo-classes and pseudo-elements

The names come from OneHtml's selector parser, through `tools/css-table`, and are cut to what a component stylesheet can use. Anything else is `OUI0103`, and the message lists what is accepted.

- **Pseudo-classes:** `:active :any-link :autofill :buffering :checked :default :defined :disabled :empty :enabled :even-less-good :first-child :first-of-type :focus :focus-visible :focus-within :fullscreen :heading :hover :in-range :indeterminate :invalid :last-child :last-of-type :link :local-link :modal :muted :only-child :only-of-type :open :optimum :optional :out-of-range :paused :picture-in-picture :placeholder-shown :playing :popover-open :read-only :read-write :required :root :scope :seeking :stalled :suboptimum :target :target-within :user-invalid :user-valid :valid :visited :volume-locked`. `:fullscreen`, `:autofill`, `:local-link` and `:picture-in-picture` are valid selectors the engine matches only when the host feeds that state. `:host`, `:has-slotted`, `:current`, `:past`, `:future`, `:target-before`, `:target-after`, `:active-view-transition` and `:xr-overlay` need a shadow tree, a view transition or timed text, which components do not have, so they are rejected.
- **Position of pseudo-elements:** a pseudo-element ends its selector; `.a::before .b` or `.a::before > .b` is an `OUI0103` warning.
- **Easing functions:** the x coordinates of `cubic-bezier()` are 0 to 1 and `steps()` takes at least one step (two with `jump-none`), else an `OUI0102` warning.
- **With an argument:** `:not() :is() :where() :has() :nth-child() :nth-last-child() :nth-of-type() :nth-last-of-type() :lang() :dir() :state()`, and `:global()`. A pseudo-class that needs an argument without one, or takes none and gets one, is `OUI0103`.
- **Pseudo-elements (`::`):** `::before ::after ::first-line ::first-letter ::marker ::placeholder ::selection ::backdrop ::file-selector-button ::spelling-error ::grammar-error ::slider-thumb ::slider-track ::slider-fill`. The legacy one-colon spelling is accepted for `before`, `after`, `first-line` and `first-letter` only; `:selection` is an error. `::highlight()`, `::part()`, `::slotted()`, `::view-transition*`, `::cue` and the rest the parser reads but onerender does not draw are `OUI0103`.
- **Chaining:** only `::before::marker` and `::after::marker` chain pseudo-elements, and after a pseudo-element only `:hover :active :focus :focus-visible :focus-within :target :target-within` may follow.
- **Scroll controls** (CSS Overflow 5): `::scroll-button(up|down|left|right|block-start|block-end|inline-start|inline-end|prev|next|*)` (direction keywords in any case; anything else is `OUI0103`), `::scroll-marker` and `::scroll-marker-group`. `:enabled` and `:disabled` may follow `::scroll-button()`, and `:target-current` may follow `::scroll-marker` or sit on any element (the anchors a `scroll-target-group: auto` container turns into markers, for example `nav a:target-current`); after any other pseudo-element `:target-current` is `OUI0103`, as are `:enabled`/`:disabled` after the other two. The scroll pseudo-elements do not chain with other pseudo-elements and are not allowed inside `:is()`/`:not()`. Each is a box, so a rule on it takes any property the table has (unknown ones are still `OUI0101`). The properties that drive them are `scroll-marker-group` and `scroll-target-group`; OneRender reads `scroll-target-group` from the cascade by name, so the table adds it from OneHtml's property table. `::column::scroll-marker` (CSS Multicol 2) is not accepted yet. The scope attribute goes on the element, before the pseudo-element: `.a::scroll-button(up):disabled` becomes `.a[scope]::scroll-button(up):disabled`.
- **Inside arguments:** the selectors in `:not()`, `:is()`, `:where()`, `:has()` and after `of` in `:nth-child()` get the same checks, and a pseudo-element there is an error (Selectors 4).

### Properties in a pseudo-element's rule (`OUI0104`)

Each rule's subject pseudo-element limits its declarations to what CSS Pseudo-Elements 4 (and CSS Lists 3 for `::marker`) say applies; custom properties (`--x`) are always allowed. When one rule lists several selectors, every one must allow the property.

| Pseudo-element | Properties |
|---|---|
| `::selection`, `::spelling-error`, `::grammar-error` | `color`, `background-color`, `text-decoration` and its longhands, `text-underline-position`, `text-underline-offset`, `text-shadow`, `fill`, `stroke`, `stroke-width`, `fill-color`, `stroke-color` (the `background` shorthand is not on the list; use `background-color`) |
| `::marker` | `font` and `font-*`, `color`, `white-space`, `text-combine-upright`, `unicode-bidi`, `direction`, `content`, `text-shadow`, `animation*`, `transition*` |
| `::first-line`, `::placeholder` | `font*`, `color`, `opacity`, `background*`, inline text properties (`word-spacing`, `letter-spacing`, `line-height`, `white-space`, `text-transform`, `text-shadow`, `hyphens`, `tab-size`, `vertical-align`, `ruby-position`, `-webkit-text-fill-color`, ...), `text-decoration*`, `text-underline-*`, `text-emphasis*`, `animation*`, `transition*` |
| `::first-letter` | the `::first-line` set plus `margin*`, `padding*`, `border*`, `box-shadow`, `initial-letter*`, `float`, `clear` |
| `::before`, `::after`, `::backdrop`, `::file-selector-button`, `::slider-*` | any property |

`app-region` and `-webkit-app-region` (`none`, `drag`, `no-drag`: the parts of a frameless window that move it; the component's stylesheet and inline styles reach the page as written, and the host reads the engine's computed value, so no `--app-region` custom property is needed), `touch-action`, `scroll-snap-type`, `scroll-snap-align`, `scroll-snap-stop`, `scroll-padding*`, `scroll-margin*`, `scroll-behavior` and `overscroll-behavior` are accepted: the pinned engine computes them. `resize` (`none`, `both`, `horizontal`, `vertical`, `block`, `inline`) is accepted too, as the pinned engine computes it. `:modal` and `:popover-open` are fed by the host from dialogs and popovers.

Flow-relative longhands (`border-start-start-radius`, `border-inline-start-width`, `margin-inline-end`, `inline-size`, `inset-block-start`, `overflow-inline` and the rest of CSS Logical Properties 1) are accepted when the engine resolves them to a physical property it computes, so a component can mirror under `direction: rtl` or a vertical `writing-mode` without a second rule. The tool keeps a logical name only if its physical partner exists in every writing mode; `overscroll-behavior-block` and `overscroll-behavior-inline` are `OUI0101` because the engine has no per-axis overscroll property.

## The table

`src/OneUI.Generators/Css/CssSupport.g.cs` and `CssGrammar.g.cs` are generated:

```
dotnet build tools/css-table
dotnet <artifacts>/bin/css-table/debug/css-table.dll src/OneUI.Generators/Css/CssSupport.g.cs docs/css-properties.md
```

It writes `CssSupport.g.cs` and, beside it, `CssGrammar.g.cs`, and rewrites `docs/css-properties.md`.

The tool references the pinned `RecursiveAI.OneRender` and `RecursiveAI.OneHtml` packages (versions in `Directory.Packages.props`). It reads
the property list onerender computes (an internal table, read by reflection), its shorthand expander's names, the shorthands OneHtml has a
grammar for, and each property's grammar from OneHtml's specification-derived property table. Rerun it when those packages are bumped.

SVG presentation properties (`fill`, `stroke`, `stroke-width`, `stroke-linecap`, `stroke-linejoin`, the `*-opacity` properties and the
rest the SVG renderer reads from the cascade) are accepted, so icons can be coloured from a stylesheet, `currentColor` included. The table
is not per element: the same properties pass on HTML elements, where they have no effect. `color-rendering` (not in OneHtml's table) is
still `OUI0101`. `cursor`, `text-overflow`, `user-select` (and `-webkit-user-select`; `auto`, `text`, `none`, `contain` and `all`), `scrollbar-width`, `scrollbar-color` and `scrollbar-gutter` are accepted: the pinned engine applies them. `cursor` takes the CSS UI 4 keywords (`pointer`, with `hand` as an alias, both `CursorShape.Hand`; any other identifier is `OUI0102`) and `url()` images with a fallback keyword; `auto`, the default, is the text beam over editable text and the arrow elsewhere. In the C# builder `Style.Cursor(CursorShape)` takes the same set, and `UiTree.Cursor` returns the resolved shape.
