# Editor services: design facts

Split out of `Assets/Code/Services/GameEditor/Services/CLAUDE.md`, which keeps the summary and links here.

The decisions behind the editor's DI singletons (`Assets/Code/Services/GameEditor/Services`) that have
no subsystem document of their own. The services that do are documented there: saving and the dirty
flag in `SAVING_AND_DIRTY_STATE.md`, panels in `PANELS.md`, Prefab Mode in `PREFAB_MODE.md`, the
viewport overlays and the selection border in `VIEWPORT_OVERLAYS.md`, resources and imports in
`LEVEL_RESOURCES.md`, the preview avatar in `PREVIEW_AVATAR.md`, `SelectionService` and the clipboard
in `CLIPBOARD_AND_MULTISELECT.md`, the History tab in `Docs/Architecture/OPERATION_GRAPH.md`, search
in `SEARCH_PROVIDERS.md`.

These services carry editor-domain logic (selection, camera input, resource add/remove, panel and tab
UI state, the marching-ants overlay pool, delete routing) and have no UXML binding of their own - Views
consume them.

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
  after-every-edit replay is `OnReaffirm`, which this service does not hear at all).
  `SelectionRevealService` remembers what it has announced and forgets it on deselect, so only a
  genuinely NEW selection reveals.
- **A hidden surface remembers the request instead of dropping it.** A hidden subtree's layout is
  frozen (its viewport reads as `NaN`), so both consumers defer: `BaseTimelineView
  .RequestScrollIntoView` keeps the item until `CheckBecameVisible`, and the hierarchy keeps the
  `ObjectId` until its row exists AND the panel is up - the tree is rebuilt per simulated frame, so
  the row for an object may not exist yet on the frame the selection was made.
- **`Reveal(ObjectId)` is the one way past the "genuinely new" filter**, and it exists for Ping
  (`PingSelectionService`): asking to be shown an object that is already selected is exactly the
  repeat this service swallows. It pushes into the same channel rather than adding a second one.
- Consumers are `LevelTimelineView` (clips) and `FrameHierarchyView` (rows). `LocalTimelineView`
  is deliberately not one - it shows the selected object's own tracks, so there is nothing in it to
  scroll TO. **The channel is LEVEL-ONLY, and the reason is its consumers rather than Prefab Mode**:
  both of them are level surfaces, and a selection made inside a template carries ids unique only to
  that template, so `OnAdd` drops everything raised while `GameData.ActivePrefabId` is set.

## Ping (`PingSelectionService`)

The **Ping** action (`ping`, the input-panel button beside `camera`, and the `Ping Selection`
command): "show me this object", on all three surfaces at once. The viewport is framed on it
(`EditorInputCameraView.FocusRect` - `CameraMath.CalculateContainHeightViewport` plus the same zoom
clamp every pan/pinch obeys, so a zero-sized object cannot ask for an orthographic size of 0), and the
timeline and the hierarchy are reached through `SelectionRevealService.Reveal` rather than by
subscribing to either of them - one channel, so the two can never disagree about a ping. **It frames
into `input-panel`, not into the screen** - see "Framing into the panel, not the screen" in
`Docs/Editor/EDITOR_VIEWS.md`; the `camera` button beside it takes the
same route.

- **The walk order is REMEMBERED** (`Utils/PingCycle`, sorted by `ObjectId` so it does not depend on a
  `NativeHashSet`'s bucket layout) and invalidated from `SelectionService.OnChanged` alone - pressing
  Ping repeatedly walks a multi-selection, and only touching the selection may start that walk over,
  which is why the cursor cannot be derived per press.
- **An object outside the current frame is SKIPPED, never dropped from the order**: it is still
  selected and comes back when the playhead reaches its span, so removing it would renumber the walk
  on every frame change. `CanPing` (what the button's enabled state polls) therefore asks about the
  selection, not about the frame.

## Key and audio selection

- **`KeySelectionService`** is `SelectionService`'s shape for individual keyframes (`KeyId`), narrower
  in scope: it mediates `LocalTimelineView` and `InspectorKeyView` only. Object selection and key
  selection are mutually exclusive by design - selecting one clears the other's event-domain keys /
  clears object selection respectively.
- **`AudioSelectionService`** is `SelectionService`'s analog scoped to `AudioId`; it drives
  `AudioTimelineView` and the Audio inspector tab.
- Both carry the `OnAdd`/`OnRemove`/`OnChanged` trio (UniRx `Subject`s), with the same meaning as on
  `SelectionService` (`CLIPBOARD_AND_MULTISELECT.md`).

## Delete (`DeleteSelectionService`)

Carries out the global Delete keybinding. WHICH domains one press reaches is
`EditorInputRoles.ResolveDeleteTargets`' answer (keyframes outrank the objects owning them); this
service only executes it, one `TryDeleteXxx` per returned flag.

**A delete takes the SUBTREE**, in both object paths (`ObjectSubtreeUtils.CollectIds`, deepest first
inside one group so the reverse-order Undo puts a parent back before its child). Deleting only what was
selected leaves an ORPHAN behind - an object whose `ParentObjectId` names nothing, which the runtime
declines to draw and the frame hierarchy has no row to put under, so the only thing still reporting it
was the rules analyzer, naming an object the author could not find. One was found in a real level
exactly that way.

## What is folded (`ExpansionService`, `TimelineFoldService`)

`ExpansionService` is **who owns "what is folded"**, for the frame hierarchy AND the object timelines.
It began as a private field on `FrameHierarchyView`, which was right while the tree was the only thing
that folded. The data type is `Models/HierarchyExpansion` (`EDITOR_VIEWS.md`, "Models").

- **The STARTING rung of each surface is a setting** (`Interface.HierarchyExpansion` /
  `.TimelineExpansion`), pulled through a delegate so `Clear` re-reads it, and compared in
  `OnSettingsChanged` so moving one resets at the moment it is chosen. The initial RUNGS are BOTH
  `Partial` - the rung that shows authored content and folds what the mask calls structure, which is
  what a level is opened to look at on either surface. They once disagreed (hierarchy COLLAPSED,
  timeline EXPANDED, each surface's own behaviour from before either was configurable), and they are
  still two settings rather than one because they are two answers.
- **`LevelTimeline` is the level's own instance asked for BY NAME**, where `Timeline` resolves the
  scope off `GameData.ActivePrefabId` on read. The level timeline and the hierarchy draw `Level.Game`
  whatever scope is active, so asking the resolving accessor there folded the LEVEL with the
  TEMPLATE's state - which is what left a placement's children drawn after leaving Prefab Mode.
  `PrefabModeService` raises `Notify()` on both ends of a mode change, since nothing else tells those
  surfaces the answer moved.
- **Two instances, not one**, and `GameEditorSettings.Interface.SyncTimelineExpansion` decides which
  is handed out: synced hands the timeline the hierarchy's own instance, which is what makes "both
  surfaces on one rung" fall out with no second mode to keep in step - and is why `Synced` needs no
  special case anywhere: one instance carries one mode.
- **The scopes are separate, and that is correctness rather than tidiness** - a template numbers its
  objects from one exactly as the level does, so one shared exception set folds unrelated rows on
  entering Prefab Mode. The template's pair is reset when the active `PrefabId` changes, resolved
  lazily off `GameData` rather than pushed by `PrefabModeService`, which sits ABOVE this.
- **`Notify()` is raised by the WRITER, never inside the model**: one notification per gesture, not
  one per row.
- **Flipping the sync setting CLEARS every scope**, off `GameData.OnSettingsChanged` with the value
  compared rather than assumed (every save arrives there, whatever it changed). Which instance
  `Timeline` hands out is resolved on READ, so the swap is otherwise silent - both surfaces kept their
  old rows until an unrelated edit rebuilt them, and the timeline then inherited exceptions collected
  against the OPPOSITE default, where the same set means the reverse. The defaults are the one state
  the two agree in, and the `Notify` that goes with the reset is what makes the change visible at the
  moment it is made.
- **The state is a MODE, not a bool** (`Models/HierarchyExpansion`, `Models/ExpansionMode`):
  `Expanded` / `Partial` / `Collapsed`, which the one fold button on each surface cycles through in
  that order, always three steps. A mode resolves to an `ObjectTypeMask` where a bit PRESENT means
  that kind of object is shown unfolded - `All` and `None` at the two ends, and in the middle
  `GameEditorSettings.Interface.ExpansionMask`, the one mask both surfaces and both scopes share and
  the only rung an author configures (Settings > Game Editor > Interface, or a HOLD on the fold
  button, which opens `ViewsUnmanaged/ExpansionMaskView`).
- **That mask is PULLED, never pushed.** Each instance is handed a delegate reading the setting, so an
  edit made while an editor window is open changes what it draws with no further press and with
  nothing here to keep in step. What this service does owe the change is INVALIDATION: an exception
  means "this node disagrees with its kind's base", so a moved bit silently inverts every exception on
  a node of that kind - and only the instances actually sitting on the middle rung, since the two ends
  resolve to `All`/`None` whatever the mask says and clearing them would throw away an author's folds
  for nothing. `OnSettingsChanged` therefore makes two independent comparisons, and the mask one ends
  in `ResetExceptions` + `Notify` rather than a full `Clear`.

`TimelineFoldService` is "fold what I have in front of me", for the surfaces with no clip to
double-click (the command palette, `Ctrl+E`). It has `DeleteSelectionService`'s shape exactly. There
is no second source of "what is pointed at" here: the Prefab timeline's own single highlight existed
only while `SelectionService` was a no-op inside a template, and `SelectionService` is scope-relative,
so both services ask it and nothing else. A mixed selection is driven to ONE state rather than flipped
per object (a press that closed half of what it opened would be unrepeatable), and it writes nothing to
the level - no operation, no undo step, no busy slot.

## Timeline tools (`TimelineToolTabResetService`, `TimelineToolShortcutService`)

- **`TimelineToolTabResetService`** answers the one objection a per-tab tool has: with
  `EditorTimelineSettings.ToolResetOnTabChange` on (the default), the tab arrived at comes back on
  Selection rather than on a blade left armed there ten minutes ago. A service of its own because a
  tab change belongs to no single timeline - six views subscribing would run it six times per switch,
  five of them into a slot nobody is looking at. It and `TimelineToolShortcuts.ScopeOf` are the only
  places `BottomPanelTab` and `TimelineToolScope` meet.
- **`TimelineToolShortcutService`** is the keyboard half of `TimelineToolModeService`: `v` / `n` / `c`
  for Selection / Edges / Scissors. A service rather than three lines in a timeline view because the
  press belongs to no single one of them - which timeline it reaches is whichever tab is up, and
  whether that timeline HAS the tool is `Utils/TimelineToolShortcuts`' answer. A press it cannot honour
  does nothing rather than falling back, or the Local tab (points, so Selection only) would overwrite
  the tool chosen for the Level tab. Polled without focus like Delete, and refused while a text field
  has focus for the same reason - they are bare letters.

## What a span is shown inside (`FrameSpanContextService`)

Resolves the PARENT span an object's or audio track's own span is displayed and fitted against. One
service rather than each view walking the scope itself, because "what is this span inside of" has one
answer and three consumers (`FrameSpanView`, the inspector's span row, the timeline's clamping).
`GetShownSpan` is the whole of "what span is this DRAWN at", taken out of `LocalTimelineView` so the
two surfaces cannot drift: an anchored far edge is substituted from the parent's while the start stays
authored, and a **template root** answers with the scope's own timeline outright - it has no parent to
resolve against and `Prefab.Root.Span` is read by nothing. `IsTemplateRoot` is the same question asked
as a bool, which is what the inspector omits its span block on. The loop range that reads it is in
`PANELS.md`.

## What a reference is called (`ReferenceNameService`)

What a reference is CALLED, for every field that holds one (shape, collider, texture, font, audio,
theme, effect, prefab, object). It replaced `Utils/ReferenceLabels`, which printed the raw id on the
grounds that a name can be missing, duplicated or renamed while the id is what the file stores - true,
and the wrong trade for a BUTTON: an id is what a bug report is matched against, not what an author
recognises, and the picker that fills the field lists names.

- **The id is the FALLBACK, never the value**, so a resource with no resolvable name still shows one
  thing that identifies it, and nothing here ever returns an empty string.
- Every lookup delegates to whichever helper already owns that domain's naming
  (`ShapePreviewUtils.TryGetName`, `SearchResourceTitles`, `ThemeDisplayUtils.TryGetName`), which is
  what keeps a picker cell and the button that opened it from disagreeing.
  `ShapePreviewUtils.GetDisplayName` stays the PICKER CELL's call - its `(unnamed)`/`(missing)`
  answers are readable only next to the preview drawn beside them - and `TryGetName` is the same two
  lookups without them.
- Every dependency may be null, since `GeneratorFormBuilder` is constructed without registries in an
  EditMode test.

## The selection control's label (`SelectionSummaryService`)

The one selection control every surface shows: its label (`Select (N)` / `No Selection`), its checked
state and its action. See "The context menu (`ContextMenuView`, `ContextMenuAnchor`) and the selection control" in
`Docs/Editor/EDITOR_VIEWS.md`; nothing else may format that label or decide what
pressing it does.

## The Rules tab (`LevelRulesService`)

The **Rules** tab: its own `RuleAnalyzer`/`RuleFixer`/`LevelGraphAnalyzer` over a DRAFT copy,
committed by `OpLevelFixRules`. Manual, never on an edit.

- Rows are built by `Utils/RuleIssueFormatter` into `Models/RuleIssueEntry`, which SNAPSHOTS what a row
  said when it was analyzed - the SDK's `RuleIssue` re-reads the live model on every `GetValue()`,
  which is exactly wrong for a list the author is fixing one row at a time.
- A row is tinted by its `RuleGroup` (`.rule-row--error` and friends, `LevelSettingsStyle.uss`), which
  only became visible once the severities were real.
- **There is no severity filter, deliberately**: `FixOne(index)` indexes the SERVICE's list, so
  filtering the view would desync the two and repair the wrong finding - a real hazard traded for a
  cosmetic gain.
- Blocked in Prefab Mode; `RawEditService` below shares the reason and the shape.

## The Raw tab (`RawEditService`)

The **Raw** tab's session, and deliberately `LevelRulesService`'s shape exactly (read that one first;
every trap it documents applies here). Three states: `ReadOnly` (the tree reads the live model, nothing
here has touched it), `Preparing` (a draft copy is being taken off the main thread - legal because the
SDK assembly is `noEngineReferences`, so the model is plain managed data), `Editing` (every write lands
on the draft; playback, selection and the undo stack all keep working). Out via `Apply` - one
`OpLevelRawEdit` carrying the whole batch - or `Discard`. Blocked in Prefab Mode for
`LevelRulesService`'s reason and read off `GameData.ActivePrefabId` rather than `PrefabModeService`
(injecting that closes a VContainer cycle through `EditorPanelsService`→`LevelSettingsView`).

- **It validates nothing, on purpose, and that is half the feature.** No `RuleContext`, no
  `ValidationFacade`, no `IsValueAllowed`/`SetValueChecked`, no clamp, no "this value breaks a rule"
  marker. Raw is the one surface through which deliberately broken data reaches a level, so the editor
  and the runtime can be tested against it; a crash found this way is a bug found. Don't add a check
  here.
- **`ModelVersion` and the model INSTANCE answer different questions.** Entering/leaving Edit Mode
  swaps which model the tree reads; an operation from elsewhere rewrites the same instance in place,
  which the instance cannot show. A committed field edit inside the session bumps neither, because
  collapsing the tree on every edited value would make the tab unusable.
- A draft goes stale the moment the level moves under it, so any external `AnyApplied` drops the
  session - and cancels a copy still in flight rather than adopting one born stale.
- After a commit it reports a resource-id drift to `UserLogger` as **information, not a warning about
  the data**: `AddLevel` does not rebuild `RegistryManager`, so textures/fonts/audio keep resolving
  against ids the level no longer uses until a reload. See `GameEditor`'s `LevelSnapshotOperation`.

## Authoring statistics (`EditorStatisticsService`)

The authoring half of the statistics: time in the editor, saves, autosaves and operations per level,
plus the device-wide authoring counters. It writes only the EDITOR block of a level's file - a preview
run launched from here sets no record, since it plays a level that exists in memory and differs from
the one on disk (`Services.Game`'s `GameStatisticsService.MayRecord` is where that is decided). One
submit per session rather than a write per operation: an edit is a keystroke away from the next one.
Object creations, generator runs and resource additions are read off the applied operation itself
rather than wired into each panel - `ICreateObjectOperation`, `OpRunGenerator`, and the resource
operations' own namespace.

## Everything that leaves the device (`Share/`, `WorkshopPublishService`, `LevelArchiveService`)

- **`Share/` is every way something leaves the device**, one class per destination behind
  `IShareDestination`: `ArchiveShareDestination` (every subject; the level's seven export modes, a
  collection or a single resource as .zip/.tar.gz, each optionally behind a password - encryption is a
  property of the archive, not of its content) and `SteamWorkshopShareDestination` (level and own
  collections, Steam build only). Availability is a capability, never a platform name, and a
  destination the game does not offer yet has no class at all.
- Each `Open` returns an `IShareSession` that draws its own controls, runs its OWN check by itself
  (Archive: `PublishProfile.CreateOpen`; Steam: `CreateStandard`, fixed) and exposes `CanRun`. There
  is no Check button and no profile dropdown - a grade against a profile the destination does not use
  answered nothing.
- A SINGLE RESOURCE is shared as a collection of one built in memory
  (`CollectionsService.BuildSelection`, the same planner as `CopyInto`, so it carries its closure and
  credits). `ShareDestinationRegistry` is the order the picker lists them; `ViewsUnmanaged/ShareView`
  is the one surface drawing them.
- **`WorkshopPublishService`** is the host half of a Workshop upload: grades a level
  (`PublishReadinessAnalyzer`) or a collection (`CollectionReadinessAnalyzer`) against a
  `PublishProfile`, stages a clean copy under `temporaryCachePath/workshop-staging/<bhid>` (levels
  through `LevelArchiveWriter.WriteFolderAsync`, collections through `CollectionWriter`), cleared before
  and after, and hands `Services.Shared`'s `SteamWorkshopPublisher` a request. A protected level is
  refused. The Steam half is `Specifics.Steam` - see `Assets/Code/Specifics/CLAUDE.md`.
- **`LevelArchiveService`** exports the open level as an **archive**: a folder, a `.tar.gz` or a
  `.zip`, protected or not. It owns only the host's half - which folder the author picked and which
  thread the compression runs on; the format itself is the SDK's (`Services/LevelArchive`,
  `Services/Archive`, `Services/Crypto`), and `Docs/Issues/ARCHIVE_HISTORY.md` is the record. Import is
  the other direction and is **not** a service here: it is a level generator (`gen_level_archive`), so
  it is offered on the Create Level screen beside every other way a level starts, and its conversion
  report goes through the same `InteropReportView` any importer's would.

## Small services, and what moved out

- **`EditorAudioMuteService`, `EditorPostProcessingService`** - tiny editor-preview-toggle services
  (mute all audio / force post-processing off while editing); both reset their `LevelPlayer` flag to
  the "on" default in `Dispose` so leaving the editor never leaves gameplay silently muted/PP-disabled.
  `EditorService`'s `LevelPlayer.RoutineCapacityGrowth` follows the same reset-on-Dispose shape.
- **The audio-preview pool is `Services.Shared`'s `AppAudioService`**, registered in `RootScope`.
  `EditorAudioService` was that pool, owned by this scope; it was promoted whole (same
  `Play`/`Finished` contract, so `LevelAudiosView`/`InspectorAudioView`/`AudioSearchProvider` only
  changed a field type) so that the sound of leaving a screen can outlive the screen. A preview plays
  under `Audio.Game`, not the editor's own fader: it is the level's content.
- **`FileSystemService` (the pickers) is not here**: it lives in `Services.Shared`'s `Storage/` and is
  registered in `RootScope`, since Settings' profile transfer needs a picker outside the editor. This
  scope resolves the same instance from its parent.
- **`AudioDurationReader`** - static, reads a song's length out of its container header instead of
  decoding it. **Never throws**: an unreadable song is a level that falls back, not an import that
  fails.
- **The search stack** is `Services/Search/` + `Models/Search/` + `Views/Search/`; it replaced a single
  `ObjectSearchService`, which no longer exists. See `SEARCH_PROVIDERS.md`.
- **`EditorCameraService`** - the camera used for in-editor playback, beside `EditorAvatarService`
  (`PREVIEW_AVATAR.md`).
