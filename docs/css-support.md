# CSS support in component stylesheets

A component stylesheet, a `style:prop` directive and a static `style="…"` attribute are checked at build time against a table of what
the renderer draws: the properties onerender computes plus the SVG presentation properties its SVG renderer takes from the page cascade (349 longhands) and the shorthands onerender or OneHtml expand (136), plus custom
properties (`--x`). An unknown property is `OUI0101` with the closest name suggested. For the 141 properties whose grammar is only
keywords (for example `flex-direction`) the value is checked too (`OUI0102`); other values are checked for balance and emptiness only,
until the renderer's typed parsers are reachable from a build-time tool. `var()` and `env()` values are not checked.

Selectors: type, class, id, attribute, combinators, `:global(...)` and the pseudo-classes and pseudo-elements below. At-rules:
`@media`, `@supports`, `@layer`, `@keyframes`, `@font-face`. Nested rules, `@import`, `@container`, `@scope`, `@page` and `@namespace` are errors.

## Pseudo-classes and pseudo-elements

The names come from OneHtml's selector parser, through `tools/css-table`, and are cut to what a component stylesheet can use. Anything else is `OUI0103`, and the message lists what is accepted.

- **Pseudo-classes:** `:active :any-link :autofill :buffering :checked :default :defined :disabled :empty :enabled :even-less-good :first-child :first-of-type :focus :focus-visible :focus-within :fullscreen :heading :hover :in-range :indeterminate :invalid :last-child :last-of-type :link :local-link :modal :muted :only-child :only-of-type :open :optimum :optional :out-of-range :paused :picture-in-picture :placeholder-shown :playing :popover-open :read-only :read-write :required :root :scope :seeking :stalled :suboptimum :target :target-within :user-invalid :user-valid :valid :visited :volume-locked`. `:fullscreen`, `:autofill`, `:local-link` and `:picture-in-picture` are valid selectors the engine matches only when the host feeds that state. `:host`, `:has-slotted`, `:current`, `:past`, `:future`, `:target-before`, `:target-after`, `:active-view-transition` and `:xr-overlay` need a shadow tree, a view transition or timed text, which components do not have, so they are rejected.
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

## The table

`src/OneUI.Generators/Css/CssSupport.g.cs` is generated:

```
dotnet build tools/css-table
dotnet <artifacts>/bin/css-table/debug/css-table.dll src/OneUI.Generators/Css/CssSupport.g.cs
```

The tool references the pinned `RecursiveAI.OneRender` and `RecursiveAI.OneHtml` packages (versions in `Directory.Packages.props`). It reads
the property list onerender computes (an internal table, read by reflection), its shorthand expander's names, the shorthands OneHtml has a
grammar for, and each property's grammar from OneHtml's specification-derived property table. Rerun it when those packages are bumped.

SVG presentation properties (`fill`, `stroke`, `stroke-width`, `stroke-linecap`, `stroke-linejoin`, the `*-opacity` properties and the
rest the SVG renderer reads from the cascade) are accepted, so icons can be coloured from a stylesheet, `currentColor` included. The table
is not per element: the same properties pass on HTML elements, where they have no effect. `color-rendering` (not in OneHtml's table) is
still `OUI0101`. `cursor`, `text-overflow`, `user-select` (and `-webkit-user-select`; `auto`, `text`, `none`, `contain` and `all`), `scrollbar-width`, `scrollbar-color` and `scrollbar-gutter` are accepted: the pinned engine applies them. `cursor` takes the CSS UI 4 keywords (`pointer`, with `hand` as an alias, both `CursorShape.Hand`; any other identifier is `OUI0102`) and `url()` images with a fallback keyword; `auto`, the default, is the text beam over editable text and the arrow elsewhere. In the C# builder `Style.Cursor(CursorShape)` takes the same set, and `UiTree.Cursor` returns the resolved shape.
