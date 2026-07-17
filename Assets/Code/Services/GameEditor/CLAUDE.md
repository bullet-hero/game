# CLAUDE.md — Assets/Code/Services/GameEditor

This file is scoped to `Services.GameEditor` (asmdef), the VContainer scope + UI Toolkit screens
for the **in-game level editor** (not a Unity Editor extension — see root CLAUDE.md's "In-game
level editor vs. Unity Editor"). It depends on `Core`, `GameEditor` (the editing-domain asmdef at
`Assets/Code/GameEditor` — operation/undo-redo pattern), `GamePlayer` (simulation/rendering),
`Services.Shared`, `Services.Root`, `Shared`.

Read root `CLAUDE.md` first for project-wide rules (only `.cs`/`.md` edits, no `.asmdef` creation,
English-only comments, UIToolkit `.uxml` yes/`.uss` no, empty keyframe collections are valid data,
etc.) — this file only adds folder-local context.

## Composition root

- `EditorScope.cs` — the `RootChildLifetimeScope` for this screen. Registers every singleton
  service/view in this folder via `builder.Register<T>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf()`.
  `ConfigureUI` wires every UI Toolkit view to its root element name via
  `RegisterView`/`RegisterViewUnmanaged` (SimpleUITK) — the string given there is the ground truth
  for which `.uxml` element a view binds to; check it before guessing at UXML element names.
- `EditorEntryPoint.cs` — `IAsyncStartable`, just shows `EditorView` + `EditorSettingsView` on scope start.

## Layer map (folders)

- **Services/** — DI singletons with editor-domain logic (selection, camera input, resource
  add/remove, panel/tab UI state, marching-ants overlay pool, delete routing). No UXML binding of
  their own — consumed by Views.
- **Views/** — top-level `ViewParent`/`View` screens registered via `RegisterView` (managed —
  visibility lifecycle owned by `ViewManager`/parent `AddChild`). `EditorView` is the main HUD;
  `EditorSettingsView`/`LevelSettingsView` are full-screen overlays (level browser, level
  metadata/resources).
- **ViewsUnmanaged/** — sub-panels registered via `RegisterViewUnmanaged` (visibility driven by
  their own parent, e.g. a `TabView` or a modal open/close call) — hierarchy view, camera input,
  log/notifications, level create/open, level metadata/resources tabs.
- **ViewsUnmanaged/Resources/** — the "Level Settings" resource-management tabs (textures, fonts,
  audios, colliders) plus the shared canvases (`ColliderPreviewCanvas`, `CompositeColliderCanvas`,
  `EasePreviewCanvas`) that draw directly via `Painter2D`/`generateVisualContent`.
- **Inspector/** — right-panel "Object" tab: `InspectorView` routes to one/more
  `BaseInspectorObjectView<TObject>` leaves by `ObjectType` (every object type binds
  `InspectorRectView` as its base fields; Texture/Effect/Text objects additionally bind their own
  type-specific leaf).
- **Inspector/Contextual/** — modal pickers (`ParentSelectorView`, `TextureSelectorView`,
  `ColliderSelectorView`, `EaseSelectorView`) — all follow the same `Open(current, onPicked)` /
  grid-of-cells / `Pick()` pattern.
- **InspectorKey/** — right-panel "Keyframe" tab: `InspectorKeyView` routes to exactly one of 10
  `IInspectorKeyTrackView` leaves (`InspectorKey/Tracks/*`) matching the selected `KeyId.Track`.
- **Timelines/** — `BaseTimelineView` (pan/zoom/scroll/click/pinch framework + a
  `TimelineSegmentTree` spatial index) plus its two concrete users, `GlobalTimelineView` (one clip
  per object, lane = `Layer`) and `LocalTimelineView` (one point per keyframe of the selected
  object, lane = `KeyTrack`).
- **Timelines/Drawers/** — `ITimelineDrawer` implementations (grid lines, frame labels, lane
  labels, clip/point items, the playhead arrow), each independently pooled/virtualized.
- **Timelines/Utils/** — `ITimelineItemsSource`/`ITimelineLaneSource` (data contracts the two
  concrete timelines implement), `TimelineBindings<T>` (int id ↔ domain object), `TimelineRulerMath`
  (shared step/range math so grid lines and frame labels always agree).
- **Models/** — plain data types local to this assembly: `KeyId`/`KeyTrack` (keyframe identity —
  see InspectorKey), `SelectionData` (raycast-stack cycling for click-to-select), `LineChildrenData`/
  `MarchingLineChildrenHandle` (marching-ants overlay geometry handles).
- **Settings/** — `EditorSettings` (the big one — UI/timeline/keyframe-inspector/world/collider/
  selector tuning, almost everything else in this folder reads from it) and
  `CameraDragViewportSettings` (pan/zoom input tuning for `EditorInputCameraView`).
- **UI/** — `IValueField<T>` wrappers for the toolbar's drag-to-scrub frame/speed labels
  (`FrameLabelField`, `SpeedLabelField`).
- **Utils/** — static helpers: `AngleUnits` (radians↔display-unit conversion, only at the UI
  boundary), `ColliderPreviewUtils` (resolve a `ColliderId` to triangles for preview),
  `EditorExtensions` (`LevelEditor.Execute/Undo/Redo` overloads taking `GameData` directly),
  `KeyOperationTypes` (`KeyTrack` → structural `OpKeyXxx` `Type`, for `OperationPool.Get(Type)`),
  `UIFocusUtils` (guards raw InputSystem shortcuts like Delete/Space from firing while a text field
  has focus).
- **Tests/** — `Shared.Tests`-style EditMode tests for this assembly's plain data types (currently
  just `KeyIdTests`). Per root CLAUDE.md's Testing section, new tests for this folder's
  non-Unity-touching types (Models, Utils) go here even if no `.asmdef` exists yet — ask the author
  to add `GameEditor.Tests.asmdef`.

## Central services (read these first when touching selection/editing flow)

- `SelectionService` — the single source of truth for "which objects are selected"
  (`NativeHashSet<ObjectId>`), driven by raw-world-space clicks (`Process`, cycling through
  overlapping hits via `SelectionData`) or programmatically (`Select`/`Deselect`/`SelectAll`).
  `OnAdd`/`OnRemove` (UniRx `Subject`s) are what every other selection-reactive piece
  (`InspectorView`, `GlobalTimelineView`, `FrameHierarchyView`, `InframeSelectionService`, ...)
  subscribes to. `ReaffirmSelection()` re-emits `OnAdd` for the existing selection without changing
  it — needed because some listeners drive visuals off literal UI Toolkit panel focus, which
  unrelated UI interactions can silently steal.
- `KeySelectionService` — same shape as `SelectionService` but for individual keyframes (`KeyId`),
  narrower in scope (mediates `LocalTimelineView` ↔ `InspectorKeyView` only). Object selection and
  key selection are mutually exclusive by design — selecting one clears the other's event-domain
  keys / clears object selection respectively.
- `EditorService` — level lifecycle: `LoadLevelAsync`/`CreateLevelAsync`/`Save`/`Delete`, plus
  wiring `OperationBuffer`'s undo/redo events to force a player resimulate.
- `EditorPanelsService` — single source of truth for left/right/bottom panel open state + which tab
  each is on + whether the two full-screen settings screens are up; also computes `PlayData`'s
  loop range (local-object loop vs. whole-level loop) every tick.
- `DeleteSelectionService` — routes the global Delete keybinding: selected keyframes take priority
  over the selected object(s) that own them.
- `LevelResourcesService` / `LevelCollidersService` — add/remove/reimport a single custom
  texture/font/audio/collider on the currently open level, keeping `GameData.Level.Resources` (the
  persisted model) and `RegistryManager` (in-memory registries) in sync, routed through
  `OperationPool`/`LevelEditor.Execute` for undo/redo.
- `MarchingLinesPool` — shared "marching ants" dashed-line renderer both `InframeSelectionService`
  (object selection outline) and `InframeCameraRectService` (camera bounds overlay) build their
  overlays out of; owns the actual inframe render objects, callers only hold
  `MarchingLineChildrenHandle`s.

## Conventions specific to this folder

- **Bind/Unbind pattern**: any view that shows "whatever is currently selected" (`InspectorRectView`
  and siblings via `BaseInspectorObjectView<T>`, `InspectorKeyView`'s track leaves via
  `IInspectorKeyTrackView`) exposes `Bind(obj)`/`Unbind()`, guarded by an `IsBind` check, and is
  driven by `SelectionService.OnAdd/OnRemove` or `KeySelectionService.OnAdd/OnRemove` from the
  parent view — never by directly polling selection state.
- **Contextual pickers** (`Inspector/Contextual/*`) all share one shape: `Open(current, Action<T>
  onPicked)` populates a grid/list and shows the view; `Pick(value)` hides first, then invokes the
  callback once; Cancel/Close just hide with no callback. Copy this shape for any new picker.
- **`OperationPool.Get<TOp>()` + `Init(...)` + `LevelEditor.Execute(op, gameData)`** is the only way
  UI code should mutate level data — never mutate `GameData.Level`/`LevelState` fields directly.
  `EditorExtensions.Execute/Undo/Redo` are the `GameData`-shaped overloads used everywhere in this
  folder instead of the raw `LevelEditor` signature.
- **`AsyncRunner<TEvent>`** (`BH.Shared.Async`) wraps every debounced text/number field commit
  (`InspectorRectView`'s name/frame fields, `LevelMetadataView`, `BaseLevelResourceView`'s Add
  button) — always read the *field's own current `.value`*, not the event's payload, since UI
  Toolkit's `ChangeEvent<T>` is pooled and reset by the time a debounced callback runs.
  `EditorSettings.DirtyFieldDelay` is the shared delay.
- **`UIFocusUtils.IsEditingText(root)`** must guard any raw InputSystem keybinding handler (Delete,
  Space, ...) that isn't itself routed through UI Toolkit focus, or it fires while the author is
  typing in an unrelated text field.
- **Timeline drawers** never touch `VisualElement.style.left/top` for per-frame movement — always
  `style.translate` (transform-only, doesn't invalidate layout). Width/height changes are gated
  behind an explicit "did scale/data actually change" check for the same reason (see any
  `Drawers/*.cs` `Draw()` method for the pattern: pool `Rent`/`Release` by a `_needed` vs `_active`
  diff, then position every needed element every `Draw`).
- **Generic keyframe value tracks** (Position/Rotation/Scale/Size/Anchors/Pivot/FontSize) all
  subclass `InspectorKeyValueTrackView<TValue, TKeyframe, TValueViewImpl>` — only implement
  `GetKeyframes`/`ExtractValue`/`BuildKeyframe`. Color and UV are hand-rolled
  (`InspectorKeyColorView`, `InspectorKeyUVView`) because their payload shape isn't a single
  polymorphic value.
- **Rotation is stored/processed in radians everywhere except the UI boundary** — only
  `InspectorKeyRotationView` (via `Utils/AngleUnits`) converts to/from `EditorSettings.RotationDisplayUnit`.
- Selection border/camera-bounds overlays (`InframeSelectionService`, `InframeCameraRectService`)
  subclass `BaseInframeService` (`Services.Root.Utils`) and read `defaults.xxx` as the fallback for
  zero-keyframe slices — see root CLAUDE.md's note on empty keyframe collections being valid data.

## Files that punch above their size (read before extending)

- `Services/SelectionService.cs` — selection stack-cycling on repeated clicks (`SelectionData`),
  the `ReaffirmSelection` focus-stealing workaround.
- `Services/EditorPanelsService.cs` — panel/tab/settings-screen state machine + loop-range
  computation; large but single-purpose.
- `InspectorKey/InspectorKeyView.cs` + `InspectorKey/Tracks/InspectorKeyValueTrackView.cs` — the
  keyframe inspector's routing/generic-track-base pair; read both together.
- `Timelines/BaseTimelineView.cs` — pan/zoom/pinch/click/scroll input handling and the layered
  z-order trick (`CreateContentLayer`/`CreateHorizontalLayer`/`CreateVerticalLayer`) every drawer
  depends on.
- `Timelines/Drawers/TimelineItemsDrawer.cs` — clip/point rendering, click resolution via
  point-query against the same spatial tree, and the drag-to-move gesture (threshold, cosmetic
  live-preview, commit as `ItemsDragged`).
- `Timelines/GlobalTimelineView.cs` / `LocalTimelineView.cs` — how real level data feeds the
  generic timeline framework (`RebuildFromLevelState`/`RebuildTracks`, full-rebuild-not-diff policy
  on every `LevelEditor.AnyApplied`).
- `ViewsUnmanaged/Resources/BaseLevelResourceView.cs` — the shared add/remove/reimport/preview
  wiring every resource tab (`LevelTexturesView`/`LevelFontsView`/`LevelAudiosView`) extends;
  read this before adding a new resource category.
- `ViewsUnmanaged/EditorInputCameraView.cs` — multi-pointer pan/pinch-zoom input state machine
  (mobile + desktop unified).
