# AGENTS.md - Assets/Code/Services/GameEditor/Models

Read `Assets/Code/Services/GameEditor/AGENTS.md` first - it carries the composition root, the folder map and the assembly-wide conventions. This file is folder-local.


## Models/

plain data types local to this assembly: `KeyId`/`KeyTrack` (keyframe identity -
  see InspectorKey), `SelectionData` (the click-to-go-deeper walk through a pick stack; the pick
  itself is `GamePlayer`'s), `LineChildrenData`/
  `MarchingLineChildrenHandle` (marching-ants overlay geometry handles), `GizmosMode`/
  `GizmoHandlePart`+`AnchorPoint` (see "Viewport gizmos" in `Docs/Editor/VIEWPORT_OVERLAYS.md`), `LayerPolicy` (a
  `INativePoolPolicy<float>` handing out ever-increasing layers from `ValueRules.MinLayerSelection`,
  `MinLayerColliders`, `MinLayerBotDebug` or `MinLayerGizmos` in `MinLayerDelta` steps - this is how every editor overlay piece gets its own
  distinct draw layer above authored content, without z-fighting against its own siblings).
  `RawTouchedPaths` (the Raw session's changed-path set plus their ancestors - see `Assets/Code/Services/GameEditor/ViewsUnmanaged/Raw/AGENTS.md`, covered by `Tests/RawTouchedPathsTests`).
  Two things in here are **not** plain data despite the folder: `OverrideToggle` (a reusable
  Inspector checkbox showing/reverting a materialized prefab child's per-instance override for one
  or more `ModificationFields` ids, via `OpLevelObjectRemoveModifications` - checking an unchecked box is
  immediately undone, since an override only ever comes from a real field edit; disabled, not
  hidden, when the bound object isn't a materialized child) and `LayerPolicy` above.
