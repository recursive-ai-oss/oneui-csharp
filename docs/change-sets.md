# Change sets

The seam between components and whatever shows them. A `UiContext` collects the mutations that components make and hands them to an
`IChangeSink` as one `ChangeSet` per batch; the sink is a document: the reference document in this package, and the native and
browser backends elsewhere. Version `ChangeSetProtocol.Version` = 1.

## Nodes and ids

Ids are integers allocated by the context, starting at 2; id `ChangeSetProtocol.RootNode` (1) is the container the sink owns, and top-level
components are inserted into it. A node is created detached (`CreateElement`, `CreateText`) before anything else mentions its id. Ids are never reused,
so a sink can keep a plain array or dictionary indexed by id, and a bridge can send ids over a boundary without lifetime games.

## Changes

`Change(Kind, Node, Other, Before, Name, Value)`:

| Kind | Fields |
|---|---|
| `CreateElement` | `Node` new id, `Name` lower-case tag |
| `CreateText` | `Node` new id, `Value` data |
| `Insert` | `Node` parent, `Other` detached child, `Before` sibling or 0 to append |
| `Move` | as `Insert`, for a node already in the tree (identity and listeners kept) |
| `Remove` | `Node`; the subtree is destroyed, its listeners with it |
| `SetAttribute` / `RemoveAttribute` | `Node`, `Name`, `Value`. `class` replaces the whole class list |
| `SetText` | `Node`, `Value` |
| `AddClass` / `RemoveClass` | `Node`, `Name` |
| `SetStyle` / `RemoveStyle` | `Node`, `Name` property (or `--custom`), `Value` |
| `SetProperty` | `Node`, `Name` (`value`, `checked`), `Value` as text (`"true"`/`"false"` for `checked`) |
| `AddListener` / `RemoveListener` | `Node`, `Name` DOM event type |
| `AddStyleSheet` | `Name` key (added once), `Value` CSS text for the whole document |

A `ChangeSet` carries `Version`, a `Sequence` (1, 2, 3, … per context) and the ordered changes. The sink applies a set atomically and may
throw `ChangeSetException` for a change that names a missing node, a cycle, or an element where text is expected. Within a set, an
`Insert` of a subtree always comes after the creation of every node in it.

## Events back

The sink reports events through `UiContext.Dispatch(nodeId, DomEvent)` for each node on the path that has a listener (the listeners
it was told about by `AddListener`). `DomEvent` has `Type`, `Target`, `StopPropagation()` and `PreventDefault()`; the subclass for the type is
`DomEvents.PayloadOf(type)`: `MouseEvent`, `KeyboardEvent`, `InputEvent`, `FocusEvent`, `DomEvent`. An event with the wrong payload class or no
listener is dropped and reported to `UiContext.Diagnostics`. A dispatch runs as one batch: the state changes its handlers make are one commit.

## Batches

Outside a batch every state change commits immediately. `UiContext.Batch(action)` (and every `Dispatch`) defers: the dirty bindings run
once when the outermost batch ends, and the result is one `ChangeSet`. Lifecycle callbacks (`OnMounted`) run after the commit.

## For sinks

- The reference document (`OneUI.Components.Reference.ReferenceDocument`) is the model: it validates, keeps the commits, answers selector queries
  (`Query`, `QueryAll`, `Text`, `ToHtml`) and drives events for tests (`Click`, `Input`, `Press`, `Focus`, `Blur`, `Dispatch`).
- A backend that keeps its own tree needs `Insert`/`Move` with a `Before` sibling, `Remove` of a subtree, and per-node attribute, class,
  inline-style, text and property setters. Nothing else is required; no query is ever sent back.
- Moves are minimal: a keyed list update moves only the rows outside the longest run that is already in order.
