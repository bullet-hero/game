# AFTERBEAT_LAYOUT_PREFABS_PLAN

**Goal.** An Afterbeat level imported into Bullet Hero reads like `new-zero-demo`: in the editor's
Partial expansion mode (placements collapsed, ordinary objects expanded) at most one live entry per
timeline row, children numbered 1..N inside their parent, and as much content as possible behind
prefab placements. Exporting it back to Afterbeat keeps real `prefabs[]` + `prefab_objects[]` and a
tidy editor bin layout instead of flattening everything.

## Context

**What we measured** (read-only analysis, 2026-09-24):

| | new-zero-demo (reference) | weathergirl (import) |
|---|---|---|
| file | `Assets/StreamingAssets/levels/new-zero-demo/level.blob` | `%LOCALAPPDATA%Low/vertoker/Bullet Hero/levels/d1ccebda-…/level.json`; source `…/workshop/content/440310/3781241588/level.vgd` |
| entries in Partial view | 782 (721 placements) | 1933 (319 placements) |
| max entries in one layer | 40 | 454 (layer -11), 368 (layer 0) |
| worst simultaneous overlap in one layer | 2 | 128 |
| layers never holding >1 live entry | 71/80 | 22/85 |

Reference principles (new-zero-demo):
1. **Role bands around the player line**: background far below, telegraphs just below 0, texts ~0,
   attacks above 1.
2. **Inside a band, interval packing**: each new spawn takes the next free row, rows reused
   round-robin once free (`BulletTrailRotated` ×184 cycles layers 1..9). Time is NOT a layer axis.
3. **Children and template contents take own Layer 1..N** by sibling order, never 0, never negative.
4. Tiny templates reused hundreds of times.

Why weathergirl collapses (code):
- `Interop/AfterBeat/Maps/ABLayerMap.cs` `Auto` mode ranks only by depth `d`; 466 objects share the
  default `d = 20` → one layer. Time is never considered.
- Every placement gets own `Layer = 0` (`Import/ABPrefabImporter.cs` `ResolveLayer`, ~:346).
- Children get `effective − parentEffective` (`Import/ABObjectImporter.cs` `ApplyLayer`, ~:1257) —
  687 negative child layers.

Why export turns into mush (code):
- `Export/ABLevelExporter.cs` `ExportPlacements` (~:146) flattens every placement into copies + an
  AlphaEmpty parent; `prefab_objects` is never written.
- `Prefab.Root` is not exported; template objects parented to it hit `parent_unresolvable`
  (`Export/ABExportContext.cs` `ToParentId`, ~:53).
- Editor row `ed.l/ed.b` is derived from depth (`ABObjectExporter.ApplyEditorRow`, ~:524), not from
  the BH layout.

**Decisions taken with the author:**
- Export writes real `prefab_objects`; flattens only what Afterbeat cannot express.
- Strict draw order: among time-overlapping entries, layer order must follow Afterbeat depth order.
- Children / template contents: ordinal own Layer 1..N (subtree-aware, see Step 3).
- Import-time prefab creation: restore expanded instances (`pre_iid`) **on by default**; repeated
  subtree extraction and duplicate-template merging are **generator options, off by default**.
- **No nested prefabs** in anything this converter produces (Afterbeat's `.vgp` `pobjs` do nest —
  `Models/VgpPrefab.cs` `Placements` — but the author rules nesting out; nested source placements get
  flattened into their template instead of dropped).

**Must not break:** the on-disk BH format — nothing here touches a model, so no generation bump
(Rule 11). Old `ABLayerImport` modes stay selectable (`OnlyDepth` must stay the exact inverse of
export for `ABRoundTripTests`). The SDK must stay Unity-free (`.claude/rules/sdk-format.md`).

All paths below are relative to `Assets/Plugins/BulletHeroSDK/` unless they start with `Assets/` or
`Docs/`. `AB/` = `Interop/AfterBeat/`.

## Files

Modified:
- `AB/ABOptions.cs`, `AB/ABEnums.cs` — new mode + options.
- `AB/Maps/ABLayerMap.cs` — keep; `Packed` mode delegates to the new packer.
- `AB/Import/ABLevelImporter.cs` (`ResolveLayers` ~:133, `ImportPrefabs` ~:322),
  `AB/Import/ABObjectImporter.cs` (`ApplyLayer`), `AB/Import/ABPrefabImporter.cs`
  (`ResolveLayer`, `ImportTemplate`, nested handling ~:72), `AB/Import/ABImportContext.cs`.
- `AB/Export/ABLevelExporter.cs` (`ExportPrefabs`, `ExportPlacements`),
  `AB/Export/ABObjectExporter.cs` (`ApplyDrawOrder` ~:484, `ApplyEditorRow` ~:524),
  `AB/Export/ABExportContext.cs` (`ToParentId`).
- `Generators/Interop/ABLevelGenerator.cs` (`gen_level_afterbeat`) — expose the new options.
- `Docs/Issues/AFTERBEAT_ISSUE.md` §2.5 (stale: describes `LayerSpread`, removed long ago) and §10.11;
  `AB/README.md`.

Created:
- `AB/Maps/ABLayoutPacker.cs` — the packer (pure, operates on a small DTO list, unit-testable).
- `AB/Import/ABPrefabExtractor.cs` — `pre_iid` restore, repeated subtrees, duplicate templates.
- `AB/Export/ABPlacementExporter.cs` — placement → `VgdPrefabPlacement` or flatten fallback.
- Tests in `Tests/Interop/AfterBeat/`: `ABLayoutPackerTests.cs`, `ABPrefabExtractorTests.cs`,
  `ABPlacementExportTests.cs` (the folder already has its `Metadata.cs`; every test carries
  `[Author]` + two `[Category]` — `.claude/rules/tests.md`).

## Steps

### 1. Options and mode
- `ABEnums.ABLayerImport`: add `Packed`; make it the default in `ABOptions.LayerImport`.
- `ABOptions`: add `RestoreExpandedInstances = true`, `ExtractRepeatedSubtrees = false`,
  `MergeDuplicateTemplates = false`, `FlattenNestedPrefabs = true`.
- `ABLevelGenerator`: expose all four + keep `LayerImport`. Remove `PlacementLayerOffset` from the
  generator's surface when mode is `Packed` (placements get packed rows; the offset only applies to
  legacy modes).
- Check: SDK compiles headless — `dotnet build Assets/Plugins/BulletHeroSDK/BH.SDK.csproj`.

### 2. Prefab structure on import (runs BEFORE layering — layering needs the final entry set)
In `ABPrefabExtractor`, operating on the parsed `.vgd` model (`VgdObject`, `VgpPrefab`,
`VgdPrefabPlacement`) before BH objects are minted:

a. **Nested source placements** (`VgpPrefab.Placements`, currently reported `prefab_nested_placements`
   and dropped): when `FlattenNestedPrefabs`, inline the inner template's objects into the outer
   template (time-shifted by the inner placement's time, parented to an empty carrying the inner
   placement's pos/scale/rot, recursively). Report `prefab_nested_flattened`.

b. **Expanded instances** (`RestoreExpandedInstances`): group level objects by
   `SourcePrefabInstanceId` (`pre_iid`, `VgdObject.cs` ~:40) with non-empty `SourcePrefabId`
   (`pre_id`). Before coding, read how Afterbeat expands and places an instance —
   `C:\Users\vertoker\Desktop\AB_Dump\ObjectManager.cs` `AddPrefabToLevel` and
   `ObjectEditor.cs` ~:2577 (expand) — to learn exactly how instance time/pos/scale/rot were baked
   into the copies (it outranks the wiki; memory `afterbeat-decompile-dump`). A group becomes one
   `VgdPrefabPlacement` of `pre_id` when every object matches its template object (by
   `prefabSourceObjectID` if present, else by name + relative order) with only the baked
   time/transform differing. Otherwise the group becomes a NEW template (named
   `<template name> (edited)`) plus one placement. Groups whose `pre_id` template is missing → new
   template. Report `instances_restored` / `instances_forked`.

c. **Repeated subtrees** (`ExtractRepeatedSubtrees`, off by default): for each root subtree (root
   object + all descendants, root not a camera child), compute a structural hash of every object's
   fields and keyframes with times made relative to the root's start and the root's FIRST
   position/scale/rotation keyframe removed. Buckets of ≥2 identical hashes → one template + a
   placement each, placement pos/scale/rot = the removed first keyframe, only when the root's
   transform tracks are single-keyed (a placement is static in Afterbeat). Minimum subtree size 2.
   Report `subtrees_extracted`.

d. **Duplicate templates** (`MergeDuplicateTemplates`, off by default): same hash over template
   contents; merge and repoint placements. Report `templates_merged`.

e. Respect `LevelRules.MaxPrefabs` (64): created templates are ranked by objects saved
   (`size × (placements − 1)`, forks last); the rest stay expanded, reported `prefabs_over_cap`.

- Check: `ABPrefabExtractorTests` — (1) three `pre_iid` groups of one template → one template, three
  placements; (2) an edited group → forked template; (3) nested `pobjs` → flattened, zero nested
  placements in output; (4) options off → input unchanged. Plus weathergirl via corpus (Step 7).

### 3. The packer (`ABLayoutPacker`)
Pure function over DTOs: `Entry { id, parentId, isPlacement, start, end (resolved, half-open),
band (Background/Default/AbovePlayer/Parallax), depth (0..60), children }`. Runs once per SCOPE —
the level, and each template separately.

a. **Units.** A unit = a root entry and its visible subtree in Partial mode: an ordinary object with
   all its non-placement descendants; a placement is a unit of its own (its copies are hidden, its
   own non-copy children are rare — treat them as part of its subtree).

b. **Inside a unit — ordinal children.** Sort siblings by depth descending (farther first = lower),
   tie by start then source order. Child k's own Layer =
   `1 + Σ_{j<k} (height_j + 1)` where `height(leaf) = 0`, `height(n) = last child offset + its height`.
   For all-leaf children this is exactly 1..N (new-zero-demo shape); deeper trees stack instead of
   overlapping cousin rows. `rowHeight(unit) = height(root)`.

c. **Two heights.** `rowHeight` = rows the unit occupies on the timeline (placement: 0).
   `renderTop` = highest effective offset its content draws at (placement: its template's
   `rowHeight`, computed when that template was packed — pack templates first).

d. **Bands.** AbovePlayer packs upward from layer 1; Default packs downward from layer 0;
   Background packs downward below Default's lowest used row; Parallax below that
   (`ParallaxLayerOffset` keeps its meaning). A unit's block `[L, L + renderTop]` must stay inside its
   band — Default needs `L + renderTop ≤ 0`. Band of a unit = band of its nearest rendered object
   (`rl`); a template mixing bands packs by majority, report `band_mixed`.

e. **Greedy placement, strict order.** Unit key = depth of its nearest rendered object.
   - Default/Background: process units nearest-first (depth ascending, then start). Place at the
     HIGHEST `L` such that rows `[L, L + rowHeight]` are free over `[start, end)` AND
     `L + renderTop < min L` of every already-placed, time-overlapping unit with strictly smaller
     depth.
   - AbovePlayer: mirror — farthest-first, LOWEST `L ≥ 1`, above every overlapping farther unit's
     `L + renderTop`.
   - Equal depth: rows must not overlap in time; relative order is free.
   Round-robin reuse of rows falls out of first-fit. Use an interval list per row
   (sorted `(start,end)`); levels are ≤ a few thousand units, O(units × rows × log) is fine.
   Before optimising, measure on weathergirl (memory `microbenchmarks-mislead`).

f. **Clamp.** Effective result must lie in `ValueRules.MinLayer..MaxLayer` (±1000); on overflow clamp
   and report `layers_clamped` with the count. Where a unit's internal child depth order contradicts
   an unrelated overlapping unit's (unavoidable with contiguous blocks), report
   `draw_order_approximated` with the count — never silently.

g. **Output.** Own `Layer` per entry: root unit → `L` (or `L − parentEffective` for a placement
   parented to an object — placements are units, their parent is outside the unit only when it is the
   camera; for a camera child `parentEffective = 0`); child → ordinal offset. Templates: contents
   under `Prefab.Root` get their ordinals / packed rows starting at 1 (Root is 0, pinned by
   `RulePrefabRootFixed`).

- Check: `ABLayoutPackerTests` — (1) N non-overlapping same-depth units → all on one row;
  (2) N overlapping same-depth → N distinct rows, reused after they end (round-robin);
  (3) overlapping units of different depth → layer order equals depth order;
  (4) 3 leaf children → own layers 1,2,3; nested child stacks without row collision;
  (5) Default block never crosses above 0, AbovePlayer never below 1;
  (6) placement with template `rowHeight` 5 blocks nearer units from its render range, not its row;
  (7) overflow → clamp + report.

### 4. Wire the packer into import
- `ABLevelImporter.ResolveLayers`: in `Packed` mode build `Entry` lists from the post-extraction
  model (templates first, then level), call the packer, store results in the context
  (`ABImportContext` — add a per-object own-layer table next to `SetEffectiveLayer`).
- `ABObjectImporter.ApplyLayer` and `ABPrefabImporter.ResolveLayer`: in `Packed` mode read the own
  layer from the table instead of `effective − parentEffective` / `0`. Legacy modes unchanged.
- Spans for packing = resolved spans (anchors applied, clipped to parent, `FrameSpanFitMath` rules —
  CLAUDE.md "Frames, spans and the timeline"); the stored span stays authored.
- Check: existing `ABLayerMapTests`, `ABImportTests`, `ABRoundTripTests` still green in their legacy
  modes (set the mode explicitly in any test that relied on `Auto` being the default).

### 5. Export: real prefab placements (`ABPlacementExporter`)
- `ExportPrefabs`: write each template's objects with `Prefab.Root` resolved: children of the root
  become template roots when the root's transform is identity and its span is the whole template;
  otherwise emit the root as an AlphaEmpty object (`ABObjectExporter.cs` ~:633 already builds these)
  and parent to it. No more `parent_unresolvable` for root children. Template lead time
  (`VgpPrefab.Offset`) from `context.PrefabLeadTimes` when the prefab came from Afterbeat, else 0.
  A template holding a nested placement: flatten it into the template via `Utils/PrefabFlattenUtils`
  (`CollectDirectNested`, `TryRebaseNested`), report `nested_prefab_flattened`.
- `ExportPlacements`: for each `PrefabObject` decide **expressible** iff all of:
  position/scale/rotation tracks have ≤1 keyframe each and no random value; no modifications other
  than the `ObjectId.PrefabRoot` transform ones the importer itself writes (`RecordRootOverrides`,
  `ABPrefabImporter.cs` ~:276); parent resolves to an exported object or the camera or nothing;
  its span length equals the template length (a trimmed placement cannot be expressed).
  Expressible → `VgdPrefabPlacement { Id, PrefabId, StartTime = start + lead time, ParentId,
  Tracks = [pos, scale, rot] }` and its materialized copies are NOT exported as objects.
  Otherwise → today's flatten path, report `placement_flattened:<reason>` (one reason per rule, so
  the report tells the author what to change).
- Check: `ABPlacementExportTests` — (1) static placement → one `prefab_objects` entry, zero copies in
  `objects`; (2) animated placement → flattened, reason reported; (3) template root children →
  no `parent_unresolvable`; (4) import→export→import of a level with placements keeps placement count
  and template object count. Extend `Assets/Code/Core/Tests/ABFlatExportTests.cs` (the only test with
  real materialization) with the expressible case.

### 6. Export: draw order and editor rows from the BH layout
- `ApplyDrawOrder`: per band, collect distinct effective layers used; if they fit the legacy linear
  mapping (`d = −layer` within 0..60 for Default etc.) keep it — this preserves `OnlyDepth`'s exact
  round trip. Otherwise map monotonically by rank into 0..60 (quantised evenly; ties allowed —
  Afterbeat tolerates equal depth). Template objects: map inside the template scope the same way.
- `ApplyEditorRow`: row = rank of the entry's effective layer counted from the highest layer
  (top row first), `ed.l = row / 15 + 1`, `ed.b = row % 15` (keep `FirstEditorLayer = 1`). Placements
  get their own `ed` the same way. Result: Afterbeat's editor shows the same packed layout.
- Check: `ABRoundTripTests` in `OnlyDepth` unchanged; new test — packed layers −1..−120 export to
  monotonic `d` within 0..60.

### 7. Corpus and real-level verification
- SDK headless: `dotnet test Assets/Plugins/BulletHeroSDK/Tests/BH.SDK.Tests.csproj` (memory
  `sdk-tests-run-headless-via-dotnet`) — expect the current count + new tests, 0 failures.
- Corpus: set `BH_AFTERBEAT_CORPUS=C:\Program Files (x86)\Steam\steamapps\workshop\content\440310`
  and run `ABCorpusTests` (unset = passes having checked nothing).
- Measure weathergirl with the analysis recipe (effective layer = own + ancestors; per-layer sweep of
  resolved spans): **targets** — max simultaneous live entries per layer ≤ 2 (reference: 2), no layer
  holding hundreds of entries, zero negative child own layers, `instances_restored` ≥ 14 source
  instances. Record the before/after numbers in `Docs/Issues/AFTERBEAT_ISSUE.md`.
- Unity: Pinpoint mode for the new SDK fixtures and `ABFlatExportTests` (`Docs/TESTING.md`); refresh
  and wait for the domain reload first (memory `unity-mcp-refresh-before-tests`).

### 8. Docs
- `Docs/Issues/AFTERBEAT_ISSUE.md`: rewrite §2.5 (layers) to describe `Packed`, §10.11 (nested now
  flattened), add the export-prefab section; facts, not history.
- `AB/README.md`: options table.
- SDK `CHANGELOG.md` entry via the `changelog` skill.

## Verification (by hand, for the author)
1. Editor → import weathergirl through `gen_level_afterbeat` with defaults. Timeline in Partial mode:
   rows packed, lyrics/texts not stacked on one row, expanded instances show as placements.
2. Same import with `ExtractRepeatedSubtrees` on: `Weathervane` ×3, `Cloud` groups become placements.
3. Export the level to a folder, open in Afterbeat: prefabs panel lists the templates, placements are
   prefab objects (not expanded), editor bins show the packed layout, playback looks identical to the
   original (spot-check the chorus with clouds/weathervane and any AbovePlayer objects).
4. Re-import that export: same number of placements and templates.

## Out of scope
- Nested prefabs in anything produced (by decision). Afterbeat `repeat` (`r`/`ro`) stays deferred.
- Re-layering existing native BH levels (a `mod_*` generator could reuse the packer later).
- Changing how the BH editor timeline itself lays out rows (it stays "row = effective layer").
- Just Shapes & Beats / Geometry Dash interop.

## Execution notes (2026-09-24)

Executed; SDK headless 2233/2233, corpus 4/4, Unity Pinpoint 162/162. Measurements are in
`Docs/Issues/AFTERBEAT_ISSUE.md` section 10.12.1. Where the world differed from the plan:

- `VgdObject.SourcePrefabInstanceId` is `SourcePlacementId`; `LevelRules.MaxPrefabs` is 256, not 64.
- Afterbeat's expand bakes only `st` (`ObjectManager.AddExpandedPrefabToLevel`); the placement
  transform never reaches the copies, and `prefabSourceObjectID` is `[JsonIgnore]`, so matching is by
  name + order (an exact-content candidate wins among same-named objects).
- Step 4: `FrameSpanFitMath` lives in Core and is unreachable from the SDK; packing clips each span to
  its parent's in `ABLevelImporter.BuildEntries`. A template's length counts keyframes past the
  authored end, as `ABPrefabImporter.MeasureDuration` does - measuring clipped spans made placements
  overlap on one row.
- Step 5: the export context has no lead-time table; Offset 0 with the placement's own start plays
  at the same moment, so nothing is reconstructed. Two extra expressibility rules: no size/anchor/pivot
  of its own, and no ordinary objects hanging off the placement.
- Step 6: a layer records no band. `ABDrawOrderMap` keeps the linear mapping when every layer fits
  `[-121, 61]` (OnlyDepth exact), otherwise ranks with band by sign; a packed level reaching only
  `-61..-121` reads as Background there (`background_band_inferred`).
- Targets: weathergirl worst overlap 2, 0 negative child own layers. `instances_restored >= 14` is not
  met and cannot be: all 14 source instances were edited after expanding (9 forked) or reparented onto
  level objects (5 kept expanded).
- Step 3 changed after measuring Volcano (440 objects clamped onto -1000): depth order is now checked
  object against object for objects alive together, not unit against unit over a unit's whole life;
  subtrees are interval-packed like the level; a unit with no free row shares the least-used one
  instead of clamping; and, at the author's request, an empty's only child shares its row (own layer
  0). Volcano: 1 clamped, median layer -230; it still reaches -1000 because 1014 objects that each need
  a row are alive at 1:44.8. Section 2.5 of AFTERBEAT_ISSUE.md states the rules as built.
- Added at the author's request mid-execution: `ABOptions.CollidersAbovePlayer` (off by default) -
  everything that can hurt the player packs at 1 and up.
