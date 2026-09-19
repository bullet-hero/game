# FIXES_3 — Medium bucket

## Context

`Docs/FIXES_3.md` is the author's third pass over the in-game editor, sorted into Easy / Medium /
Hard. Easy is done. This plan closes the **Medium** bucket — cross-surface behaviour spanning
per-timeline state, prefab mode, viewport interaction and editor settings.

Two items leave the bucket before work starts, by the author's decision: **multiselect / rect
selection in Prefab Mode** (it reverses the recorded "the Prefab timeline highlights ONE object"
design and needs `SelectionService` made scope-aware) and the **Game ↔ Editor round trip**
(camera / selection / avatar break on return; the cause is unknown and needs empirical diagnosis of
the scope lifecycle). Both move to Hard, one plan each.

What must not break: the frame-origin invariants (root CLAUDE.md, "Frames, spans and the timeline"),
determinism (randomness is addressed, not drawn), rule 11 (no migrations — the format changes in
place), and rule 5 (no new `.asmdef` — every test below lands in an assembly that already exists).

## Goal

The fourteen remaining Medium items are fixed, the docs that recorded the reversed decisions are
rewritten, and `Docs/FIXES_3.md` reflects both the closures and the two moved items.

---

## Phase 0 — bookkeeping

1. Create `Docs/Plans/FIXES_3_MEDIUM_PLAN.md` with this plan's content.
2. Edit `Docs/FIXES_3.md`:
   - Move **"Rect selection (the level-timeline mode) must exist in Prefab Mode too"** (with its
     sub-item "multiselect does not work in Prefab Mode at all") and **"Entering the game and
     returning to the editor produces bugs"** (with its two sub-items) into the **Hard** section,
     keeping their text, each as its own bullet.
   - Update the status line at the top.
   - Tick each Medium item as its phase lands — not in one sweep at the end.

**Unity MCP note:** two Editors are connected (`SculptPlasticus@…` and `Bullet Hero@b928d68c2fcf50bf`).
Call `set_active_instance` with `Bullet Hero@b928d68c2fcf50bf` before any MCP call.

---

## Phase A — SDK: four new settings + one moved enum

Rule 11: additive, defaults in the constructor, **no migration, no generation bump**. Blob member
order is append-only, so every new property is declared **last** and every all-members constructor
gains its parameters **at the end**.

**Created**
- `Assets/Plugins/BulletHeroSDK/Models/Enums/Settings/ExpansionMode.cs` — the enum body moved out of
  `Assets/Code/Services/GameEditor/Models/ExpansionMode.cs` (same members and values:
  `Expanded = 0`, `Partial = 1`, `Collapsed = 2`, `: byte`), namespace
  `BH.SDK.Models.Enums.Settings`, beside `TimelineTimeFormat`. Carry the header comment across.

**Modified**
- `Assets/Code/Services/GameEditor/Models/ExpansionMode.cs` — keeps **only**
  `ExpansionModeExtensions.Next`; it is editor behaviour, not format. Add the `using` and fix every
  reference across `Services.GameEditor` (`HierarchyExpansion`, `ExpansionService`,
  `ExpansionButtonClasses`, `FrameHierarchyView`, `BaseTimelineView`, their tests).
- `Assets/Plugins/BulletHeroSDK/Models/Names.cs` — new keys, composed from word fragments the way
  every neighbour is (one instance per file → full words, `Docs/NAMING.md`):
  `HierarchyExpansion`, `TimelineExpansion`, `ToolReset`, `EditorGame`. Add any missing fragment
  (`Hierarchy`, `Tool`) beside its alphabetical neighbours.
- `Assets/Plugins/BulletHeroSDK/Models/SettingGroups/GameEditor/EditorInterfaceSettings.cs` — append
  `[RuleEnumValid] ExpansionMode HierarchyExpansion` (default **`Collapsed`**) and
  `[RuleEnumValid] ExpansionMode TimelineExpansion` (default **`Expanded`**). The defaults are the
  rungs the two surfaces open at today, so nothing changes until the author moves them. Doc comment
  states why the two disagree (a fold closes a row in a tree and *removes* one in a timeline) —
  the reasoning already sits above `SyncTimelineExpansion`, so cross-reference rather than restate.
- `Assets/Plugins/BulletHeroSDK/Models/SettingGroups/GameEditor/EditorTimelineSettings.cs` — append
  `bool ToolResetOnTabChange`, default **`true`**.
- `Assets/Plugins/BulletHeroSDK/Models/SettingGroups/AudioSettings.cs` — append
  `[RuleInRange(0f, 1f)] float EditorGame`, default **`1f`** (the same value `Game` opens at).
  Doc comment: the editor plays the level it is editing for hours, so its playback is its own fader;
  it covers level music and level audio tracks only, never the resource previews or the editor's own
  interface sounds (`EditorUI`).

**Tests** — `Assets/Plugins/BulletHeroSDK/Tests/GameEditorSettingsTests.cs` and whichever fixture
pins `AudioSettings` defaults: add the new members. Three attributes per test (rule 8).

No `roslyn-rebuild`: nothing under `Roslyn/` changes, and the prebuilt analyzer regenerates the model
bodies from the new sources on the next compile.

---

## Phase B — settings plumbing in the consumer

**Modified**
- `Assets/Code/Services/Shared/Utils/SettingsValues.cs` — four new bindings in the file's existing
  flat one-field-per-line style: `Audio_EditorGame`, `GameEditor_HierarchyExpansion`,
  `GameEditor_TimelineExpansion`, `GameEditor_ToolResetOnTabChange`; element names
  `audio-editor-game`, `game-editor-hierarchy-expansion`, `game-editor-timeline-expansion`,
  `game-editor-tool-reset-tab`. Add each to `Register` / `Push` / `Pull` / `Unregister`, plus the
  value `Label` the three other audio sliders carry.
- `Assets/Code/Services/Root/Views/SettingsView.cs` — `_audioEditorGameMute` `SliderMuteButton`
  beside the existing four; nothing else.
- `Assets/UI Toolkit/UXML/Root/SettingsScreen.uxml` — one slider row in the **Audio** tab, three
  rows in the **GameEditor** tab (two dropdowns and a toggle). Copy the neighbouring row's markup
  exactly; `.claude/rules/ui-toolkit.md` loads with this file.
- `Assets/Code/Services/Shared/UI/SettingsEnumOrders.cs` — an explicit order for `ExpansionMode`
  (`Expanded`, `Partial`, `Collapsed`). `SettingsEnumOrdersTests` fails without it.

**Localization** — use the `localization-sync` skill; do not hand-edit the table.
New keys: `settings_audio_editor-game`, `settings_game-editor_hierarchy-expansion`,
`settings_game-editor_timeline-expansion`, `settings_game-editor_tool-reset-tab`, and the three
`enum_expansion-mode_*` members. English + Russian.

**Tests** — `Assets/Code/Services/Root/Tests/SettingsTabLayoutTests.cs`,
`Assets/Code/Services/Shared/Tests/SettingsDependencyTests.cs`, `SettingsEnumOrdersTests.cs` all
have to stay green; extend them where they enumerate rows.

---

## Phase C — the three settings consumers

### C1. Default collapse mode (`FIXES_3` item: "Store the default collapse mode in the settings")

- `Assets/Code/Services/GameEditor/Models/HierarchyExpansion.cs` — the initial rung becomes a
  **pulled delegate**, `Func<ExpansionMode>`, exactly like `_partialMask` already is, so `Clear()`
  re-reads the setting instead of restoring a value captured at construction.
- `Assets/Code/Services/GameEditor/Services/ExpansionService.cs` — the four instances take
  `() => Settings.GameEditor.Interface.HierarchyExpansion` and `… .TimelineExpansion` in place of
  the two hardcoded rungs. Its existing `OnSettingsChanged` handler gains a third comparison: when
  either default moves, `Clear()` + `Notify()` (same shape as the mask comparison already there).

### C2. Editor playback fader (`FIXES_3` item: "Add editor playback as its own volume slider")

Editor and game play the level through one path — `LevelPlayer.GameVolume`, written by
`Assets/Code/Services/Root/Services/AudioApplier.cs` from `AudioSettings.Game`. `AudioApplier` is a
root singleton, so it is told which fader to read rather than asking which screen is up:

- `AudioApplier` — a claim/restore pair (`ClaimEditorFader()` returning `IDisposable`, or the
  `Claim`/`Restore` shape `EditorEntryPoint` already uses twice), flipping `Apply` to read
  `EditorGame` instead of `Game`. `Apply` is re-run on claim and on release so the change is audible
  immediately rather than at the next settings write.
- `Assets/Code/Services/GameEditor/EditorEntryPoint.cs` — claims it for the editor scope's lifetime
  beside `ClaimAudioLoadMode()` / `BindValueClampReporter()`, and **restores it in `Dispose`**. The
  Game↔Editor round trip swaps scopes without reloading, so a leaked claim would leave gameplay on
  the editor's fader.

Out of scope here: `AudioChannel.Preview` (resource auditioning) and `AudioChannel.EditorUi` keep
their current faders — the author chose "only level music/tracks in the editor".

### C3. Per-timeline editing tools (`FIXES_3` item: "Editing tools are per-timeline as well")

This **reverses a recorded decision** — `Timelines/CLAUDE.md` currently states "The mode is global,
the capability is per-timeline", on the grounds that a per-tab mode would silently change under the
cursor on a tab switch. The setting is what answers that objection, so the doc is rewritten rather
than contradicted.

- `Assets/Code/Services/GameEditor/Services/TimelineToolModeService.cs` — `ActiveMode` becomes a
  per-scope map. Add `enum TimelineToolScope` (`Level`, `Local`, `Audio`, `Events`, `Prefab`, `Beat`)
  in `Models/`; API becomes `GetMode(scope)` / `SetMode(scope, mode)` /
  `Resolve(scope, supported)`, and `OnModeChanged` carries the scope so a view ignores a change that
  is not its own. `SnapEnabled` / `BeatSnapEnabled` stay **global** — the item names the tools only.
- `Assets/Code/Services/GameEditor/Timelines/BaseTimelineView.cs` — a new
  `protected abstract TimelineToolScope ToolScope`; `ActiveTool` and `OnToolModeChanged` go through
  it. Each of the six concrete views declares its own.
- `Assets/Code/Services/GameEditor/Services/TimelineToolShortcutService.cs` — `v`/`n`/`c`/marquee
  write into the **active tab's** scope (`EditorPanelsService.BottomTab`; the Beat window's strip
  keeps its own when that window is up).
- Tab-change reset: subscribe `EditorPanelsService.BottomTab` — when
  `Settings.GameEditor.Timeline.ToolResetOnTabChange` is true, set the newly active tab's scope to
  `Selection`. Wire it where the other `BottomTab` consumers already sit rather than inside a view,
  so one press cannot reach six timelines.

**Tests** — `Assets/Code/Services/GameEditor/Tests/` (assembly exists): a fixture over
`TimelineToolModeService` pinning per-scope isolation, `Resolve` falling back to `Selection` for an
unsupported tool, and the reset-on-tab-change rule.

---

## Phase D — marquee keeps its selection (`FIXES_3` item: "Leaving rect mode … must keep the multi-selection")

`Assets/Code/Services/GameEditor/Timelines/BaseTimelineView.cs`, `OnToolModeChanged` (~line 1427):
`CancelMarquee()` stays; the line
`if (_wasMarqueeTool && Root.IsDisplayedInHierarchy()) ClearMarqueeSelection();` is **deleted**, and
`_wasMarqueeTool` with it if nothing else reads it. The clearing ladder drops from three rungs to
two — a click on empty space and Escape.

`Timelines/CLAUDE.md`'s marquee paragraph is rewritten to say two rungs and why the third went.

---

## Phase E — timeline viewport (`FIXES_3` items: local-timeline zoom resets; per-timeline reset; scrubbing throws the global timeline to the start)

**Diagnose before editing.** Nothing shares viewport state: `_scale` is a field of each
`BaseTimelineView` and scroll lives in that tab's own three `ScrollView`s. There is no
`TimelineViewportService`. So the reported cross-timeline symptoms have to be reproduced and pinned
to one of the three known self-writes before anything is changed:

1. `SetSizeHorizontal` calls `ReclampScale()`, and the enforced floor is "the whole timeline fits
   the viewport". `LocalTimelineView.RebuildTracks` calls `SetSizeHorizontal` on **every**
   `LevelEditor.AnyApplied` and every rebind — that is the prime suspect for "scaling inside the
   local timeline resets on its own".
2. A **hidden** tab's viewport measures zero, so any `SetHorizontal`/`SetVertical`/`ReclampScale`
   arriving while its tab is not selected clamps against a degenerate range and can land the
   scroller at 0 — which is what "another timeline came back at the start" looks like.
3. `LevelTimelineView` (`~208-221`) and `PrefabTimelineView` (`~391-392`) run
   `Focus(0); FocusLaneTop(0);` on `PlayerService.LevelInitialized` and at the end of
   `InitializeImpl`.

Reproduce each in the Editor, read the console, and confirm which fires. Then:

- `BaseTimelineView.Reset()` — additionally returns the scroll to the start. Its button's tooltip
  already promises "zoom and scroll back to the whole timeline", and the method is per-view, so a
  reset cannot reach another timeline by construction. This is also the "explicit reset view" the
  item offers as a fallback; no new command or shortcut id is added.
- `SetHorizontal` / `SetVertical` / `ReclampScale` — refuse to write while
  `!Root.IsDisplayedInHierarchy()`, recording the intent and repaying it in `CheckBecameVisible`,
  the debt-repay shape this file already uses for `_pendingReveal`.
- `LocalTimelineView.RebuildTracks` — call `SetSizeHorizontal` only when the bound duration actually
  changed, so an ordinary edit no longer re-floors the author's zoom.

If the reproduction shows a different cause, **stop and report it** rather than applying the above
blind (`Docs/Plans/README.md`).

---

## Phase F — the fold (`FIXES_3` items: children still drawn after leaving a prefab; the partial-collapse modal; create takes the collapsed state into account)

### F1. The partial-collapse modal is empty and its close button is dead

`ExpansionMaskView` is registered (`EditorScope.cs:267`) but **never `AddChild`ed**, so
`InitializeImpl` never runs: the toggles are never built and the close button is never subscribed.
Fix: inject `ExpansionMaskView` into `EditorView` and `AddChild(expansionMaskView)` beside
`AddChild(clipboardView)`. (`ContextMenuView`/`DangerousActionView` must still never be adopted —
they are `IInitializable` in `RootScope`; this one is not.)

### F2. Children still drawn after leaving a prefab, even in Partial

Two independent defects:

- `ExpansionService.Timeline` / `.Hierarchy` resolve level-vs-template off `GameData.ActivePrefabId`
  **on read**, so while Prefab Mode is open `LevelTimelineView.RebuildFromLevelState` folds
  `Level.Game` with the *template's* expansion instance. Add explicit level-scoped accessors
  (`LevelTimeline` / `LevelHierarchy`) and have the level surfaces ask for those; the Prefab timeline
  keeps asking for the template's.
- Nothing rebuilds the level surfaces when the mode changes — neither `LevelTimelineView` nor
  `FrameHierarchyView` subscribes to `PrefabModeService.ModeChanged`. Wire it **from `EditorView`**,
  which already holds every piece and already subscribes to `ModeChanged` (~line 479); a direct
  subscription inside either view risks a VContainer cycle, which is why the
  `RequestHighlight` bridge exists at all.

### F3. Create takes the collapsed state into account

Author's decision: **a lane hidden by a fold counts as FREE.** A new object lands on the lane the
author clicked, or on the first visually empty one; overlapping hidden content is legal authored
data and is what the fold already trades away.

- `Assets/Code/Core/Utils/LayerMath.cs` — `FindFirstFreeLayer` gains an optional
  `IReadOnlyCollection<ObjectId> ignored` (objects whose lanes do not count as taken). `null` is the
  present behaviour, so every other caller is unchanged.
- `Assets/Code/GameEditor/Base/CreateObjectOperation.cs` — a new `Init` overload carrying that set;
  `Reset()` nulls it (the operations are pooled).
- `Assets/Code/Services/GameEditor/Timelines/LevelTimelineView.cs` — passes its own `_hiddenIds`
  (already computed by `TimelineCollapseRules.CollectHidden` for drawing) into the create
  operations built by `TryGetContextFrameLocalLayer`'s consumers and by the `timeline-add` menu.

**Tests** — `Assets/Code/Core/Tests/LayerMathTests.cs`: an ignored object's lane is offered.

---

## Phase G — click-through cycling in the timelines (`FIXES_3` item: "Overlapping objects … do the same in every timeline")

The viewport already walks a pick stack: `Models/SelectionData` steps one deeper when the position
**and** the candidate set are both unchanged, wraps at the end, and forgets on a miss. The timelines
resolve a click with "nearest centre wins" and keep no memory
(`Drawers/TimelineItemsDrawer.TryResolveItemAt`).

**Created** — `Assets/Code/Services/GameEditor/Timelines/Utils/TimelinePickCycle.cs`: `SelectionData`'s
rule in managed form (ids, no native collections). Remembers the last content position (epsilon in
content pixels) and the last candidate id list; a repeated click at the same point steps one deeper,
bounded by the **current** count, and `Forget()` drops the walk.

**Modified** — `TimelineItemsDrawer`:
- `TryResolveItemAt` collects **every** candidate whose drawn box contains the point (it already
  queries a padded window and measures against the drawn box), orders them deterministically
  (distance to centre, then item id, so the walk does not depend on the segment tree's emission
  order), and asks the cycle for the index.
- `TryGetItemAt` (the context menu's "topmost") keeps nearest-centre with **no** cycling — a menu is
  not a repeated click.
- `Forget()` on every rebuild and on an external selection change, mirroring `SelectionData.Forget`.

One drawer serves all six timelines, so this covers objects (Level/Prefab/Audio, Events' beat lane)
and keyframes (Local, Events' 27 key lanes) in one change — which is what the item asks for.

**Tests** — `Assets/Code/Services/GameEditor/Tests/TimelinePickCycleTests.cs`: step, wrap, forget on
a moved point, forget on a changed candidate set, index bounded by the current count.

---

## Phase H — edge autoscroll while dragging (`FIXES_3` item: "holding it near the edge … scrolls the viewport")

There is **no autoscroll anywhere in the project** to reuse.

**Created**
- `Assets/Code/Services/GameEditor/Timelines/Utils/TimelineEdgeScroll.cs` — pure: given the pointer
  position, the viewport rect, a band width and a ramp, answer a per-tick `float2` scroll delta.
  Zero inside the band's inner edge, ramping to a maximum at the viewport's edge.

**Modified**
- `Assets/Code/Services/GameEditor/Timelines/BaseTimelineView.cs` — a ticker built on the
  `StartFocusMarkerFollow` shape (`Root.schedule.Execute(...).StartingIn(delay).Every(1)`, paused on
  pointer-up and on `PointerCaptureOutEvent`), writing through the existing `SetHorizontal` /
  `SetVertical`, so clamping stays in one place. Two entry points with two delays:
  - an **item drag** (`TimelineItemsDrawer`'s gesture) — delay from settings, matching the item's
    "holding it near the edge for a moment";
  - a **marquee drag** (`_marqueeActive`) — **no delay at all**, per the sub-item.
  Each tick re-runs the live gesture update (the drag preview / the marquee box) against the new
  scroll offset rather than duplicating that math, so the dragged thing follows the viewport.
- `Assets/Code/Services/GameEditor/Settings/EditorSettings.cs` + `Assets/Settings/GameEditor/EditorSettings.asset`
  — `EdgeScrollBandPx`, `EdgeScrollSpeedPxPerSecond`, `EdgeScrollDelaySeconds` as **plain fields on
  the Timeline group**, never inside a `*Drawer.Config` struct: a new field inside one of those reads
  back as `0` out of an already-serialized asset (recorded in `Timelines/CLAUDE.md`). The asset edit
  is an asset touch — `.claude/rules/unity-assets.md` loads with it, and the change is reported.

**Tests** — `Assets/Code/Services/GameEditor/Tests/TimelineEdgeScrollTests.cs`: zero inside the band,
sign per edge, both axes, clamped magnitude.

---

## Phase I — local autoplay uses the resolved span (`FIXES_3` item: "autoplay took the edges without the override made on the parent")

Root cause found and it covers **both** sub-items (the prefab case and the shrink-the-parent case):
`Assets/Code/Services/GameEditor/Services/EditorPanelsService.cs`, `UpdateLoopRange` (~line 658)
reads `bounds.Span` — the **authored** span — while everything else on that screen draws the
**resolved** one through `FrameSpanContextService.GetShownSpan` (the one place "what span is this
drawn at" is answered, and what `LocalTimelineView.ShownSpan` already calls).

- Inject `FrameSpanContextService` into `EditorPanelsService` (it takes only `GameData`, so there is
  no DI cycle) and route the `RectObject` branch through `GetShownSpan(obj)`. The audio branch keeps
  `track.Span` — a track has no parent to resolve against.
- While here, note in the method's own comment that the local loop falls back to the whole-level
  range inside Prefab Mode (`SelectionService` is a no-op there); fixing that belongs to the Hard
  multiselect plan, not here.

**Tests** — extend the fixture over `FrameSpanContextService.GetShownSpan` in
`Assets/Code/Services/GameEditor/Tests/` (or add one) with the two shapes the author reported: an
anchored child of a lengthened parent, and a child left at 90 by a parent shrunk to 60.

---

## Phase J — a paste keeps a reserved parent (`FIXES_3` item: "Copying and pasting an object whose parent is the camera")

`ObjectSubtreeUtils.Materialize.ResolveRootParent` already lets a reserved parent through without a
lookup — the reference never reaches it, because `Collect(keepRootParents: false)` nulls every parent
that did not come along (`Assets/Code/Core/Utils/ObjectSubtreeUtils.cs`, ~line 102).

- In that branch, keep a parent id that is **reserved and not an ordinary id**: `Camera` (-1) and
  `LocalPlayer` (-2). They are scope-independent addresses that always resolve, which is exactly why
  `ResolveRootParent` passes them.
- **`PrefabRoot` (-3) is not kept**, and `ResolveRootParent` is tightened to match
  `RuleParentObjectIdValid`: `PrefabRoot` only when the host is a `Prefab`, `Camera`/`LocalPlayer`
  only when it is not. Otherwise a template-inner root pasted into a level would write an illegal
  parent.
- The item's wider question ("the rule may be worth extending to ordinary objects") is **out of
  scope** — the author asked for proposals first.

**Tests** — `Assets/Code/Core/Tests/ObjectSubtreeUtilsTests.cs`: a camera-parented root survives a
paste; an ordinary parent that did not come along is still dropped; `PrefabRoot` does not cross a
scope boundary.

**Docs** — `Docs/Editor/CLIPBOARD_AND_MULTISELECT.md`'s "A DUPLICATE keeps the parent, a PASTE does
not" bullet gains the reserved-parent exception; `Assets/Code/Core/Utils/CLAUDE.md` likewise.

---

## Phase K — the prefab source picker becomes a list (`FIXES_3` item)

`PrefabSearchProvider` inherits `BaseSearchProvider.Layout => SearchCellLayout.Grid` and does not
override `BindPreview`, so every cell is text inside a picture-shaped box with no picture — which is
the complaint.

- `Assets/Code/Services/GameEditor/Services/Search/Sources/PrefabSearchProvider.cs` —
  `Layout => SearchCellLayout.List`.
- `Assets/Code/Services/GameEditor/Utils/PrefabSearchEntries.cs` — the object count becomes
  **root-inclusive**: `prefab.Objects.Count + 1` (`Prefab.Root` is a field, never an entry in
  `Objects`). Keep title (the root's name, `(unnamed)` fallback) and the origin badge
  (Level / Library); drop the fields a list row does not earn.
- Re-check `editor_search_prefab-objects`' wording against the changed meaning — the
  `localization-sync` skill, not a hand edit.

**Tests** — `Assets/Code/Services/GameEditor/Tests/PrefabSearchEntriesTests.cs`: the count includes
the root.

---

## Phase L — deleting a referenced resource warns first (`FIXES_3` item)

Nothing in the project answers "what still points at this resource". `GraphRule.UnresolvedReference`
answers the opposite direction and only for `PrefabObject.PrefabId`; `SearchTag.Unused` is declared
and set by nothing.

**Created**
- `Assets/Plugins/BulletHeroSDK/Utils/ResourceReferenceUtils.cs` — engine-free (the SDK is a future
  server DLL), one entry point per resource kind, each answering a **count** over `level.Game` plus
  every `Prefab` in `Resources.Prefabs` (its `Root` included, since the root is a field):
  textures (`ShapeObject.TextureId`, `EffectData`'s own texture), fonts (`TextObject.FontId`),
  audio (`LevelTrack.AudioId`), shapes (`ShapeObject.ShapeId` and `RectObject.ColliderId`),
  themes (`ThemeKeyframe.ThemeId` — a `ThemeRef` colour stores a slot INDEX, not a `ThemeId`, so it
  is not a reference to one theme), effects (`EffectObject.EffectId`), prefabs
  (`PrefabObject.PrefabId`).
- `Assets/Code/Services/GameEditor/ViewsUnmanaged/LevelSettingsConfirmView.cs` + a
  `#level-settings-confirm` element declared **after** the tabs in
  `Assets/UI Toolkit/UXML/Editor/LevelSettingsScreen.uxml`. This exists because the app-wide
  `DangerousActionView` lives in `EditorScreen.uxml`, which the Level Settings screen covers — the
  same constraint `LevelBackupsView`'s own header records, and its confirmation is the shape to
  copy. Register it in `EditorScope` and `AddChild` it from `LevelSettingsView`.

**Modified** — every resource-delete surface asks first, and **only when the count is above zero**
(a resource nothing points at is deleted straight through):
`ViewsUnmanaged/Resources/BaseLevelResourceView.cs` (textures / fonts / audio, the row `remove`
button), `LevelThemesView`, `LevelEffectsView`, `LevelPrefabsView`, `LevelShapesView`.

**Localization** — `editor_resource-delete_confirm` / `-body`, naming the resource and the count.

**Tests** — `Assets/Plugins/BulletHeroSDK/Tests/` : a fixture per resource kind, including the
template-inner and root cases, and a zero-reference case.

---

## Docs to rewrite (not optional — each recorded a decision this plan reverses)

| File | What changes |
|---|---|
| `Assets/Code/Services/GameEditor/Timelines/CLAUDE.md` | the tool mode is per-tab now, with the reset setting; the marquee clearing ladder is two rungs; edge autoscroll; the click-through walk |
| `Assets/Code/Services/GameEditor/Services/CLAUDE.md` | `ExpansionService`'s initial rungs come from settings; `EditorPanelsService`'s loop range is resolved, not authored |
| `Assets/Code/Services/GameEditor/ViewsUnmanaged/CLAUDE.md` | `ExpansionMaskView` is adopted by `EditorView`, and why an unadopted unmanaged view opens inert |
| `Assets/Plugins/BulletHeroSDK/Models/SettingGroups/CLAUDE.md` | the four new settings and why each belongs there |
| `Assets/Code/Core/Utils/CLAUDE.md` | `FindFirstFreeLayer`'s ignore set; `Collect`'s reserved-parent rule |
| `Docs/Editor/CLIPBOARD_AND_MULTISELECT.md` | a paste keeps a reserved parent |
| `CHANGELOG.md` | one entry, through the `changelog` skill |

---

## Verification

**Tests.** `set_active_instance` → `Bullet Hero@b928d68c2fcf50bf` first (two Editors are connected).
`refresh_unity`, **wait for the domain reload** before `run_tests` — starting a run immediately kills
it. Pinpoint-assemblies mode (`Docs/TESTING.md`), minus `5_extreme`:
`BH.SDK.Tests`, `Core.Tests`, `GameEditor.Tests`, `Services.GameEditor.Tests`, `Services.Shared.Tests`,
`Services.Root.Tests`. Report the real numbers; a total that did not move means the assembly never
compiled (`Library/Bee/tundra.log.json` holds the `error CS` lines, not the console).
SDK-only fallback with no Editor: `dotnet test Assets/Plugins/BulletHeroSDK/Tests/BH.SDK.Tests.csproj`.

**By hand**, in the in-game editor (open a level, bottom panel up):

1. **Settings** — Settings > Audio: the new editor-playback slider moves the level's music while the
   editor is open and leaves the game's own volume alone. Settings > Game Editor: the two collapse
   dropdowns change what the hierarchy and the timelines open at on the next level load; the tool
   reset toggle behaves both ways.
2. **Tools** — pick Scissors on Lvl, switch to Aud and back: with the setting on, both come back on
   Selection; with it off, Lvl comes back on Scissors.
3. **Marquee** — box-select several clips, switch to Selection: the selection survives. Escape and a
   click on empty space still clear it.
4. **Fold** — hold the fold button: the Partial Folding window opens with its toggles filled and its
   close button works. Enter a prefab, leave it: the level timeline redraws and a folded placement's
   children are gone again, Partial included.
5. **Create** — fold a placement, right-click an empty-looking lane inside its range, create a shape:
   it lands on that lane.
6. **Viewport** — zoom the Local timeline, edit an unrelated object: the zoom holds. Press reset on
   one tab: only that tab moves. Scrub Local, switch to Lvl: Lvl is where it was left.
7. **Autoscroll** — drag a clip to the right edge and hold: the view scrolls after a moment and the
   clip follows. Do the same with a marquee: it scrolls immediately.
8. **Click-through** — stack two clips on one lane, click the same point twice: the selection steps
   to the one underneath. Same on two overlapping keyframes in Local.
9. **Autoplay** — a child of a prefab whose parent was lengthened: the local timeline loops over the
   full range. Shrink a parent to 60 with a child at 90: the child loops at 60.
10. **Paste** — copy an object parented to the camera, paste: the copy is parented to the camera.
11. **Prefab picker** — the source picker is a list, each row naming the template and its
    root-inclusive object count.
12. **Resource delete** — delete a texture an object uses: a confirmation names the count. Delete an
    unused one: it goes straight through.

## Out of scope

- **Multiselect / rect selection in Prefab Mode** and the **Game ↔ Editor round trip** — moved to
  Hard in Phase 0, one plan each.
- Extending the kept-parent rule of a paste to **ordinary** objects — the author asked for proposals
  first.
- `SnapEnabled` / `BeatSnapEnabled` staying global; the resource-preview and editor-UI audio channels
  keeping their current faders.
- The `FrameHierarchyView` inconsistency the exploration turned up (its tree reads `LevelState` while
  its row actions read `ActiveObjectScope`, so Partial resolves a template row's kind against the
  level's mirror). Real, but it belongs to the Prefab Mode plan.
- Rule 2: no commits. The author commits.
