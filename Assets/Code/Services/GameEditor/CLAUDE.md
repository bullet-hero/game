# CLAUDE.md - Assets/Code/Services/GameEditor

This file is scoped to `Services.GameEditor` (asmdef), the VContainer scope + UI Toolkit screens
for the **in-game level editor** (not a Unity Editor extension - see root CLAUDE.md's "The in-game
level editor is not Unity Editor tooling"). It depends on `Core`, `GameEditor` (the editing-domain asmdef at
`Assets/Code/GameEditor` - operation/undo-redo pattern), `GamePlayer` (simulation/rendering),
`Services.Shared`, `Services.Root`, `Shared`.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, UIToolkit `.uxml`/`.uss` placement,
empty keyframe collections are valid data, etc.) - this file only adds folder-local context.

**This folder's documentation is per-subfolder.** The index below names every folder and the file
that describes it; each of those loads only when you touch a file in that folder. What stays here is
the composition root, the index, the rules that bind the whole assembly, and the cross-folder
pointers.

## Composition root

- `EditorScope.cs` - top-level file of this folder (`Assets/Code/Services/GameEditor/EditorScope.cs`,
  not under `Services/` despite that also being a subfolder name here) - the `RootChildLifetimeScope`
  for this screen. Registers every singleton
  service/view in this folder via `builder.Register<T>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf()`.
  `ConfigureUI` wires every UI Toolkit view to its root element name via
  `RegisterView`/`RegisterViewUnmanaged` (SimpleUITK) - the string given there is the ground truth
  for which `.uxml` element a view binds to; check it before guessing at UXML element names.
- `EditorEntryPoint.cs` - `IAsyncStartable`, shows `EditorView` + `EditorSettingsView` on scope start,
  and claims `GameEditor`'s `ValueClampReporter` for the editor's lifetime: `Sink` is repointed at
  `UserLogger.Warn` so a clamped field reports into the console the author already has open, and
  `Enabled` comes from `GameEditorSettings.Interface.LogValueClamps`. Both are restored on `Dispose` - the static
  outlives the scope, and leaving it pointing at a disposed `UserLogger` would make the next screen's
  first clamp report into a dead object (same reset-on-Dispose shape as `EditorAudioMuteService`).

## Folder index

| Folder | What is in it | Its own file |
|---|---|---|
| `Services/` | DI singletons with editor-domain logic (selection, camera input, resource add/remove, panel/tab | `Services/CLAUDE.md` |
| `InspectorBeat/` | `InspectorBeatView`, a SIXTH right-panel tab root (`inspector-beat-tab`), bound to | `InspectorBeat/CLAUDE.md` |
| `Views/` | top-level `ViewParent`/`View` screens registered via `RegisterView` (managed - visibility | `Views/CLAUDE.md` |
| `ViewsUnmanaged/` | sub-panels registered via `RegisterViewUnmanaged` (visibility driven by their own parent, e.g. | `ViewsUnmanaged/CLAUDE.md` |
| `ViewsUnmanaged/Raw/` | the Level Settings **Raw** tab: the whole persisted model as one tree of `[JsonProperty]` slots | `ViewsUnmanaged/Raw/CLAUDE.md` |
| `ViewsUnmanaged/Resources/` | the "Level Settings" resource-management tabs. Beyond the originally-documented | `ViewsUnmanaged/Resources/CLAUDE.md` |
| `InspectorEffect/` | a third right-panel tab-root, alongside `Inspector/`/`InspectorKey/`, not mentioned by the | `InspectorEffect/CLAUDE.md` |
| `InspectorAudio/` | same shape as `InspectorEffect/`, for `AudioEffects` on a `LevelTrack`: `InspectorAudioView` | `InspectorAudio/CLAUDE.md` |
| `Inspector/` | right-panel "Object" tab: `InspectorView` routes to one/more `BaseInspectorObjectView<TObject>` | `Inspector/CLAUDE.md` |
| `Inspector/Contextual/` | modal pickers: `SearchPickerView` (every resource pick), `ThemeRefSelectorView`, | `Inspector/CLAUDE.md` |
| `InspectorKey/` | right-panel "Keyframe" tab: `InspectorKeyView` routes through **three** dictionaries by three | `InspectorKey/CLAUDE.md` |
| `Timelines/` | `BaseTimelineView` (pan/zoom/scroll/click/pinch framework + a `TimelineSegmentTree` spatial | `Timelines/CLAUDE.md` |
| `Timelines/Drawers/` | `ITimelineDrawer` implementations (grid lines, frame labels, lane labels, clip/point items, the | `Timelines/Drawers/CLAUDE.md` |
| `Timelines/Utils/` | `ITimelineItemsSource`/`ITimelineLaneSource`/`ITimelineMarkerSource` (data contracts the | `Timelines/CLAUDE.md` |
| `Models/ShapeMeshGraph.cs` | the shape editor's whole working model, deliberately outside the canvas that draws it: points, | `Models/CLAUDE.md` |
| `Models/` | plain data types local to this assembly: `KeyId`/`KeyTrack` (keyframe identity - see | `Models/CLAUDE.md` |
| `Settings/` | `EditorSettings` (the big one - UI/timeline/keyframe-inspector/world/collider/ selector/gizmo | `Settings/CLAUDE.md` |
| `UI/` | `IValueField<T>` wrappers for the toolbar's drag-to-scrub frame/speed labels | `UI/CLAUDE.md` |
| `Utils/` | static helpers: `AngleUnits` (radians↔display-unit conversion, only at the UI boundary), | `Utils/CLAUDE.md` |
| `VideoExport/` | Export Video: ffmpeg probe, P/Invoke process launcher, fixed-step session, readback, offline audio mix | `VideoExport/CLAUDE.md` |
| `Agent/` | the editor's half of the AI bridge: `PlayheadScrubTracker`, `UserActivityMonitor` (is the author busy), `EditorAgentSession` (revision, session id, change log) | `Agent/CLAUDE.md` |
| `Tests/` | `Services.GameEditor.Tests.asmdef`, `Shared.Tests`-style EditMode tests for this assembly's | `Tests/CLAUDE.md` |

## Conventions that bind the whole assembly

Folder-local conventions moved to the folder they govern - the inspector's routing and multi-edit
rules to `InspectorKey/`, the playhead and drawer rules to `Timelines/`, the hierarchy's rebuild and
row-sizing rules to `ViewsUnmanaged/`. What is left here applies everywhere in this assembly.

- **`OperationPool.Get<TOp>()` + `Init(...)` + `LevelEditor.Execute(op, gameData)`** is the only way
  UI code should mutate level data - never mutate `GameData.Level`/`LevelState` fields directly.
  `EditorExtensions.Execute/Undo/Redo` are the `GameData`-shaped overloads used everywhere in this
  folder instead of the raw `LevelEditor` signature.

- **`AsyncRunner<TEvent>`** (`BH.Shared.Async`) wraps every debounced text/number field commit
  (`InspectorRectView`'s name/frame fields, `LevelMetadataView`, `BaseLevelResourceView`'s Add
  button) - always read the *field's own current `.value`*, not the event's payload, since UI
  Toolkit's `ChangeEvent<T>` is pooled and reset by the time a debounced callback runs.
  `GameEditorSettings.Interface.DirtyFieldDelay` is the shared delay.

- **`UIFocusUtils.IsEditingText(root)`** (now `BH.Services.Shared.Utils`) must guard any polled
  shortcut handler (Delete, Space, digits 1-7, ...) that isn't itself routed through UI Toolkit
  focus, or it fires while the author is typing in an unrelated text field. The `Cancel` action is
  the one exception, and only because `KeybindingsService.SubscribeCancel` now carries the guard
  itself - Escape gives a focused text field up first and closes on the second press.

- **Per-instance override status is read, never written, from UI code.** Views ask
  `GameEditor`'s `ModificationRecorder.TryFind(scope, objectId, field, ...)` whether a field/track
  currently carries an override (`OverrideToggle`, `LocalTimelineView`'s per-track marker via
  `KeyTrackModificationFields`), and revert through `OpLevelObjectRemoveModifications`/
  `ClearModifications`. Overrides are *created* only as a side effect of a normal field edit, by the
  operation's own `ModificationField` - never by UI code writing `placement.Modifications` directly.

- **Placing a prefab and adding one are two different gestures, and both exist.** `Add Prefab`
  (toolbar `+`, the timeline's own add menu, `cmd_editor_add-prefab`) creates an EMPTY placement and
  leaves the template to the Inspector. `Place Prefab…` (`cmd_editor_place-prefab`, and the
  viewport context menu's own row, which REPLACED `Create Prefab Here`) asks for the template first
  and creates the placement already pointing at it - which is what a device-library prefab needs,
  since its template is not in the level until the pick imports it. Picking **None** in that picker
  produces exactly what Add Prefab produces, which is why replacing the viewport row lost nothing.
  It is ONE undo step covering up to three writes (the resource, the placement, the materialized
  subtree), and that is only possible because the seed lives on `OpLevelCreatePrefabObject` itself:
  a placement's `ObjectId` is minted inside its own `Redo`, so `OpLevelObjectPrefabId` cannot be
  `Init`ed for it beforehand and no `GroupBuilder` can compose the two.

- **Packing a selection into a template is the third gesture, and `Flatten Prefab`'s inverse.**
  `Create Prefab From Selection` (`cmd_editor_pack-prefab`, Ctrl+G, the hierarchy row menu and the
  viewport menu's selection block - the inspector's own button is GONE, it sat between the object's
  name and its span and was the one row there that is not a property of the object) moves the
  selected objects into a new `Prefab` resource and leaves one placement standing where they were, in one undo step - the
  level looks and plays identically afterwards. `PrefabPackService` is the only thing that answers
  what may be packed, on all four surfaces, and unlike its flatten counterpart it asks for no
  confirmation: a pack says what it did, a flatten does not.
  **The placement carries no name and no transform of its own**: a template owns its root
  (`Prefab.Root`), the placement IS that root's materialization, and `PrefabRootUtils.ApplyRoot`
  writes the template-owned half onto it at materialize time. **Packing a single plain `RectObject`
  makes that node the template's ROOT** - under its own name and with its own keys, rather than one
  level inside an empty placement, which was the known rough edge. Two roots or any other object
  type gets a fresh root beside it instead. `Docs/Issues/PREFAB_ROOT_HISTORY.md` is the record. Why it is one operation
  (`OpLevelObjectPrefabPack`) rather than a `GroupBuilder` over the three that already exist is in
  `Assets/Code/GameEditor/Operations/CLAUDE.md`.

- **Creating an object is ONE toolbar button, not six.** `add-shape`/`add-effect`/`add-text`/
  `add-rect`/`add-prefab`/`add-audio` were six copies of the same Plus icon with a different corner
  glyph - six slots spent saying "create" once, plus a legend to learn. `add-object` opens the shared
  context menu instead (`EditorView.OnAddObject`), anchored under the button so it drops like a
  dropdown, and its rows are `EditorContextMenuItems.OfCommand` over the six `EditorCommandIds.AddXxx` that
  the palette and the shortcuts already run - so nothing here can name an action differently from the
  rest of the editor. Audio sits behind a separator: it is the one row that adds a TRACK rather than
  an object.

- **EVERY write in this assembly takes the busy slot, whether or not it goes through
  `EditorService`.** The service's own entry points always did; what did not were the paths a view
  does its own file IO from - `ShareView`'s archive export, `BaseLevelResourceView`'s
  reimport, the four `Level*View` exports into the device library, and `LevelMetadataView`'s logo
  pair. Each was a double-click away from two concurrent writes to one path, and the library exports
  additionally passed their own "does this file exist yet" check twice, filing the entry in the
  library list two times over. A row button inside a `ListView` is pooled and rebound, so for those
  the slot is the WHOLE guard - there is no fixed button for a `BusyButtonView` to grey.

- **A button wired to an `AsyncRunner` checks `IsBusy` in front of it too.** `CallAsync` cancels the
  run in flight BEFORE it invokes the body, so a gate sitting only inside the body lets a second
  press abandon a write already running and then refuse to replace it - strictly worse than refusing
  the press outright, and for the archive export it left a `.tar.gz` truncated by the `FileMode
  .Create` that had already opened it. `LevelDangerousView.DeleteLevel` is the shape.

- **A write that greys a button gets its availability THROUGH `BusyButtonView`, never beside it.**
  That wrapper takes an optional `available` predicate and exposes `Refresh()` for when the answer
  changes (`ShareView`'s run button, whose predicate is the destination's own check;
  `EditorCreateLevelView`'s Create). A screen calling
  `SetEnabled` itself alongside one is the bug that shape exists to remove: the two writers overwrote
  each other, so a panel refreshed mid-save re-enabled a greyed button and the release at the end of
  a write enabled one that was never usable on this platform. The level browser has no button at all -
  a level is opened by choosing a row - so `EditorLevelsView` disables the whole `ListView` instead.

- **The `multi-select-status` toolbar button is one instance of ONE control, not a status line of its
  own** - label, checked state and action all come from `Services/SelectionSummaryService`, exactly as
  they do for the same control inside every context menu (see "Input ownership and the context menu").
  `Select (N)` / `No Selection`, `:checked` only while `IsMultiSelectNow`, always enabled. It is
  polled from `EditorView.Tick` as well as pushed from the selection/mode events, since the checked
  state follows Ctrl rather than the mode, and rewritten only when the answer actually changed (a
  per-frame text write is UI Toolkit layout plus text shaping - the same cost the timeline drawers
  guard against).

## Input ownership is an assembly-wide invariant

The body is in `Utils/CLAUDE.md` (`EditorInputRoles`, `EditorContextMenuItems`), but the rule binds
every view in this folder, so it is stated here too: **a surface declares its input role once, and
the viewport is an ALLOW-LIST rather than a deny-list.** `ContextMenuView` itself is not in this
assembly at all - it lives in `Services/Shared` and is registered by `RootScope`.

## Files that punch above their size (read before extending)

- `Services/SelectionService.cs` - selection stack-cycling on repeated clicks (`SelectionData`),
  the `ReaffirmSelection` focus-stealing workaround (replayed on its own visual-only `OnReaffirm`
  channel, never on `OnAdd`).
- `Services/EditorPanelsService.cs` - panel/tab/settings-screen state machine + loop-range
  computation; large but single-purpose.
- `InspectorKey/InspectorKeyView.cs` + `InspectorKey/Tracks/InspectorKeyValueTrackView.cs` - the
  keyframe inspector's routing/generic-track-base pair; read both together.
- `Timelines/BaseTimelineView.cs` - pan/zoom/pinch/click/scroll input handling and the layered
  z-order trick (`CreateContentLayer`/`CreateHorizontalLayer`/`CreateVerticalLayer`) every drawer
  depends on. It used to also clear `UsageHints.GroupTransform` off its three ScrollViews, without
  which the timelines drew nothing at all: UI Toolkit's stencil clipping did not work while URP drew
  the overlay UI. Those calls are gone with the real fix - the UI now renders into its own texture
  (`Services.Root`'s `OverlayUIPanelService` + `Shared`'s `OverlayUICompositeFeature`). If a timeline
  ever draws nothing again, those two are the first thing to check, not this file.
- `Timelines/Drawers/TimelineItemsDrawer.cs` - clip/point rendering (points at a pinned pixel width,
  see `PointWidthPx`), click resolution via a point-query against the same spatial tree, and the
  drag-to-move gesture (threshold, cosmetic live-preview, commit as `ItemsDragged`).
- `Timelines/LevelTimelineView.cs` / `LocalTimelineView.cs` - how real level data feeds the
  generic timeline framework (`RebuildFromLevelState`/`RebuildTracks`, full-rebuild-not-diff policy
  on every `LevelEditor.AnyApplied`). **A hidden timeline defers that rebuild**: the subscription goes
  through `BaseTimelineView.RebuildOrDefer`, which only records the debt while the view is not
  displayed, and `PollVisibility` repays it (`EnsureDataFresh`) before anything is revealed or drawn.
  A member an OUTSIDE caller can reach while the view is hidden (`TryGetNeighborKey`/`TryFocusKey`)
  starts with `EnsureDataFresh`. Inspectors and level panels do the same through
  `Utils/HiddenRefreshGate` (`BaseInspectorObjectView.RefreshOnEveryEdit` for the object
  inspectors). A VISIBLE surface still rebuilds synchronously - deferring it would reorder it
  against the other listeners of the same dispatch.
- `ViewsUnmanaged/Resources/BaseLevelResourceView.cs` - the shared add/remove/reimport/preview
  wiring every resource tab (`LevelTexturesView`/`LevelFontsView`/`LevelAudiosView`) extends;
  read this before adding a new resource category.
- `ViewsUnmanaged/EditorInputCameraView.cs` - multi-pointer pan/pinch-zoom input state machine
  (mobile + desktop unified). **On a mouse the left button is the primary one and does all three**:
  drags gizmo handles, pans when dragged, selects when clicked (within `ClickTolerance`); the middle one
  also pans. The right button has **none of those three roles** - it belongs to the preview avatar
  when one exists (`KeyboardMouse` Absolute mode holds a button to follow the cursor and reads the
  mouse straight off the Input System, so it cannot be routed through this view), pointed there by
  `EditorAvatarService`/`ControlService.OverrideHoldButton` for as long as this screen is up, and to
  the **context menu** when one does not (`EditorInputRoles.ResolveSecondaryPress`, watched through a
  `SecondaryPressGesture` rather than folded into the pointer state machine - a press with no role
  must never become an `Entry`). **A finger
  has no second button to move steering onto, so it takes turns with the avatar instead**: while the
  preview player exists AND the author steers it, every touch loses all three roles
  (`SetAvatarOwnsTouch`, pushed by `EditorAvatarService.RefreshTouchOwnership` on avatar
  create/destroy and on a settings change) and the viewport goes deaf - no pan, no pinch (the
  second finger never becomes an entry either), no tap-to-select, no gizmo drag. A bot-driven
  preview (`GameEditor.Player.BotControl`) reads no touch, so it leaves the viewport alone. A pen sides with the
  mouse, not the finger. The whole table is `Utils/EditorInputRoles` (pure, so it is testable at
  all - a `PointerDownEvent` cannot be constructed in EditMode), and the split is
  `Entry.Pans`/`Entry.Interacts`/`Entry.Selects`, assigned once on pointer-down; a press with none of
  the three is dropped before it ever becomes an entry, since every mouse button shares one `pointerId`
  and an entry made for the steering button would block the next real press. Taking ownership mid-drag
  **ends** the running touches (up event first, so `GizmosInputService` commits normally) rather than
  dropping them.
- `InspectorEffect/Groups/InspectorEffectColorView.cs` - swaps visible fields by `EffectColorType`,
  opens the shared `GradientEditorView` modal, and is reused in "draft" mode by `EffectEditorView` -
  read before adding a new `EffectColorType` variant.
- `Services/PrefabModeService.cs` - the entire Prefab Mode enter/exit mechanism in ~100 lines; read
  `Docs/Editor/PREFAB_MODE.md` (why it repoints `GameData` scope pointers instead of building a
  synthetic `Level`/undo stack) before touching Prefab editing flow.
- `Services/GizmosInputService.cs` - by far the largest service here: hit-test, per-mode drag state
  machine, the "write live values straight into the native keyframe slot, commit an operation only
  on release" trick, and per-track keyframe-add-on-first-drag. Read it with `GizmosOverlayService.cs`
  (handle reconciliation + per-piece layer allocation) and `Utils/GizmosMath.cs` as one unit.

## Where the rest went

| Subject | File |
|---|---|
| the four viewport overlays and the gizmos, as one set | `Docs/Editor/VIEWPORT_OVERLAYS.md` |
| generators - read before adding one | `Docs/Editor/GENERATORS.md` |
| arrow-key navigation across the hierarchy and five timelines | `Docs/Editor/ARROW_NAVIGATION.md` |
| the beat grid's authoring loop | `Timelines/CLAUDE.md` |
| search, both surfaces | `Services/Search/CLAUDE.md` |
| the operation history tree | `Docs/Architecture/OPERATION_GRAPH.md` |
| the editing domain itself (operations, undo/redo, Prefab Mode) | `Assets/Code/GameEditor/CLAUDE.md` |
| which panel is open and who arbitrates | `Docs/Editor/PANELS.md` |
| what counts as unsaved, and when the game writes unasked | `Docs/Editor/SAVING_AND_DIRTY_STATE.md` |
| copy/paste, and editing many objects with one gesture | `Docs/Editor/CLIPBOARD_AND_MULTISELECT.md` |
| Prefab Mode and flattening, from the editor's side | `Docs/Editor/PREFAB_MODE.md` |
