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

- `EditorScope.cs` — top-level file of this folder (`Assets/Code/Services/GameEditor/EditorScope.cs`,
  not under `Services/` despite that also being a subfolder name here) — the `RootChildLifetimeScope`
  for this screen. Registers every singleton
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
  log/notifications, level create/open, level metadata/resources tabs, `LevelDangerousView`
  ("dangerous actions" panel, e.g. level delete).
- **ViewsUnmanaged/Resources/** — the "Level Settings" resource-management tabs. Beyond the
  originally-documented textures/fonts/audios/colliders, this now also covers **Effects, Prefabs,
  and Themes** as first-class resource categories, each with the same
  library-browser-+-in-level-list pattern, and Effects/Themes/Colliders additionally get a dedicated
  editor-with-canvas: `LevelEffectsView`/`EffectEditorView`/`EffectLibraryBrowserView`,
  `LevelThemesView`/`ThemeEditorView`/`ThemeLibraryBrowserView`, `LevelPrefabsView`/
  `PrefabLibraryBrowserView` (no editor view — a Prefab's content is edited through Prefab Mode
  itself, not a resource-tab editor), `CompositeColliderEditorView`/`ColliderLibraryBrowserView`.
  Plus the shared canvases: `ColliderPreviewCanvas`, `CompositeColliderCanvas`, `EasePreviewCanvas`,
  and two newer ones, `CurveEditCanvas`/`GradientEditCanvas` (backing `Inspector/Contextual/
  CurveEditorView`/`GradientEditorView`) — all draw directly via `Painter2D`/`generateVisualContent`.
- **InspectorEffect/** — a third right-panel tab-root, alongside `Inspector/`/`InspectorKey/`, not
  mentioned by the older two-tab framing below. `InspectorEffectView` (registered
  `RegisterViewUnmanaged<InspectorEffectView>(root, "inspector-effect-tab")`) binds directly off
  `SelectionService` (not routed through `InspectorView`), only when the selection resolves to an
  `EffectObject`. Unlike `InspectorKeyView`'s exactly-one-active-track routing, every group here is
  simultaneously visible as its own `Foldout`: `InspectorEffect/Groups/InspectorEffectConfigView`/
  `CoreView`/`ForcesView`/`ShapeView`/`AngleView`/`ScaleView`/`ColorView` (one per `EffectData` field
  group). `InspectorEffectColorView` swaps visible fields by `EffectColorType` dropdown, opens the
  shared modal `GradientEditorView` for gradient types, and is reused by `EffectEditorView`
  (`ViewsUnmanaged/Resources/`) in a "draft" mode via an extra `EffectData draft` param to `Bind`.
- **InspectorAudio/** — same shape as `InspectorEffect/`, for `AudioEffects` on a `LevelTrack`:
  `InspectorAudioView` (tab root, `inspector-audio-tab`) + `InspectorAudioEffectGroupView` (generic
  per-effect-type row) + `InspectorAudio/Groups/*` (11 files: Chorus/Compressor/Distortion/Echo/
  Flange/Highpass/Lowpass/Normalize/ParamEQ/PitchShifter/Reverb).
- **Inspector/** — right-panel "Object" tab: `InspectorView` routes to one/more
  `BaseInspectorObjectView<TObject>` leaves by `ObjectType` (every object type binds
  `InspectorRectView` as its base fields; Texture/Effect/Text/**Prefab** objects additionally bind
  their own type-specific leaf — `InspectorPrefabView` is a placed `PrefabObject`'s leaf: an
  id-reference button to pick which `Prefab` template it points at, a read-only inner→materialized
  `ObjectId` list, and "Edit Prefab"/"Save & Close Prefab" buttons calling
  `PrefabModeService.EnterPrefabMode`/`ExitPrefabMode`). Also `InspectorObjectEffectView` (a
  duplicate quick-params box for `EffectObject`, linked to/from `InspectorEffectView`'s "To Object"
  button) and `TextAlignmentGridWrapper` (Text object's 3x3 alignment picker, manually-`new`'d like
  `Services.Shared`'s `ButtonMaskGroupWrapper`/`ToggleImageButtonWrapper`).
- **Inspector/Contextual/** — modal pickers, 13 files total. All originally-documented ones
  (`ParentSelectorView`, `TextureSelectorView`, `ColliderSelectorView`, `EaseSelectorView`) plus
  `AudioSelectorView`, `EffectSelectorView`, `FontSelectorView`, `PrefabSelectorView`,
  `ThemeSelectorView`, `ThemeRefSelectorView` still follow the `Open(current, onPicked)` /
  grid-of-cells / `Pick()` pattern — `ThemeRefSelectorView` implements `GameEditor`'s
  `IThemeRefPicker` (`Open(globalFrame, currentIndex, onPicked)`), see "ThemeRef picking" below.
  Three **break** that convention, don't copy their shape for a new "pick once" selector:
  `CurveEditorView`/`GradientEditorView` (`Open(...)` returns an `IObservable<T>` that live-emits on
  every drag/edit, not a single commit) and `StringLocalizedEditorView` (live-applies per-entry
  edits, per its own doc comment).
- **InspectorKey/** — right-panel "Keyframe" tab: `InspectorKeyView` routes through **three**
  dictionaries by three interfaces, not "one of 10 leaves" — see the InspectorKey/ note below.
- **Timelines/** — `BaseTimelineView` (pan/zoom/scroll/click/pinch framework + a
  `TimelineSegmentTree` spatial index) plus **five** concrete users (not two): `LevelTimelineView`
  (one clip per object, lane = `Layer`), `LocalTimelineView` (one point per keyframe of the selected
  object, lane = `KeyTrack`), `AudioTimelineView` (`LevelTrack` clips, draws waveforms),
  `EventsTimelineView` (level-global event keyframes — Camera/PostProcessing/Player/`GameEvents`),
  `PrefabTimelineView` (Prefab Mode's own timeline - a self-contained data editor over the active
  template's own `Objects`, bounded by the template's own authored `Prefab.FrameLength` rather than
  any specific placement's `StartFrame`/`EndFrame`, with no shared selection or live-preview tie to
  the rest of the editor - see that type's own header comment).
- **Timelines/Drawers/** — `ITimelineDrawer` implementations (grid lines, frame labels, lane
  labels, clip/point items, the playhead arrow), each independently pooled/virtualized.
- **Timelines/Utils/** — `ITimelineItemsSource`/`ITimelineLaneSource` (data contracts the concrete
  timelines implement), `TimelineBindings<T>` (int id ↔ domain object), `TimelineRulerMath`
  (shared step/range math so grid lines and frame labels always agree), `AudioWaveformCache`/
  `AudioWaveformElement` (downsampled bipolar waveform peaks + `Painter2D` rendering, used by
  `AudioTimelineView`), `ITimelineKeyNavigation` (shared by `LocalTimelineView`/`EventsTimelineView`
  so `InspectorKeyView`'s prev/next buttons work uniformly across both).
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
  `EditorExtensions` (`LevelEditor.Execute/Undo/Redo` overloads taking `GameData` directly, and the
  entry point that pins `TargetScope`/`TargetCounter` on an operation before its first `Execute` —
  see `GameEditor`'s CLAUDE.md "Prefab Mode / `TargetScope`" section), `KeyOperationTypes` (`KeyTrack`
  → structural `OpKeyXxx` `Type`, for the 10 object value tracks), `AudioKeyOperationTypes` (same,
  for the 2 audio tracks), `LevelKeyOperationTypes`/`LevelKeyValueOperationTypes` (same, for the 25
  level-global event tracks — structural vs. in-place-value-edit respectively), `ThemeDisplayUtils`
  (`Exists(gameData, themeId)` checked against the runtime `GameData.LevelState.Themes.Matrices`;
  `TryGetName(...)` is a separate best-effort lookup against game-defined/user-defined resources — a
  theme can `Exist` without a resolvable name; a past bug gated existence on the name lookup, making
  every game-defined theme read as "not found" — don't reintroduce that coupling), `UIFocusUtils`
  (guards raw InputSystem shortcuts like Delete/Space from firing while a text field has focus).
- **Tests/** — `Services.GameEditor.Tests.asmdef`, `Shared.Tests`-style EditMode tests for this
  assembly's plain data types (currently just `KeyIdTests`). Per root CLAUDE.md's Testing section,
  non-Unity-touching types (Models, Utils) are the highest-value target here.

## Central services (read these first when touching selection/editing flow)

- `SelectionService` — the single source of truth for "which objects are selected"
  (`NativeHashSet<ObjectId>`), driven by raw-world-space clicks (`Process`, cycling through
  overlapping hits via `SelectionData`) or programmatically (`Select`/`Deselect`/`SelectAll`).
  `OnAdd`/`OnRemove` (UniRx `Subject`s) are what every other selection-reactive piece
  (`InspectorView`, `LevelTimelineView`, `FrameHierarchyView`, `InframeSelectionService`, ...)
  subscribes to. `ReaffirmSelection()` re-emits `OnAdd` for the existing selection without changing
  it — needed because some listeners drive visuals off literal UI Toolkit panel focus, which
  unrelated UI interactions can silently steal.
- `KeySelectionService` — same shape as `SelectionService` but for individual keyframes (`KeyId`),
  narrower in scope (mediates `LocalTimelineView` ↔ `InspectorKeyView` only). Object selection and
  key selection are mutually exclusive by design — selecting one clears the other's event-domain
  keys / clears object selection respectively.
- `EditorService` — level lifecycle: `LoadLevelAsync`/`CreateLevelAsync`/`Save`/`Delete`, plus
  wiring `OperationBuffer`'s undo/redo events to force a player resimulate. `Save` is also the only
  place the level's advisory per-frame capacity hint is recomputed (`LevelCapacityUtils
  .GetPeakUsage` → `Level.Settings.Capacity`), and `Initialize` flips
  `LevelPlayer.RoutineCapacityGrowth` on for the editor's lifetime (objects are created live here, so
  outgrowing the per-frame buffers is routine rather than an emergency) — same reset-on-Dispose shape
  as `EditorAudioMuteService`/`EditorPostProcessingService`. See `GamePlayer`'s CLAUDE.md
  "Frame capacities".
- `EditorPanelsService` — single source of truth for left/right/bottom panel open state + which tab
  each is on + whether the two full-screen settings screens are up; also computes `PlayData`'s
  loop range (local-object loop vs. whole-level loop) every tick.
- `DeleteSelectionService` — routes the global Delete keybinding: selected keyframes take priority
  over the selected object(s) that own them.
- `PrefabModeService` — enters/exits **Prefab Mode**: editing a `Prefab` template's content through
  a specific placed `PrefabObject` instance. Doesn't build a synthetic `Level` or an isolated undo
  stack — it just repoints `GameData.ActiveObjectScope`/`ActivePrefabId` at the referenced `Prefab`
  (see `Services.Shared`'s `GameData` "Prefab Mode surface" and `GameEditor`'s "Prefab Mode /
  `TargetScope`" section), so every existing operation/view keeps working unmodified. Selection is
  cleared on both `EnterPrefabMode`/`ExitPrefabMode` rather than saved/restored. Nested Prefab Mode
  (editing a nested placement's own template while already inside another Prefab Mode session) isn't
  supported — `CanEnter` refuses to re-enter while already active rather than silently losing the
  outer context.
- `AudioSelectionService` — `SelectionService`'s analog scoped to `AudioId`, drives
  `AudioTimelineView`.
- `LevelThemesService`, `LevelEffectsService`, `LevelPrefabsService` — same shape as
  `LevelResourcesService`/`LevelCollidersService` below (add/remove/rename a resource, routed through
  `OperationPool`/`LevelEditor.Execute`), plus `AddFromLibrary`/`ExportToLibrary` bridging to the
  device-wide library services in `Services.Root` (`ThemeLibraryService`/`EffectLibraryService`/
  `PrefabLibraryService`). `LevelPrefabsService` differs from Theme/Effect/Collider: prefabs have no
  game-defined preset tier ("prefabs are always per-level authored data"), so `AddFromLibrary`/
  `ExportToLibrary` are its only bridge to reuse across levels.
- `EditorAudioMuteService`, `EditorPostProcessingService` — tiny editor-preview-toggle services (mute
  all audio / force post-processing off while editing); both reset their `LevelPlayer` flag to the
  "on" default in `Dispose` so leaving the editor never leaves gameplay silently muted/PP-disabled.
- `EditorAudioService` — dynamic `AudioSource` pool for previewing audio resources from editor UI,
  distinct from `GamePlayer`'s fixed-size gameplay `AudioProvider` pool.
- `EditorAvatarService`, `EditorCameraService` — the preview/test avatar and its camera used for
  in-editor playback; `EditorAvatarService` is this screen's `BaseAvatarService`
  (`Services.Root.Utils`) subclass, the sibling of `Services.Game`'s `GameAvatarService`.
- `FileSystemService` — native OS file-picker/reveal-in-explorer wrapper (desktop + Editor only,
  no-op on mobile/WebGL).
- `ObjectSearchService` — object search/lookup across the currently open level.
- `LevelResourcesService` / `LevelCollidersService` — add/remove/reimport a single custom
  texture/font/audio/collider on the currently open level, keeping `GameData.Level.Resources` (the
  persisted model) and `RegistryManager` (in-memory registries) in sync, routed through
  `OperationPool`/`LevelEditor.Execute` for undo/redo.
- `MarchingLinesPool` — shared "marching ants" dashed-line renderer both `InframeSelectionService`
  (object selection outline) and `InframeCameraRectService` (camera bounds overlay) build their
  overlays out of; owns the actual inframe render objects, callers only hold
  `MarchingLineChildrenHandle`s.

## Conventions specific to this folder

- **`InspectorKeyView` routes through three dictionaries, not "one of 10 leaves"**: it holds
  `Dictionary<KeyTrack, IInspectorKeyTrackView>` (exactly 10 entries — Position/Rotation/Scale/Size/
  AnchorMin/AnchorMax/Pivot/Color/UV/FontSize, the per-object value tracks; the "10" is correct only
  for this one dictionary), `Dictionary<KeyTrack, IInspectorAudioKeyTrackView>` (2 entries — Volume,
  StereoPan), and `Dictionary<KeyTrack, IInspectorEventKeyTrackView>` (25 entries — CameraPosition/
  Rotation/Zoom/Pivot/Shake, Marker, Checkpoint, ScreenLimit, Background, Theme, the 12
  `InspectorKey/Tracks/PostProcessing/*` tracks, and PlayerVisible/Control/Collision via the generic
  `InspectorEventKeyBoolTrackView`) — 37 leaves total. `OnKeyAdd` branches three ways on
  `key.IsEventKey`/`key.IsAudioKey`/else before picking a dictionary.
- **ThemeRef picking**: `Color3ValueView`/`Color4ValueView` and any `InspectorEventKeyXxxView`/track
  view that edits a themeable color take an injected `GameEditor.Composites.Values.IThemeRefPicker`.
  `EditorScope` registers the concrete implementation, `ThemeRefSelectorView`, via
  `RegisterViewUnmanaged<ThemeRefSelectorView>` — since that helper does `.AsSelf()
  .AsImplementedInterfaces()` (`Services.Shared`'s `ScopeExtensions`), one registration satisfies
  both the concrete-type injection (`InspectorKeyView`) and the `IThemeRefPicker` injection
  (`InspectorEffectColorView`, `Color4ValueView`, ...) — there is no separate bridge/static-lookup
  class. The older `Composites/Values/ThemeRefPickerBridge.cs` static bridge this replaced has been
  deleted; don't reintroduce one.
- **Bind/Unbind pattern**: any view that shows "whatever is currently selected" (`InspectorRectView`
  and siblings via `BaseInspectorObjectView<T>`, `InspectorEffectView`, `InspectorAudioView`,
  `InspectorKeyView`'s track leaves via `IInspectorKeyTrackView`/`IInspectorAudioKeyTrackView`/
  `IInspectorEventKeyTrackView`) exposes `Bind(obj)`/`Unbind()`, guarded by an `IsBind` check, and is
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
- `Timelines/LevelTimelineView.cs` / `LocalTimelineView.cs` — how real level data feeds the
  generic timeline framework (`RebuildFromLevelState`/`RebuildTracks`, full-rebuild-not-diff policy
  on every `LevelEditor.AnyApplied`).
- `ViewsUnmanaged/Resources/BaseLevelResourceView.cs` — the shared add/remove/reimport/preview
  wiring every resource tab (`LevelTexturesView`/`LevelFontsView`/`LevelAudiosView`) extends;
  read this before adding a new resource category.
- `ViewsUnmanaged/EditorInputCameraView.cs` — multi-pointer pan/pinch-zoom input state machine
  (mobile + desktop unified).
- `InspectorEffect/Groups/InspectorEffectColorView.cs` — swaps visible fields by `EffectColorType`,
  opens the shared `GradientEditorView` modal, and is reused in "draft" mode by `EffectEditorView` —
  read before adding a new `EffectColorType` variant.
- `Services/PrefabModeService.cs` — the entire Prefab Mode enter/exit mechanism in ~100 lines; read
  its own doc comment (explains why it repoints `GameData` scope pointers instead of building a
  synthetic `Level`/undo stack) before touching Prefab editing flow.
