# Changelog

All notable changes to this project are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added

- The retained UI tree with its C# builder, CSS-model styling, flexbox layout, display-list painting, input routing, inspection and tweens, and the base kit of themed controls.
- Markup components: a template (`.html`), an optional scoped stylesheet (`.css`) and a partial class, compiled by a source generator that ships in the package into create code and fine-grained update code, with every binding, event, element, attribute and CSS property checked at build time (`OUI` diagnostics).
- The change-set protocol that every document backend consumes, and a reference document with selector queries and event dispatch for tests and the harness. See `docs/markup.md`, `docs/change-sets.md`, `docs/diagnostics.md`, `docs/css-support.md`.
