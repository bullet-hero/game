# Fixes, round 3

**Status:** Easy done (2026-09-19). Medium done (2026-09-19) except the two items that moved to
Hard and the two viewport symptoms noted below; the plan is
`Docs/Plans/FIXES_3_MEDIUM_PLAN_COMPLETED.md`. Hard: seven of ten done, three open (theme colour
names, per-value random, and the hand-built level - whose model changes HAVE now landed, so it is
unblocked).

The author's third pass over the in-game editor. Like `TODO-TRIAGE.md` this is a **queue, not a
plan** — it sorts the items by how a session should approach them, and an item becomes a plan in
`Docs/Plans/` only when someone takes it and it needs steps.

Three buckets, and the bucket decides the working mode:

| Bucket | Mode | Batching |
|---|---|---|
| [Easy](#easy--auto-mode-one-batch) | auto | all of them in one pass |
| [Medium](#medium--plan-mode-one-batch) | plan mode | one plan covering the whole bucket |
| [Hard](#hard--one-plan-each) | plan mode | **one plan per item**, never merged |

## Easy — auto mode, one batch

Localized, single-surface changes. No design decision left to make.

**Done.** Three of them took a decision the item did not carry, and each was the author's:
`T` went to the `pfb` tab and Tap Tempo ships UNBOUND (the Beat Grid window is where tapping is
actually done, and it keeps `Shift+T`); the generator form is coloured BY SECTION, Main on the link
blue and Additional on the warning amber; and the libraries are fetched when Level Settings opens
and no more often than that - the browser modals already fetch on their own Show, and a poll beside
them would race their own Fetch into duplicate rows.

- [x] Clicking the edge in the local timeline creates the keyframe on frame 59 instead of 60 —
      the object is 60 frames long, so the last cell is 60. Off-by-one against the frame origin.
- [x] Bind `Q W E R T` to the timeline tabs, in order: `lvl`, `lcl`, `aud`, `evt`, `pfb`.
- [x] Add a `none` tool on key `0` — behaves like `1` (selection) but draws no selection outline on
      the object. Sits last in the tool strip; needs its own icon.
- [x] Default colour for a new marker is red — change it in the SDK too.
- [x] Prefab Mode has no preview, so the local timeline's playhead arrow is useless there — hide it
      for the duration of that mode.
- [x] Frame hierarchy, the collapse button: the arrow's pivot is on the side rather than in the
      centre, so it shifts sideways when pressed.
- [x] Logo field tooltip: state the recommendation (~512 × 512 px, PNG) and highlight the numbers
      and the extension. Not word for word — carry the sense.
- [x] Parent picker modal: the `In Frame` filter is on by default, always.
- [x] Generator parameters under the `Main` and `Metadata` tabs read as one undifferentiated block.
      Add colour separation — mainly on the label above each field; there is a lot of room here,
      simply make it colourful enough to parse.
- [x] Refresh the resource libraries when the Level Settings window opens, and while it is active.
      Everything else already refreshes correctly.
- [x] Creating a prefab out of a multi-selection distributes the objects starting from layer 0.
      Layer 0 must never be occupied — iterate from layer 1. It is confusing the first time.
- [x] Autobackup must also save the level itself (as `Ctrl+S` does), and the two emit **one**
      console message, not a separate "backed up" and "saved".
- [x] Bot debug data keeps drawing after the player has been explicitly turned off.

## Medium — plan mode, one batch

Cross-surface behaviour: per-timeline state, prefab mode, viewport interaction. One plan for the
whole bucket is enough; they share the same few files.

**Done.** Four items took a decision the item did not carry, and each was the author's: a lane
hidden by a fold counts as FREE when a create picks a layer (so the object lands where it was
clicked, overlapping hidden content being what the fold already trades away); the tool is stored
PER TAB with a setting deciding whether a switch resets it to Selection, default on; the editor's
own playback fader covers the level's music and tracks and nothing else; and deleting a resource
asks only when something still points at it, a resource nothing references going straight
through.

**Two viewport symptoms are marked done on their cause rather than on the symptom**, and want a
re-check: the local timeline's zoom was destroyed by `ReclampScale` re-clamping the CURRENT scale
while `ClearBoundTracks` collapsed the content to one frame, which is now re-clamped from the
author's own REQUEST; and "scrubbing in the local timeline throws the global one back to the
start" has no mechanism in the viewport code at all (nothing shares scroll or zoom state) but is
exactly what the authored-span loop range did to the PLAYHEAD - the same defect as the autoplay
item below. If either still happens, it is a different bug and needs its own pass.

- [x] Creating an item in the timeline must take the **current collapsed state** into account when
      computing its layer.
- [x] Scaling inside the local timeline resets on its own sometimes. If it cannot be prevented, route
      it through an explicit "reset view" instead.
- [x] After leaving a prefab, children are still drawn — even in the "partial" mode.
  - [x] The partial-collapse modal is not wired up: it is empty and its close button does nothing.
- [x] Dragging an item in the timeline: holding it near the edge for a moment scrolls the viewport
      that way (the usual editor affordance).
  - [x] Same during rect selection, but with no delay at all.
- [x] Leaving rect mode for selection mode must keep the multi-selection.
- [x] Deleting **any** resource that still has references must warn first (confirmation modal).
- [x] Reset currently resets the viewport position of the other timelines too — each reset is
      per-timeline.
- [x] Scrubbing in the local timeline sometimes throws the global one back to the start. Each
      timeline's viewport is its own; their positions are allowed to differ.
- [x] Editing tools are per-timeline as well, and reset to selection when the timeline changes —
      behind a setting, default `true` (i.e. do reset).
- [x] Add editor playback as its own volume slider (defaulting to the same value as the game).
- [x] Store the default collapse mode in the settings (expanded / partially collapsed / collapsed),
      applied on entering the editor. Separate settings for the timeline and for the hierarchy.
- [x] Local timeline, a prefab's child: after growing the prefab parent's frame range and then
      editing the child, autoplay (the local timeline loops) took the edges **without** the override
      made on the parent, so the last 60 frames could not be played back — it snapped to the start at
      frame 300. Paused scrubbing behaves correctly, and so does the level timeline.
  - [x] The inverse case, outside a prefab: shrinking the parent to 60 leaves the child playing as
        90. The bug is wider than it first looked.
- [x] Copying and pasting an object whose parent is the camera must re-parent it to the camera. The
      rule may be worth extending to ordinary objects — proposals wanted before that part is done.
- [x] Overlapping objects in the world iterate on repeated clicks at one point. Do the same in every
      timeline, for objects and for keyframes.
- [x] The prefab source picker modal should be a **list**: these have no icons and cannot have any.
      Show the object count (root included), the name and whatever else is actually useful; drop the
      current useless fields.

## Hard — one plan each

Every item here gets its **own** plan in `Docs/Plans/`. Do not merge them; several touch the level
model, which cannot be migrated after release (rule 11 buys the freedom to break it *now*).

- [x] **Where the player lives**: settled on `0 … 1` (2026-09-19). The default layer an object is
      created on is now BEHIND the avatar, which is the side the one thing that must stay readable
      belongs on, and it matches Afterbeat, whose whole Default band is behind its own player.
      `ValueRules.LastLayerBehindPlayer`/`FirstLayerAbovePlayer` are the two edges and the Afterbeat
      crossing reads them too. The timeline's default visible range **stays** `0 … 10`: that widening
      was a consequence of the other answer, and under this one the player line is already inside the
      default window while real content still expands the lanes downwards on its own.
- [x] **A prefab inside a prefab** can be edited (2026-09-20). The reason WAS remembered, in
      `PrefabModeService` itself: there was no context stack, so `Exit` always returned to the level
      rather than to whichever outer template was open, and refusing to re-enter was safer than
      silently losing that context. The model, the materializer, the expander and all three
      timelines already handled nesting — only the session stack was missing. `PrefabModeStack` is
      it: `ExitPrefabMode` pops one template, `ExitAllPrefabModes` (the toolbar status) pops the
      lot, and the Prefab timeline's highlight comes back with the outer template. Two refusals
      remain — a template already open further out, and a descent past
      `PrefabRules.MaxInheritanceLevel`. The plan is
      `Docs/Plans/NESTED_PREFAB_MODE_PLAN_COMPLETED.md`.
- [x] **`PrefabMaterializer.WouldCreateCycle` was called from nowhere** (2026-09-20). Found while
      doing the item above: the comment naming its call site pointed at `PrefabSelectorView`, which
      no longer exists, so a cycle was only reported after the fact by `LevelGraphAnalyzer` — on a
      level already saved with it. Wired at three altitudes, which is the shape the depth refusal
      already had: `OpLevelObjectPrefabId` refuses the assignment (a no-op Redo, consistent under
      Undo) and is the authoritative one, since it is the only place a prefab edge is ADDED;
      `PrefabMaterializer.RefuseCycle` is the backstop for an edge that arrives COPIED rather than
      assigned (a paste, a duplicate, a library import); `PrefabSearchProvider` stops offering a
      template that would close a loop, which is an affordance and never the check. Covered by
      `PrefabCycleRefusalTests` and `OpLevelObjectPrefabIdTests`.
- [x] **Dragging a parent must carry its children** (2026-09-20). A move is a TRANSLATION of the
      whole subtree — `OpLevelObjectMove` shifts every descendant's authored span by the same delta
      and the clamp spans the subtree, so the offsets the author built survive the drag. A
      materialized child is still never written to: the placement's own span is what places it. Both
      timelines and the drag preview follow. The plan is
      `Docs/Plans/PARENT_DRAG_CARRIES_CHILDREN_PLAN_COMPLETED.md`.
- [x] **The inheritance limit is 16** — already in place (verified 2026-09-19), it just was never
      ticked here. `LevelRules.MaxObjectDepth` (15, the runtime's `MaxChildInherit` minus the level
      the editor's own overlays take) is the authored cap, and `ObjectDepthUtils` in the SDK is the
      one answer every edit that can deepen a chain asks: `OpLevelObjectParent` refuses the
      reparent (no-op Redo, consistent under Undo), `HierarchyDropRules` refuses the drag before
      it, `PrefabPackService` refuses a pack, `PrefabMaterializer` and the load-time
      `PrefabVirtualizationUtils` refuse a placement whose template would breach it, and
      `GraphRule` reports an already-deep chain on load. Covered by `HierarchyMathTests`,
      `HierarchyDropRulesTests`, `ParentDepthBudgetTests` (which pins
      `MaxChildInherit - 1 == MaxObjectDepth`) and `PrefabVirtualizationTests`.
- [x] **Multiselect does not work in Prefab Mode at all**, and rect selection (the level
      timeline's Marquee) is missing there because of it. Fix the selection first: the Prefab
      timeline highlights exactly one object today, which is a recorded decision, so reversing
      it reaches `SelectionService`, the inspector and the Local timeline at once. Moved out of
      Medium on 2026-09-19. Done 2026-09-20 -
      `Docs/Plans/PREFAB_MODE_MULTISELECT_PLAN_COMPLETED.md`. `SelectionService` is scope-relative
      now and the guard moved to the consumers that resolve against `LevelState`. NOT covered, all
      three deliberately: the viewport inside Prefab Mode (still no picking, no gizmos), packing or
      flattening inside a template (explicitly refused), and the frame hierarchy, whose rows still
      come from the level's frame.
- [x] **Entering the game and returning to the editor produces bugs** (2026-09-20). Not a scope
      lifecycle race at all: `PlayData` and `PlayerService`'s flags are ROOT state that survives the
      swap, and everything that re-establishes them lives in `InitLevel`, which the round trip skips
      on purpose. `GameEntryPoint.Dispose` left through `Stop()`, which clears `playInframe` where
      the ordinary exit's `Exit()` leaves it set - and `MarchingLinesPool.LateTick` returns on that
      flag, so the camera rect, the selection outline and the gizmo dashes all went quiet at once.
      The same `Stop()` cleared `IsStarted`, and `LevelStarted` never fired again in the new scope,
      which is the only way `EditorAvatarService` ever creates the preview player. `PlayerService
      .ResumeEditingExistingLevel` is the return leg `ResumeExistingLevel` was missing: the editor
      comes back paused, with the playhead and its own speed restored through
      `EditorPlaybackHandoff`, and with `GameData`'s object scope reset off whatever template Prefab
      Mode had open. The plan is `Docs/Plans/EDITOR_GAME_ROUND_TRIP_PLAN_COMPLETED.md`.
- [ ] **Name every colour in the theme resource.** Displaying colours without names is too hard to
      work with.
- [ ] **Random resolves per number, not per value.** Specifying a random currently rolls each
      component separately; it must be possible to roll **one** number for the whole value. Best
      option: a new type that everything else derives from, leaving the numeric enum stable.
      Preferably available for every key type — produce the full list before starting, and do not
      forget the whole UI surface it needs.
- [x] **Final analysis of the level model** (2026-09-20) - `Docs/Issues/LEVEL_MODEL_ANALYSIS.md`.
      The successor to `PRE_RELEASE_STRUCTURAL_ANALYSIS.md`, which swept the systems and excluded
      the fields; this one sweeps all 833 serialized properties and sorts what it finds by whether
      release closes the door on it. **Most of it closed the same day, which is the useful half of
      the result.** The dead format surface is not current and stays. Per-axis parent inheritance
      and parent time offsets are refused on a corpus count - 2.3% and 1.1% of 14 208 parented
      objects, both concentrated in a single level - so `RectTransform2D.Apply` and the frame
      pipeline stay shut. The screen gradient was withdrawn: a stretched `ShapeObject` with a
      two-corner colour key already expresses it. Radial gradients are refused on the fragment
      shader rather than on the format - the corner fill is three lerps and that is the mobile
      ceiling, so the enum member was never the cost. And an animated `Layer` was never planned, so
      `LayerKey` is **deleted** - it was the only thing in the tree promising one, and it would have
      silently rerolled every random value under the object, `RandomKey` being hashed on the
      effective layer (2169 SDK tests pass after the deletion).
      **The rest was BUILT the same day, so the page is closed whole.** The one live defect was
      `LevelSettings.ObjectIdCounter`, bounded by how many objects may EXIST while ids are never
      reused - and `RuleInRange` being an Error, its `Fix` clamped the counter back down and
      re-issued ids that were already live. Both counters now point at `MaxObjectIds`
      (`int.MaxValue`), which moves the wall from one an ordinary author reaches to one nobody does.
      Past it the answer is to REFUSE, in the no-op-`Redo` shape `OpLevelObjectPrefabId` already
      uses: `IObjectIdCounter.CanMintObjectIds` plus `Core`'s `ObjectIdBudget`, asked before anything
      is written by every minting path, with a generator reserving a whole scope's object budget up
      front so it cannot commit half a run, and `GraphRule.IdCounterNearExhaustion` warning at 75% of
      the range long before any of it bites. Ids stay sparse and that costs nothing - every id-keyed
      structure is a `NativeHashMap` sized by count - so the compaction generator is a safety valve,
      designed in D2 and deliberately not built.
      The two editor gaps closed too. `TextureResourceUV` has four fields in the texture-resource row
      now, applied without a reimport (it is the one image field that is not a load input) and
      bounded like `UVKey`. And the curve editor edits tangents and weights: handles at the Bezier
      control points, `CurveMath` honouring `WeightedMode` so the preview draws what Unity will play,
      and one additive field - `CurveKeyframeValue.BrokenTangents` - without which a drag would
      silently straighten a corner imported from a Unity preset or from Afterbeat.

- [ ] **Level `3a3c260c-5d3f-41ff-a660-80c54cf9feda`** was built by hand and must not be lost. After
      the model changes land, fix its JSON by hand. Bumping `mg` is forbidden — this is not a release.
