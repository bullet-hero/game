# CLAUDE.md - `Assets/Code/Services/GameEditor`

Read root `CLAUDE.md` first. This file is scoped to `Services.GameEditor` (asmdef), the VContainer
scope + UI Toolkit screens for the **in-game level editor** (not a Unity Editor extension - see root
`CLAUDE.md`'s "The in-game level editor is not Unity Editor tooling"). It depends on `Core`,
`GameEditor` (the editing-domain asmdef at `Assets/Code/GameEditor` - operation/undo-redo pattern),
`GamePlayer` (simulation/rendering), `Services.Shared`, `Services.Root`, `Shared`. **Its
documentation is per-subfolder**: each folder below has its own file, loaded when you touch it.

## Composition root

- `EditorScope.cs` (top level here, not under `Services/`) - the `RootChildLifetimeScope`. **The
  string `ConfigureUI` gives `RegisterView`/`RegisterViewUnmanaged` is the ground truth** for which
  `.uxml` element a view binds to; check it before guessing at UXML element names.
- `EditorEntryPoint.cs` claims the static `ValueClampReporter` and restores it on `Dispose`. Both in
  full: `Docs/Editor/EDITOR_VIEWS.md`, "Editor scope and entry point".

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

## Rules that bind the whole assembly

Full text: the doc in brackets (under `Docs/Editor/`).

- **Level data changes only via `OperationPool.Get<TOp>()` + `Init(...)` +
  `LevelEditor.Execute(op, gameData)`** (`EditorExtensions.Execute/Undo/Redo`), never by writing
  `GameData.Level`/`LevelState`. **A debounced commit (`AsyncRunner<TEvent>`) reads the field's own
  `.value`**, never the pooled `ChangeEvent<T>`. **A polled shortcut is guarded by
  `UIFocusUtils.IsEditingText(root)`**. **Override status is read, never written, from UI code**
  (`ModificationRecorder.TryFind`) [EDITOR_VIEWS, "Conventions every view in this assembly follows"].
- **Every write takes the busy slot**, a view's own file IO included; an `AsyncRunner` button checks
  `IsBusy` first; availability goes THROUGH `BusyButtonView`, never `SetEnabled` beside it
  [SAVING_AND_DIRTY_STATE, "Every write in the editor takes the busy slot"].
- **A surface declares its input role once; the viewport is an ALLOW-LIST** (`Utils/CLAUDE.md`).
  `ContextMenuView` lives in `Services/Shared` and is registered by `RootScope`.
- **Add Prefab, Place Prefab… and Create Prefab From Selection are three gestures** [PREFAB_MODE];
  **one `add-object` button and one selection control** (`multi-select-status`) [EDITOR_VIEWS,
  "Editor screen behaviours"].

## Files that punch above their size (read before extending)

- `Services/SelectionService.cs` [CLIPBOARD_AND_MULTISELECT], `Services/EditorPanelsService.cs`
  [PANELS], `Services/PrefabModeService.cs` (Prefab Mode in ~100 lines) [PREFAB_MODE].
- `InspectorKey/InspectorKeyView.cs` + `InspectorKey/Tracks/InspectorKeyValueTrackView.cs` - read
  both together.
- `Timelines/BaseTimelineView.cs`, `Timelines/Drawers/TimelineItemsDrawer.cs`,
  `Timelines/LevelTimelineView.cs` / `LocalTimelineView.cs` [TIMELINES].
- `ViewsUnmanaged/Resources/BaseLevelResourceView.cs` - what `LevelTexturesView`/`LevelFontsView`/
  `LevelAudiosView` extend; read before adding a resource category.
- `ViewsUnmanaged/EditorInputCameraView.cs` - the viewport's pointer roles [EDITOR_VIEWS].
- `InspectorEffect/Groups/InspectorEffectColorView.cs` - opens the shared `GradientEditorView`, and
  is reused in "draft" mode by `EffectEditorView`; read before adding an `EffectColorType` variant.
- `Services/GizmosInputService.cs` (also keyframe-add-on-first-drag, per track) +
  `GizmosOverlayService.cs` + `Utils/GizmosMath.cs` - one unit [VIEWPORT_OVERLAYS].

## Docs

| Subject | File |
|---|---|
| the six timelines, their tools, folding, the Beat window, ruler formats, drawers | `Docs/Editor/TIMELINES.md` |
| views and controls; the scope, entry point and assembly-wide view conventions | `Docs/Editor/EDITOR_VIEWS.md` |
| the four viewport overlays and the gizmos; generators; arrow-key navigation | `Docs/Editor/VIEWPORT_OVERLAYS.md`, `GENERATORS.md`, `ARROW_NAVIGATION.md` |
| search, both surfaces | `Services/Search/CLAUDE.md` |
| the operation history tree; the editing domain (operations, undo/redo, Prefab Mode) | `Docs/Architecture/OPERATION_GRAPH.md`, `Assets/Code/GameEditor/CLAUDE.md` |
| which panel is open and who arbitrates | `Docs/Editor/PANELS.md` |
| what counts as unsaved, when the game writes unasked, the busy slot | `Docs/Editor/SAVING_AND_DIRTY_STATE.md` |
| copy/paste, selection, editing many objects with one gesture | `Docs/Editor/CLIPBOARD_AND_MULTISELECT.md` |
| Prefab Mode, flattening, adding/placing/packing a prefab | `Docs/Editor/PREFAB_MODE.md` |
