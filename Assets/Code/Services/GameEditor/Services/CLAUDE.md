# CLAUDE.md - Assets/Code/Services/GameEditor/Services

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder map and the assembly-wide conventions. This file is folder-local.


## "Select it here, see it there" (`SelectionRevealService`)

Picking an object in the frame hierarchy scrolls the level timeline to its clip, and picking a clip
scrolls the hierarchy to its row. One channel serves both directions rather than two wirings - they
are the same rule, and a channel every surface both feeds and listens to cannot develop a preferred
direction.

- **Revealing is a SCROLL, never a navigation.** No panel is opened, no tab is switched: a surface
  the author is not looking at is scrolled where it stands, so switching to it later shows the
  object already in view. Both sides only scroll, so the two directions cannot loop.
- **It is not `SelectionService.OnAdd`, and that is the whole reason the service exists.** An id
  can be added again while still selected, and a reveal on every repeat would drag every surface
  back onto the selection, including the one the author had just scrolled elsewhere on purpose (the
  after-every-edit replay is `OnReaffirm`, which this service does not hear at all). `SelectionRevealService` remembers what it has announced and
  forgets it on deselect, so only a genuinely NEW selection reveals.
- **A hidden surface remembers the request instead of dropping it.** A hidden subtree's layout is
  frozen (its viewport reads as `NaN`), so both consumers defer: `BaseTimelineView
  .RequestScrollIntoView` keeps the item until `CheckBecameVisible`, and the hierarchy keeps the
  `ObjectId` until its row exists AND the panel is up - the tree is rebuilt per simulated frame, so
  the row for an object may not exist yet on the frame the selection was made.
- **`Reveal(ObjectId)` is the one way past the "genuinely new" filter**, and it exists for Ping
  (`PingSelectionService`): asking to be shown an object that is already selected is exactly the
  repeat this service swallows. It pushes into the same channel rather than adding a second one.
- Consumers today are `LevelTimelineView` (clips) and `FrameHierarchyView` (rows). `LocalTimelineView`
  is deliberately not one - it shows the selected object's own tracks, so there is nothing in it to
  scroll TO. **The channel is LEVEL-ONLY, and the reason is its consumers rather than Prefab Mode**:
  both of them are level surfaces, and a selection made inside a template carries ids unique only to
  that template, so `OnAdd` drops everything raised while `GameData.ActivePrefabId` is set.

## Services/

DI singletons with editor-domain logic (selection, camera input, resource
  add/remove, panel/tab UI state, marching-ants overlay pool, delete routing). No UXML binding of
  their own - consumed by Views.

## Central services (read these first when touching selection/editing flow)

- `SelectionService` - the single source of truth for "which objects are selected"
  (`NativeHashSet<ObjectId>`), driven by raw-world-space clicks (`Process`, cycling through
  overlapping hits via `SelectionData`) or programmatically (`Select`/`Deselect`/`SelectAll`).
  **The picker itself is `GamePlayer`'s `OverlapDetectionProvider.PickAll`** - a shape answers with
  its own drawn shape OR its collider, an effect with the box its particles occupy, everything else
  (and a shape carrying neither) answers with its rect, skipping inactive objects, and handing back
  the stack already sorted front to back. `Process` fills the effect-bounds map itself
  (`LevelPlayer.Effects.CollectBounds`, one `TempJob` map per click, thrown away after) - bounds are
  a property of the simulation, so one kept between clicks would answer for where the particles WERE.
  A bare rect and a prefab placement have no rect to answer with at all and are selected from the
  hierarchy or a timeline; `PickInvisibleAABB` does not change that - it was whole-rect for
  everything until the shape library made a rect mostly padding, and the author can ask for that back
  with `GameEditorSettings.Selection.PickInvisibleAABB` (off by default), which
  `SelectionService.Process` reads per click. `SelectionData` owns only the WALK through that stack: a second
  click at the same point steps one deeper, and it steps only when the point AND the set of objects
  under it are both unchanged - a click elsewhere, or a stack that moved on under a still cursor,
  starts from the front again, and the index is bounded by the CURRENT result count rather than the
  one it was built against. Covered by `Tests/SelectionDataTests`.
  **Three event channels, and picking the wrong one is a real bug**: `OnAdd`/`OnRemove` (UniRx
  `Subject`s) fire per id on a real addition/removal; `OnChanged` fires ONCE per real mutation of
  the set - once for the whole of `SelectAll`/`DeselectAll` - and is what every multi-bind inspector
  rebuilds off; `OnReaffirm` is the VISUAL replay `ReaffirmSelection()` emits for the existing
  selection after every edit, without changing it - needed because some listeners drive visuals off
  literal UI Toolkit panel focus, which unrelated UI interactions can silently steal. Only the three
  highlight listeners hear it (`LevelTimelineView`, `PrefabTimelineView`, `FrameHierarchyView`);
  **nothing that binds data may**, since it fires once per selected object on every edit - it used to
  be `OnAdd`, and the Local timeline rebound K times per edit because of it.
  `KeySelectionService`/`AudioSelectionService` carry the `OnAdd`/`OnRemove`/`OnChanged` trio.
- `SelectionRevealService` - the one channel behind "select it here, see it there"; see its own
  section above for why it exists instead of a `SelectionService.OnAdd` subscription.
- `ExpansionService` - **who owns "what is folded"**, for the frame hierarchy AND the object
  timelines. Two things about it are answers to real defects: the STARTING rung of each surface
  is a setting now (`Interface.HierarchyExpansion` / `.TimelineExpansion`, pulled through a
  delegate so `Clear` re-reads it, and compared in `OnSettingsChanged` so moving one resets at
  the moment it is chosen); and `LevelTimeline` is the level's own instance asked for BY NAME,
  where `Timeline` resolves the scope off `GameData.ActivePrefabId` on read. The level timeline
  and the hierarchy draw `Level.Game` whatever scope is active, so asking the resolving accessor
  there folded the LEVEL with the TEMPLATE's state - which is what left a placement's children
  drawn after leaving Prefab Mode. `PrefabModeService` raises `Notify()` on both ends of a mode
  change, since nothing else tells those surfaces the answer moved. It used to be a private field on `FrameHierarchyView`, which was right while the tree
  was the only thing that folded. Two instances, not one, and
  `GameEditorSettings.Interface.SyncTimelineExpansion` decides which is handed out: the initial
  RUNGS are BOTH `Partial` now - the rung that shows authored content and folds what the mask calls
  structure, which is what a level is opened to look at on either surface. They used to disagree
  (hierarchy COLLAPSED, timeline EXPANDED, each surface's own behaviour from before either was
  configurable), and they are still two settings rather than one because they are two answers -
  synced hands the timeline the hierarchy's
  own instance, which is what makes "both surfaces on one rung" fall out with no second mode to keep
  in step - and is why `Synced` needs no special case anywhere: one instance carries one mode.
  The scopes are separate and that is correctness rather than tidiness - a template numbers its
  objects from one exactly as the level does, so one shared exception set folds unrelated rows on
  entering Prefab Mode; the template's pair is reset when the active `PrefabId` changes, resolved
  lazily off `GameData` rather than pushed by `PrefabModeService`, which sits ABOVE this. `Notify()`
  is raised by the WRITER, never inside the model: one notification per gesture, not one per row.
  **Flipping the setting CLEARS every scope**, off `GameData.OnSettingsChanged` with the value
  compared rather than assumed (every save arrives there, whatever it changed). Which instance
  `Timeline` hands out is resolved on READ, so the swap was otherwise silent - both surfaces kept
  their old rows until an unrelated edit rebuilt them, and the timeline then inherited exceptions
  collected against the OPPOSITE default, where the same set means the reverse. The defaults are the
  one state the two agree in, and the `Notify` that goes with the reset is what makes the change
  visible at the moment it is made.

  **The state is a MODE now, not a bool** (`Models/HierarchyExpansion`, `Models/ExpansionMode`):
  `Expanded` / `Partial` / `Collapsed`, which the one fold button on each surface cycles through in
  that order, always three steps. A mode resolves to an `ObjectTypeMask` where a bit PRESENT means
  that kind of object is shown unfolded - `All` and `None` at the two ends, and in the middle
  `GameEditorSettings.Interface.ExpansionMask`, the one mask both surfaces and both scopes share and
  the only rung an author configures (Settings > Game Editor > Interface, or a HOLD on the fold
  button, which opens `ViewsUnmanaged/ExpansionMaskView`).

  **That mask is PULLED, never pushed.** Each instance is handed a delegate reading the setting, so
  an edit made while an editor window is open changes what it draws with no further press and with
  nothing here to keep in step. What this service does owe the change is INVALIDATION: an exception
  means "this node disagrees with its kind's base", so a moved bit silently inverts every exception
  on a node of that kind - and only the instances actually sitting on the middle rung, since the two
  ends resolve to `All`/`None` whatever the mask says and clearing them would throw away an author's
  folds for nothing. `OnSettingsChanged` therefore makes two independent comparisons, and the mask
  one ends in `ResetExceptions` + `Notify` rather than a full `Clear`.
- `TimelineFoldService` - "fold what I have in front of me", for the surfaces with no clip to
  double-click (the command palette, `Ctrl+E`). `DeleteSelectionService`'s shape exactly, including
  what it no longer has: there was **a second source of "what is pointed at"** here, the Prefab
  timeline's own single highlight, because `SelectionService` used to be a no-op inside a template.
  `SelectionService` is scope-relative now, so both services ask it and nothing else.
  A mixed selection is driven to ONE state rather than flipped per object (a press that
  closed half of what it opened would be unrepeatable), and it writes nothing to the level - no
  operation, no undo step, no busy slot.
- `KeySelectionService` - same shape as `SelectionService` but for individual keyframes (`KeyId`),
  narrower in scope (mediates `LocalTimelineView` ↔ `InspectorKeyView` only). Object selection and
  key selection are mutually exclusive by design - selecting one clears the other's event-domain
  keys / clears object selection respectively.
- `EditorService` - level lifecycle: `LoadLevelAsync`/`CreateLevelAsync`/`Save`/`Delete`, plus
  wiring `OperationBuffer`'s undo/redo events to force a player resimulate. `Save` is also the only
  place the level's advisory per-frame capacity hint is recomputed (`LevelCapacityUtils
  .GetPeakUsage` → `Level.Hints.Limits`), and `Initialize` flips
  `LevelPlayer.RoutineCapacityGrowth` on for the editor's lifetime (objects are created live here, so
  outgrowing the per-frame buffers is routine rather than an emergency) - same reset-on-Dispose shape
  as `EditorAudioMuteService`/`EditorPostProcessingService`. See `GamePlayer`'s CLAUDE.md
  "Frame capacities".
  **A save also validates what it wrote**, and every clause of that is a decision: the SNAPSHOT
  rather than the live level (the author keeps editing through the write), on the thread pool AFTER
  the file is on disk (it costs ~850 ms on the largest level here, and by then nothing waits on it),
  reported through `UserLogger` (`WarnKey` on errors, `InfoKey` otherwise - a distinction worth
  anything only since eight rules stopped being Error) and NEVER repaired. Both roots, because the
  Rules tab analyses both and two disagreeing counts would be worse than none. Autosave and backup
  never reach it - they take their own snapshot - while level CREATION does, and that is the point
  rather than an accident: a created level is usually an imported one, and findings in one are
  exactly what nobody would otherwise look for.

- `LevelRulesService` - the **Rules** tab: its own `RuleAnalyzer`/`RuleFixer`/`LevelGraphAnalyzer`
  over a DRAFT copy, committed by `OpLevelFixRules`. Manual, never on an edit. Rows are built by
  `Utils/RuleIssueFormatter` into `Models/RuleIssueEntry`, which SNAPSHOTS what a row said when it
  was analyzed - the SDK's `RuleIssue` re-reads the live model on every `GetValue()`, which is
  exactly wrong for a list the author is fixing one row at a time. A row is tinted by its
  `RuleGroup` (`.rule-row--error` and friends, `LevelSettingsStyle.uss`), which only became visible
  once the severities were real. **There is no severity filter, deliberately**: `FixOne(index)`
  indexes the SERVICE's list, so filtering the view would desync the two and repair the wrong
  finding - a real hazard traded for a cosmetic gain.
- `LevelBackupsView` (`ViewsUnmanaged/`) - the backups browser, opened from the Dangerous Zone tab
  beside Delete level. Three things about it are decisions: the **list reads file NAMES only** (a
  level is seconds of deserialization, and the timestamp in the name is the question the author is
  asking); the **confirmation is a sibling element declared AFTER it** in `LevelSettingsScreen.uxml`,
  since sibling order is draw order and the shared `DangerousActionView` lives in
  `EditorScreen.uxml`, which this screen covers; and a **row IS the button** rather than a label with
  one beside it, with `clickable` REPLACED per bind - rows are pooled, so an added callback would
  keep firing for the file the row used to hold. Restoring itself is
  `EditorService.RestoreBackupAsync` - a file copy plus an ordinary reload under one busy slot; see
  `Docs/Issues/AUTOSAVE_HISTORY.md` section 8 for why the three file steps happen in that order.

- `EditorStatisticsService` - the authoring half of the statistics: time in the editor, saves,
  autosaves and operations per level, plus the device-wide authoring counters. It writes only the
  EDITOR block of a level's file - a preview run launched from here sets no record, since it plays a
  level that exists in memory and differs from the one on disk (`Services.Game`'s
  `GameStatisticsService.MayRecord` is where that is decided). One submit per session rather than a
  write per operation: an edit is a keystroke away from the next one. Object creations, generator
  runs and resource additions are read off the applied operation itself rather than wired into each
  panel - `ICreateObjectOperation`, `OpRunGenerator`, and the resource operations' own namespace.
- `AutosaveService` - the editor's autosave, and it is POLICY only: the timer, the dirty flag and
  what is owed a copy. One autosave is ONE snapshot and ONE serialization, both taken here and handed
  to the save that follows (`EditorService.TryCaptureSave`/`SerializeCaptured`/`SaveCaptured`). See
  `Docs/Editor/SAVING_AND_DIRTY_STATE.md` and `Docs/Issues/AUTOSAVE_HISTORY.md`.
- `LevelDirtyService` + `UnsavedChangesGuard` + `ViewsUnmanaged/UnsavedChangesView` - **the one gate. See `Docs/Editor/SAVING_AND_DIRTY_STATE.md`.
- **`EditorService.WriteCaptured` (the tail of every save) is the only place `OperationBuffer.ResetDirty()` is called.** It used
  to be `EditorView.OnSaveClicked` and nothing else, so a save started from Quit, Play, a format
  change or the modal left `LevelDirtyService` saying clean while `OperationBuffer` still marked the
  node. One writer, one answer, whoever started the save.
- **The save button wears the dirty flag** (`EditorView`'s `save--dirty`, tinted `--color-warning` by
  `EditorStyle.uss`). `LevelDirtyService.IsDirty` had existed since it was written with nothing
  drawing it, so the modal was the first time an author heard there was anything to lose. Pushed from
  `Changed` **and** read back on build, since the service outlives this view.
- `LevelDurationSyncService` - mirrors `Level.Settings` into `LevelMeta.LevelDuration` on every
  `OperationBuffer.BufferUpdated`, so the length metadata carries now follows an EDIT rather than a save.
  It used to follow the save alone, and into the COPY the save serializes - the file was right and
  everything reading memory was wrong for the rest of the session, which the editor's own level list
  shows directly (`LevelsCache.Clear(metaInfo)` re-seeds itself from the open level's in-memory
  `MetaInfo`) and `LevelCopyService` writes into a brand new copy. `EditorService
  .DenormaliseDuration` is the one derivation both callers use; it is a frame COUNT, not a frame's
  time. Dirties nothing: metadata.json is written by the same Save that writes level.json.
- `EditorPanelsService` - single source of truth for left/right/bottom panel open state + which tab. See `Docs/Editor/PANELS.md`.
  **Its loop range is the RESOLVED span, not the authored one** (`UpdateLoopRange` through
  `FrameSpanContextService.GetShownSpan`): an anchored child follows its parent's edge, so autoplay
  read from `obj.Span` looped over numbers the Local timeline was not drawing - the last 60 frames
  of a lengthened prefab child never ran, and a child of a parent shrunk under it played longer
  than it plays. The ruler, the scrub and the loop come out of one derivation now.
- `SelectionSummaryService` - the one selection control every surface shows: its label
  (`Select (N)` / `No Selection`), its checked state and its action. See "Input ownership and the
  context menu" in `Utils/CLAUDE.md`; nothing else may format that label or decide what pressing it does.
- `ReferenceNameService` - what a reference is CALLED, for every field that holds one (shape,
  collider, texture, font, audio, theme, effect, prefab, object). It replaced `Utils/ReferenceLabels`,
  which printed the raw id on the grounds that a name can be missing, duplicated or renamed while the
  id is what the file stores - true, and the wrong trade for a BUTTON: an id is what a bug report is
  matched against, not what an author recognises, and the picker that fills the field lists names.
  **The id is the FALLBACK, never the value**, so a resource with no resolvable name still shows one
  thing that identifies it, and nothing here ever returns an empty string. Every lookup delegates to
  whichever helper already owns that domain's naming (`ShapePreviewUtils.TryGetName`,
  `SearchResourceTitles`, `ThemeDisplayUtils.TryGetName`), which is what keeps a picker cell and the
  button that opened it from disagreeing. `ShapePreviewUtils.GetDisplayName` stays the PICKER CELL's
  call - its `(unnamed)`/`(missing)` answers are readable only next to the preview drawn beside them -
  and `TryGetName` is the same two lookups without them. Every dependency may be null, since
  `GeneratorFormBuilder` is constructed without registries in an EditMode test.

- `PingSelectionService` - the **Ping** action (`ping`, the input-panel button beside `camera`, and
  the `Ping Selection` command): "show me this object", on all three surfaces at once. The viewport is
  framed on it (`EditorInputCameraView.FocusRect` - `CameraMath.CalculateContainHeightViewport` plus
  the same zoom clamp every pan/pinch obeys, so a zero-sized object cannot ask for an orthographic
  size of 0), and the timeline and the hierarchy are reached through `SelectionRevealService.Reveal`
  rather than by subscribing to either of them - one channel, so the two can never disagree about a
  ping. **It frames into `input-panel`, not into the screen** - see "Framing into the panel, not the
  screen" in `ViewsUnmanaged/CLAUDE.md`; the `camera` button beside it takes the same route.
  Two decisions worth keeping: the walk order is REMEMBERED (`Utils/PingCycle`, sorted by `ObjectId`
  so it does not depend on a `NativeHashSet`'s bucket layout) and invalidated from
  `SelectionService.OnChanged` alone - pressing Ping repeatedly walks a multi-selection, and only
  touching the selection may start that walk over, which is why the cursor cannot be derived per
  press. And an object outside the current frame is SKIPPED, never dropped from the order: it is
  still selected and comes back when the playhead reaches its span, so removing it would renumber
  the walk on every frame change. `CanPing` (what the button's enabled state polls) therefore asks
  about the selection, not about the frame.
- `DeleteSelectionService` - carries out the global Delete keybinding. WHICH domains one press
  reaches is `EditorInputRoles.ResolveDeleteTargets`' answer (keyframes outrank the objects owning
  them); this service only executes it, one `TryDeleteXxx` per returned flag.
  **A delete takes the SUBTREE**, in both object paths (`ObjectSubtreeUtils.CollectIds`, deepest
  first inside one group so the reverse-order Undo puts a parent back before its child). Deleting
  only what was selected left an ORPHAN behind - an object whose `ParentObjectId` names nothing,
  which the runtime declines to draw and the frame hierarchy has no row to put under, so the only
  thing still reporting it was the rules analyzer, naming an object the author could not find. One
  was found in a real level exactly that way.
- `TimelineToolTabResetService` - what answers the one objection a per-tab tool has: with
  `EditorTimelineSettings.ToolResetOnTabChange` on (the default), the tab arrived at comes back on
  Selection rather than on a blade left armed there ten minutes ago. A service of its own because
  a tab change belongs to no single timeline - six views subscribing would run it six times per
  switch, five of them into a slot nobody is looking at. It and `TimelineToolShortcuts.ScopeOf`
  are the only places `BottomPanelTab` and `TimelineToolScope` meet.
- `TimelineToolShortcutService` - the keyboard half of `TimelineToolModeService`: `v` / `n` / `c` for
  Selection / Edges / Scissors. A service rather than three lines in a timeline view because the press
  belongs to no single one of them - which timeline it reaches is whichever tab is up, and whether
  that timeline HAS the tool is `Utils/TimelineToolShortcuts`' answer. A press it cannot honour does
  nothing rather than falling back, or the Local tab (points, so Selection only) would overwrite the
  tool chosen for the Level tab. Polled without focus like Delete, and refused while a text field has
  focus for the same reason - they are bare letters.
- `ClipboardService` - Ctrl+C/Ctrl+V/Ctrl+D plus the toolbar's own Copy/Paste buttons. See `Docs/Editor/CLIPBOARD_AND_MULTISELECT.md`.
- `PrefabModeService` - enters/exits **Prefab Mode**: editing a `Prefab` template's content. Sessions
  NEST, through its own `PrefabModeStack`: `ExitPrefabMode` pops one template, `ExitAllPrefabModes`
  pops the lot, and `ActivePrefab`/`ActivePlacement` are the top of that stack. **It clears the
  selection on EVERY transition, and that is what keeps the scopes from mixing** - an id selected in
  one scope is meaningless in another. What a pop restores is the frame's own remembered set
  (`ReportSelection` / `PrefabModeFrame.Selection`). See `Docs/Editor/PREFAB_MODE.md`.
- `PrefabFlattenService` - **the only place a placement is flattened from**, and the reason is that. See `Docs/Editor/PREFAB_MODE.md`.
- `PrefabPackService` - **the only place a selection becomes a template**, its inverse, on four
  surfaces. `CanPack` refuses a placement and every materialized child of one; what those objects are
  offered instead is `PrefabModeService.TryResolveOpenTarget`, the exact complement. See
  `Docs/Editor/PREFAB_MODE.md`.
- `RawEditService` - the **Raw** tab's session, and deliberately `LevelRulesService`'s shape exactly
  (read that one first; every trap it documents applies here). Three states: `ReadOnly` (the tree reads
  the live model, nothing here has touched it), `Preparing` (a draft copy is being taken off the main
  thread - legal because the SDK assembly is `noEngineReferences`, so the model is plain managed data),
  `Editing` (every write lands on the draft; playback, selection and the undo stack all keep working).
  Out via `Apply` - one `OpLevelRawEdit` carrying the whole batch - or `Discard`. Blocked in Prefab Mode
  for `LevelRulesService`'s reason and read off `GameData.ActivePrefabId` rather than
  `PrefabModeService` (injecting that closes a VContainer cycle through
  `EditorPanelsService`→`LevelSettingsView`). Four things worth knowing:
  - **It validates nothing, on purpose, and that is half the feature.** No `RuleContext`, no
    `ValidationFacade`, no `IsValueAllowed`/`SetValueChecked`, no clamp, no "this value breaks a rule"
    marker. Raw is the one surface through which deliberately broken data reaches a level, so the
    editor and the runtime can be tested against it; a crash found this way is a bug found. Don't add
    a check here.
  - **`ModelVersion` and the model INSTANCE answer different questions.** Entering/leaving Edit Mode
    swaps which model the tree reads; an operation from elsewhere rewrites the same instance in place,
    which the instance cannot show. A committed field edit inside the session bumps neither, because
    collapsing the tree on every edited value would make the tab unusable.
  - A draft goes stale the moment the level moves under it, so any external `AnyApplied` drops the
    session - and cancels a copy still in flight rather than adopting one born stale.
  - After a commit it reports a resource-id drift to `UserLogger` as **information, not a warning about
    the data**: `AddLevel` does not rebuild `RegistryManager`, so textures/fonts/audio keep resolving
    against ids the level no longer uses until a reload. See `GameEditor`'s `LevelSnapshotOperation`.
- **`EditorReadOnlyService` + `OperationHistoryJumpService` - the History tab's engine.** The tab. See `Docs/Architecture/OPERATION_GRAPH.md`.
- `AudioSelectionService` - `SelectionService`'s analog scoped to `AudioId`, drives
  `AudioTimelineView` and the Audio inspector tab.
- `MultiSelectModeService` - the multi-selection mode. **Ctrl is the only modifier**, everywhere:. See `Docs/Editor/CLIPBOARD_AND_MULTISELECT.md`.
- `LevelThemesService`, `LevelEffectsService`, `LevelPrefabsService` - same shape as
  `LevelResourcesService`/`LevelShapesService` below (add/remove/rename a resource, routed through
  `OperationPool`/`LevelEditor.Execute`), plus `ExportToLibrary` into the device-wide library services
  in `Services.Root`. **Importing is not theirs**: every import - the library browsers, the pickers,
  the Collections tab - goes through `CollectionImportService` (below), so an id the level already has
  gets ONE answer everywhere (ask), never a throw on one surface and a silent keep on another.
  `LevelPrefabsService.StageFromLibraryAsync` stages a prefab pick into the caller's group and returns
  the id the template ended up under.
  **`ExportToLibrary` takes no format
  argument** - all four read `GameEditorSettings.Serialization.ResourcesMode` themselves, since the wire
  format is one device-wide preference rather than a per-export decision. That is why the resource
  rows no longer carry an `export-format` dropdown each (four `Level*Item.uxml` templates and the
  four views' `== "Bson" ? Bson : Json` ternaries went with them - see `Core`'s
  `SerializationModeUtils` for why that shape was a bug waiting on a third enum member).
- `CollectionImportService` - **the one way a resource enters a level from outside it**: from a
  collection, from the personal library (`FromLibrary` wraps one model as a one-entry collection), from
  a picker. The SDK's `CollectionImportPlanner` decides the closure, which entries are new, identical or
  in CONFLICT (same id, different content - decided by the generated `Equals`), fresh level ids and
  unique file names for textures/fonts/audio, and the `ResourceRemap` every imported model is rewritten
  through. A conflict asks (`IResourceConflictResolver` -> `ViewsUnmanaged/ResourceConflictView`: keep
  the level's, or import as a copy under a new id) - there is no silent winner. Files are copied and
  loaded into `RegistryManager` BEFORE anything is staged, since an operation must stay synchronous; a
  failed load aborts the whole import. `ImportAsync` commits one group (`op_group_import-resources`),
  resource adds plus `OpMetaMergeResourceRecords` for the credits - one undo step. `StageAsync` stages
  into the CALLER's group, which is how a picker imports and assigns in one step.
- `LibraryPickStaging` - the pickers' half of that: `NeedsImport(id)` asks whether a picked theme,
  shape or effect lives only in the library, `Stage(...)` imports it into the field's own group and
  returns the id to assign (a copy moves it). A picker that cannot import (particle shapes, generator
  forms) opens its search with `offerLibrary: false` instead.
- `WorkshopPublishService` - the host half of a Workshop upload: grades a level
  (`PublishReadinessAnalyzer`) or a collection (`CollectionReadinessAnalyzer`) against a
  `PublishProfile`, stages a clean copy under `temporaryCachePath/workshop-staging/<bhid>` (levels
  through `LevelArchiveWriter.WriteFolderAsync`, collections through `CollectionWriter`), cleared before
  and after, and hands `Services.Shared`'s `SteamWorkshopPublisher` a request. A protected level is
  refused. The Steam half is `Specifics.Steam` - see `Assets/Code/Specifics/CLAUDE.md`.
- `Share/` - **every way something leaves the device**, one class per destination behind
  `IShareDestination`: `ArchiveShareDestination` (every subject; the level's seven export modes, a
  collection or a single resource as .zip/.tar.gz, each optionally behind a password - encryption is
  a property of the archive, not of its content), `AfterbeatShareDestination` (level, desktop only)
  and `SteamWorkshopShareDestination` (level and own collections, Steam build only). Availability is a
  capability, never a platform name, and a destination the game does not offer yet has no class at
  all. Each `Open` returns an `IShareSession` that draws its own controls, runs its OWN check by
  itself (Archive: `PublishProfile.CreateOpen`; Steam: `CreateStandard`, fixed; Afterbeat: the
  conversion itself, in memory, before a folder is picked) and exposes `CanRun`. There is no Check
  button and no profile dropdown - a grade against a profile the destination does not use answered
  nothing. A SINGLE RESOURCE is shared as a collection of one built in memory
  (`CollectionsService.BuildSelection`, the same planner as `CopyInto`, so it carries its closure and
  credits). `ShareDestinationRegistry` is the order the picker lists them; `ViewsUnmanaged/ShareView`
  is the one surface drawing them.
- `EditorAudioMuteService`, `EditorPostProcessingService` - tiny editor-preview-toggle services (mute
  all audio / force post-processing off while editing); both reset their `LevelPlayer` flag to the
  "on" default in `Dispose` so leaving the editor never leaves gameplay silently muted/PP-disabled.
- `EditorSoundService` - **the only thing that makes a sound on this screen**, and it says what an
  edit RESULTED in rather than that one happened: a save, a refusal, an undo or redo, a deletion,
  a mode change. The app-wide `UiSoundRouter` is silent for the whole editor scope
  (`UiSoundScale.Editor`) - no click, no hover, no open, no close - because an author meets these
  controls for hours and the same rate of feedback is fatigue. Undo/redo is additionally gated on
  `LevelEditor.IsLocked`, or a history-tree jump (one operation per frame) would be a comb rather
  than a sound. See root CLAUDE.md, "Interface sound".
- **The audio-preview pool is `Services.Shared`'s `AppAudioService` now**, registered in
  `RootScope`. `EditorAudioService` was that pool, owned by this scope; it was promoted whole
  (same `Play`/`Finished` contract, so `LevelAudiosView`/`InspectorAudioView`/`AudioSearchProvider`
  only changed a field type) so that the sound of leaving a screen can outlive the screen. A
  preview plays under `Audio.Game`, not the editor's own fader: it is the level's content.
- `EditorAvatarService`, `EditorCameraService` - the preview/test avatar and its camera used for
  in-editor playback; `EditorAvatarService` is this screen's `BaseAvatarService`
  (`Services.Root.Utils`) subclass, the sibling of `Services.Game`'s `GameAvatarService`. Its toggle
  (`editor-player-active`) is **also the input-ownership switch**: creating the avatar claims every
  viewport touch unless the bot drives it (`RefreshTouchOwnership`) (see `EditorInputCameraView` in this assembly's root `CLAUDE.md`), emits `TouchOwnershipChanged` for `EditorView`'s
  on-screen notice, and drops the gizmo mode to `None` (gated by
  `GameEditorSettings.Player.ResetGizmos` - handles that cannot be grabbed are worse than no handles).
  The toggle's starting state is `GameEditorSettings.Player.ActiveDefault`, and it is **off on every
  platform** - the editor opens to edit, and on touch the avatar takes the whole viewport the moment it
  exists. It was seeded per platform into a fresh settings file once (desktop on, mobile off, by
  `RootEntryPoint` off an `InputPlatformRules` answer); one behaviour everywhere beat a free preview on
  a mouse, so both the seed and that rule are gone and the field is the author's own from the first
  launch. Claims are released on `Dispose`, same shape as the service's
  existing `ClaimKeys`/`OverrideHoldButton` pair.
  **The bot is one bool on this screen, deliberately.** `GameEditorSettings.Player.BotControl` is a
  toggle, not a `BotKind` picker, and `EditorAvatarService` maps it to `BotKind.Reflex` - a bot
  here is a way of watching the level you are editing play itself, so the only one that fits is the
  one that needs nothing prepared and survives a scrub. A baked bot has nothing to replay while the
  level changes under it, so a dropdown here would be an option with one correct answer. The launch
  screens (menu + the editor's own Play tab) are where a real `BotKind` is chosen, per run.
- `FileSystemService` - native OS file-picker/reveal-in-explorer wrapper, with TWO backends: the
  vendored Standalone File Browser on desktop and the Editor, and the Storage Access Framework on
  Android (through `Services.Shared`'s `NativeStorageProvider`). **Its one `IsSupported` became four
  capabilities** - `CanPickFile`/`CanPickFolder`/`CanSaveFile`, `CanRevealFolder` and
  `CanUseRawPaths` - because Android has the pickers and neither of the other two. **The pickers are
  `UniTask` on every platform** (SAF answers through an Activity result), and **what they return is
  not always a path**: on Android it is a `content://` uri, and the only thing allowed to open one is
  `Services.Shared`'s `PickedLocationStores`. Ask `CanUseRawPaths` before handing a picked location
  to anything that takes a path - `ABFolderService` is exactly that and is desktop-only because of
  it. See `Docs/Architecture/ANDROID_STORAGE.md`.
- `LevelArchiveService` - exporting the open level as an **archive**: a folder, a `.tar.gz` or a
  `.zip`, protected or not. It owns only the host's half - which folder the author picked and
  which thread the compression runs on; the format itself is the SDK's (`Services/LevelArchive`,
  `Services/Archive`, `Services/Crypto`), and `Docs/Issues/ARCHIVE_HISTORY.md` is the record.
  Import is the other direction and is **not** a
  service here: it is a level generator (`gen_level_archive`), for the same reason the Afterbeat
  import is one.
- `ABFolderService` - reading and writing Afterbeat level folders on disk, i.e. the half of that
  interop the SDK deliberately cannot do (`Interop/AfterBeat` reads no files). The mapping itself
  lives in the SDK; this is the file IO around it.
- `LevelLogoService` - setting, clearing and reloading the open level's cover image.
- `FrameSpanContextService` - resolves the PARENT span an object's or audio track's own span is
  displayed and fitted against. One service rather than each view walking the scope itself, because
  "what is this span inside of" has one answer and three consumers (`FrameSpanView`, the inspector's
  span row, the timeline's clamping). `GetShownSpan` is the whole of "what span is this DRAWN at",
  moved out of `LocalTimelineView` so the two surfaces cannot drift: an anchored far edge is
  substituted from the parent's while the start stays authored, and a **template root** answers with
  the scope's own timeline outright - it has no parent to resolve against and `Prefab.Root.Span` is
  read by nothing. `IsTemplateRoot` is the same question asked as a bool, which is what the
  inspector omits its span block on.
- `AudioDurationReader` - static, reads a song's length out of its container header instead of
  decoding it. **Never throws**: an unreadable song is a level that falls back, not an import that
  fails.
- The **search stack** - `Services/Search/` + `Models/Search/` + `Views/Search/`; see
  `Services/Search/CLAUDE.md`. (It replaced a single `ObjectSearchService`, which no longer exists.)
- `LevelResourcesService` / `LevelShapesService` - add/remove/reimport a single custom
  texture/font/audio/shape on the currently open level, keeping `GameData.Level.Resources` (the
  persisted model) and `RegistryManager` (in-memory registries) in sync, routed through
  `OperationPool`/`LevelEditor.Execute` for undo/redo.
- `GizmosModeService` / `GizmosOverlayService` / `GizmosInputService` /
  `GizmosModeKeybindingService` - the viewport drag-handle set; see "Viewport gizmos" in `Docs/Editor/VIEWPORT_OVERLAYS.md`.
- `SelectionColliderOverlayService` / `ColliderViewModeService` / `ColliderOverlayService` - the two
  collider overlays; see "Seeing the colliders" in `Docs/Editor/VIEWPORT_OVERLAYS.md`.
- `ReflexDebugOverlayService` - the bot's own overlay, `BaseInframeService`; see "What the bot
  sees" in `Docs/Editor/VIEWPORT_OVERLAYS.md`. Not part of the gizmo/collider/grid mode set: it answers to four preferences on
  `GameEditorSettings.Player`, not to a viewport mode.
- `EditorPreviewModeService` - the held key that takes the whole interface off the screen: the UI
  stops being composited and every overlay below tears its inframe objects down for as long as it is
  down. The one thing that stays is the avatar, which is what the author is previewing with. See
  `Docs/Editor/VIEWPORT_OVERLAYS.md`, "Getting out of the way".
- `GridModeService` / `GridOverlayService` - the viewport grid's session toggle and its renderer;
  see "The viewport grid" in `Docs/Editor/VIEWPORT_OVERLAYS.md`. Deliberately not folded into `GizmosModeService`: the grid is drawn
  whichever handle is active, and it is the one overlay that also answers an INPUT question (what a
  position drag snaps onto).
- `MarchingLinesPool` - shared "marching ants" dashed-line renderer both `InframeSelectionService`
  (object selection outline) and `InframeCameraRectService` (camera bounds overlay) build their
  overlays out of; owns the actual inframe render objects, callers only hold
  `MarchingLineChildrenHandle`s. Thickness and dash step are **per line**, which is what lets the
  selection border give its four edges four different ones.
- `InframeSelectionService` - the selection border, at a **constant on-screen weight**: it multiplies
  `EditorSettings.InframeSelectionLine[Thickness|StepLength]` by the camera's zoom (the same
  `orthographicSize / CameraDragViewportSettings.DefaultSize` factor gizmos and the grid use) and
  divides the selected object's own `scale` back out, per axis - the dashes are that object's
  CHILDREN, so `RectTransform2D.Apply` would otherwise multiply their weight by it. Its `size` is
  deliberately not divided out: the border has to describe the rect - except for an EFFECT, which is
  outlined by the box its particles occupy instead (`BoxOf`, the same answer the picker gives, so what
  an author clicks and what they then see outlined are one box). That box carries an OFFSET as well as
  a size, since particles go wherever they were emitted rather than staying centred on the emitter,
  and the service remembers the last one each selected effect was seen at - a scrub reinitializes the
  graph, so the frame after one has no particles to measure and the border would otherwise blink out
  and back. A bare rect and a prefab placement keep their zero and outline nothing worth seeing; they
  are selected from the hierarchy.
  **Each corner is covered by exactly one strip**, and opposite edges run the SAME way rather than
  around the perimeter: dashes are cut from a strip's own start, so walking the outline in a circle
  gave the four edges a four-fold rotational symmetry with no mirror in it - which at one or two
  dashes an edge is a swastika and nothing else. See `SelectionBorderMath` and
  `Docs/Issues/OBJECT_SIZE_DEFAULTS_HISTORY.md`. Both settings therefore read as
  "how wide on screen at the default zoom", not "how wide in the level". The geometry is
  `Utils/SelectionBorderMath` (covered by `Tests/SelectionBorderMathTests`), including the
  `MaxDashesPerStrip` cap - zooming in shrinks the world-space step, so a level-sized object would
  otherwise be cut into unboundedly many dashes, each a real inframe object.
