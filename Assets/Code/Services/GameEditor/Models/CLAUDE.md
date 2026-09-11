# CLAUDE.md — Assets/Code/Services/GameEditor/Models

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first — it carries the composition root, the folder map and the assembly-wide conventions. This file is folder-local.


## The author's guide (`Models/GuideCatalog` + `ViewsUnmanaged/GuidelinesView`)

Editor Settings' Guidelines tab. Until recently it derived its rows from the string table - every
`hint_*_header` entry, grouped by the key's second segment - which made it an index of the
CONTEXTUAL hints, and a contextual hint away from its own panel says nothing: `hint_gen_test_odd`
and `hint_editor_inspector_ease` are correct text in the wrong place.

- **`GuideCatalog` is written by hand, in code**, and its header records why: reading order is half
  the value of a guide and no rule derived from a key can produce it. It also buys the lock every
  other code-declared key has - `Audit Keys` and `LocalizationTableTests` fail the build on an
  article listed here whose text was never written, so a blank window is not a state that ships.
- **A row is a title plus a one-line summary** (`guide_*_summary`), which is the layout difference
  from the old list. Thirty bare titles read as a menu; the summary is what makes it a table of
  contents.
- **The window is `HintWindowView`.** It resolves `<key>_header`/`<key>_body` for ANY key, not only
  a `hint_` one, so the guide needed no second modal - and it now also navigates: a `<link="key">`
  in a body opens that key (`PointerUpLinkTagEvent`, deferred one frame so the click is not resolved
  against text that is being replaced under it). Every article ends with two or three of those, which
  is what turns 26 windows into something readable in an order.
- **Every article is addressed by exactly one key** and nothing may point a row at somebody else's
  window. `guide_reference_glossary` proves it rather than breaking it: its header and body are
  GENERATED into that key by `Tools/Localization/Rebuild Glossary` (`GlossaryTool.GlossaryKey`), so
  the glossary is an ordinary article whose text happens to come from `Terms.tsv`. It used to be
  `hint_editor_glossary` and moved scope when the derived list did - no `?` button anywhere carries
  that key, so after the rewrite it had no declarer at all.
- Sections are added in waves as their text is written, so this catalog is expected to be
  incomplete rather than final. The full planned list lives in the localization sheet, not here.
- The key grammar, the three-entry shape and the writing style are in
  `Assets/Addressables/CLAUDE.md`, "`guide_` is the hint system's opposite half".

## Models/ShapeMeshGraph.cs

the shape editor's whole working model, deliberately outside the
  canvas that draws it: points, the edges between them, and the triangles those edges close (every
  3-cycle, rebuilt whole on each edge edit). The author edits points and edges; **triangles are
  derived, never edited**, which is what makes a corner shared by three triangles one thing to drag
  instead of three that come apart. Edges are editor-only — the format stores triangles — so an edge
  closing no loop is dropped on Save and reported rather than swallowed. `Build` runs the SDK's
  `ShapeGeometryUtils.Sanitize`, the same call `RuleShapeGeometry.Fix` makes, so a shape the editor
  accepts is by construction one the format accepts. It lives here rather than inside
  `ShapeMeshCanvas` for the reason `GeneratorFormBuilder` documents: UI Toolkit dispatches
  `ChangeEvent` only for a control on a live panel, so logic inside a `VisualElement` is untestable
  in EditMode by construction (`Tests/ShapeMeshGraphTests`).

## Models/

plain data types local to this assembly: `KeyId`/`KeyTrack` (keyframe identity —
  see InspectorKey), `SelectionData` (the click-to-go-deeper walk through a pick stack; the pick
  itself is `GamePlayer`'s), `LineChildrenData`/
  `MarchingLineChildrenHandle` (marching-ants overlay geometry handles), `GizmosMode`/
  `GizmoHandlePart`+`AnchorPoint` (see "Viewport gizmos" below), `LayerPolicy` (a
  `INativePoolPolicy<float>` handing out ever-increasing layers from `ValueRules.MinLayerSelection`,
  `MinLayerColliders`, `MinLayerBotDebug` or `MinLayerGizmos` in `MinLayerDelta` steps — this is how every editor overlay piece gets its own
  distinct draw layer above authored content, without z-fighting against its own siblings).
  `RawTouchedPaths` (the Raw session's changed-path set plus their ancestors — see ViewsUnmanaged/Raw/
  above, covered by `Tests/RawTouchedPathsTests`).
  Two things in here are **not** plain data despite the folder: `OverrideToggle` (a reusable
  Inspector checkbox showing/reverting a materialized prefab child's per-instance override for one
  or more `ModificationFields` ids, via `OpLevelObjectRemoveModifications` — checking an unchecked box is
  immediately undone, since an override only ever comes from a real field edit; disabled, not
  hidden, when the bound object isn't a materialized child) and `LayerPolicy` above.
