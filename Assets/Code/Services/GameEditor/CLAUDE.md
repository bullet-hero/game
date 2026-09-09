# CLAUDE.md — Assets/Code/Services/GameEditor

This file is scoped to `Services.GameEditor` (asmdef), the VContainer scope + UI Toolkit screens
for the **in-game level editor** (not a Unity Editor extension — see root CLAUDE.md's "In-game
level editor vs. Unity Editor"). It depends on `Core`, `GameEditor` (the editing-domain asmdef at
`Assets/Code/GameEditor` — operation/undo-redo pattern), `GamePlayer` (simulation/rendering),
`Services.Shared`, `Services.Root`, `Shared`.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, UIToolkit `.uxml` yes/`.uss` no,
empty keyframe collections are valid data, etc.) — this file only adds folder-local context.

## Composition root

- `EditorScope.cs` — top-level file of this folder (`Assets/Code/Services/GameEditor/EditorScope.cs`,
  not under `Services/` despite that also being a subfolder name here) — the `RootChildLifetimeScope`
  for this screen. Registers every singleton
  service/view in this folder via `builder.Register<T>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf()`.
  `ConfigureUI` wires every UI Toolkit view to its root element name via
  `RegisterView`/`RegisterViewUnmanaged` (SimpleUITK) — the string given there is the ground truth
  for which `.uxml` element a view binds to; check it before guessing at UXML element names.
- `EditorEntryPoint.cs` — `IAsyncStartable`, shows `EditorView` + `EditorSettingsView` on scope start,
  and claims `GameEditor`'s `ValueClampReporter` for the editor's lifetime: `Sink` is repointed at
  `UserLogger.Warn` so a clamped field reports into the console the author already has open, and
  `Enabled` comes from `GameEditorSettings.Interface.LogValueClamps`. Both are restored on `Dispose` — the static
  outlives the scope, and leaving it pointing at a disposed `UserLogger` would make the next screen's
  first clamp report into a dead object (same reset-on-Dispose shape as `EditorAudioMuteService`).

## Layer map (folders)

- **Services/** — DI singletons with editor-domain logic (selection, camera input, resource
  add/remove, panel/tab UI state, marching-ants overlay pool, delete routing). No UXML binding of
  their own — consumed by Views.
- **InspectorBeat/** — `InspectorBeatView`, a SIXTH right-panel tab root (`inspector-beat-tab`),
  bound to `BeatSelectionService` rather than to any keyframe routing: a beat segment is not a
  keyframe, it has a span and sits on no track. **It is a READOUT AND A DOOR, not an editor** — one
  `BriefInfoView` line plus an *Open Beat window* button. It used to hold every field a segment has
  and a SECOND tapper over the shared `BeatTapService` history, and all of that moved into the Beat
  window (see `ViewsUnmanaged/BeatWindowView` below). Two things kept the tab from going with them:
  `EventsTimelineView` opens it on a pick, and without a tab that click reads as having merely
  highlighted the clip (its own comment says so); and `BriefInfoFormatter.ForBeat` carries
  `GraphRule.BeatSegmentsOverlap`, otherwise reachable only by reading the Rules tab.
- **Views/** — top-level `ViewParent`/`View` screens registered via `RegisterView` (managed —
  visibility lifecycle owned by `ViewManager`/parent `AddChild`). `EditorView` is the main HUD;
  `EditorSettingsView`/`LevelSettingsView` are full-screen overlays (level browser, level
  metadata/resources).
- **ViewsUnmanaged/** — sub-panels registered via `RegisterViewUnmanaged` (visibility driven by
  their own parent, e.g. a `TabView` or a modal open/close call) — hierarchy view, camera input,
  log/notifications, level create/open, level metadata/resources tabs,
  `LevelHistoryView` (the Level Settings **History** tab - the session's operation tree drawn like a
  git log, newest first, one column per branch, with a click walking the level to that node; rows
  are hand-built and virtualized by a stock `ListView`, and `HistoryGraphCell` paints ONE row's lanes
  so nothing off screen is drawn and no single `Painter2D` mesh approaches the 65535-vertex cap
  `AudioWaveformElement`'s header records), `BeatWindowView` (the
  **Beat window** — see its own section below; it replaced `BeatPanelView`, the left panel's second
  tab, whose header argued a tapper could not be a modal at all), `ClipboardView` (the
  clipboard's serialized-exchange modal: one status line per timeline buffer, plus Clear /
  **Serialize Copy** (serialize every buffer into `GUIUtility.systemCopyBuffer`) / **Deserialize
  Paste** (read it back into the buffers — and **stop there**: nothing is written into the level.
  Deserializing and pasting are two decisions, and merging them took the second one from the author,
  since where a section lands depends on the playhead and the active scope. Ctrl+V on the timeline
  they actually chose is what places anything), plus a **result line** driven off
  `ClipboardService.Reported` — so an outcome produced with Ctrl+C/V while it is open lands there
  too, not only the button's own. Its deserialize is wrapped in a `try/catch` on purpose — the
  system clipboard holds whatever the user last copied anywhere, so "this is not our JSON" is the
  ordinary case and reports rather than throws. Like every unmanaged view here it only works once
  `EditorView` has `AddChild`ed it: that is what runs `InitializeImpl`, and without it the modal
  opens with every one of its buttons inert, close included), `LevelDangerousView`
  ("dangerous actions" panel: level delete - which opens `Services.Shared`'s `LevelDeleteView`, the
  one delete window in the game, so the level currently OPEN is deleted by the same question and the
  same two toggles as any level in a browser (its hand-rolled `delete-level-window` is gone) - plus
  the level's own **on-disk file format** — one
  dropdown + Save per file, `EditorService.SaveLevelAs`/`SaveMetaAs`. They live here because
  rewriting a level in another format DELETES the file the old one left behind
  (`FileLoaderService.SaveEnvelope`), and they touch the files only: no reload, no resimulation, no
  selection or undo-stack reset, since the model in memory is already what gets written. Both
  dropdowns are pushed on every `ShowImpl` from `GameData.MetaInfo`, which creating/loading/converting
  all move behind this screen's back). `LevelCoreView` is the Level Settings "Core" tab —
  Frame Length, Framerate and **two separate seed rows**, which is the part worth reading twice:
  - *Seed* is the level's own authored one (`OpLevelSettingsSeed`, undoable, Randomize/Clear;
    0 means "reroll every run" and is the default).
  - *Runtime Seed* is read-only and shows what this editor session actually resolved
    (`PlayerService.CurrentSeed`, i.e. `LevelState.Settings.Seed`) — a `TextField` rather than an
    `IntegerField` because it is a `uint`. Refreshed on `PlayerService.LevelInitialized` as well as
    from `RefreshFields`, since a level load changes it with this screen closed. **Regenerate**
    (`PlayerService.RegenerateSeed`) rolls a new one for the session only: no operation, no undo,
    no model write — reloading the level resolves it from scratch again.

  `EditorLevelView` is the editor's own launch screen and carries the per-launch seed override that
  outranks both (with its own Randomize/Clear pair, field-only — nothing is committed until Play).
  See `Core`'s CLAUDE.md "Determinism" for the three tiers.
- **ViewsUnmanaged/Raw/** — the Level Settings **Raw** tab: the whole persisted model as one tree of
  `[JsonProperty]` slots (`GameEditor`'s `Raw/` folder is the domain half — read its CLAUDE.md section
  first, especially the note on why nothing here validates anything). Four things about this UI are
  decisions rather than accidents:
  - **It is a `ListView` over a FLAT list of visible rows, not a `TreeView`**, and that is not taste:
    `TreeView.SetRootItems` wants the whole tree materialized up front, and the Raw tree over a real
    level is every field of every keyframe of every object. `FrameHierarchyView` can afford a `TreeView`
    because it only ever shows one frame's objects. Here both the reflection work and the element count
    stay proportional to what is on screen — the timeline drawers' rule, in a stock container.
  - **Rows are hand-built rather than cloned from a `.uxml`** (the same call `LevelRulesView`'s journal
    rows make): a row assembled once per POOLED element has nothing to lay out in UI Builder, and a
    template would need a serialized slot on `EditorSettings` that must be assigned by hand before the
    tab works at all. One element type, because `ListView.makeItem` is a single factory and two pooled
    element types break recycling.
  - **A row owns ALL THREE editing controls from creation** (`RawFieldFactory`: a `Toggle`, a
    `DropdownField` and a `TextField`), and a bind only decides which one is displayed. Building the
    matching control on demand was the obvious first shape and the wrong one: a `ListView` recycles its
    elements, so a control created per bind is rebuilt on every scroll AND on every switch in or out of
    Edit Mode — visible as the row flickering and as a focused field losing focus the moment the mode
    changed. **Read-only is the same row with its controls hidden**, falling back to the summary label;
    there is no separate "start editing this field" button and no per-node editing set.
  - **Keyboard: all four arrows are handled here, by necessity.** `EditorScope.ConfigureUI` calls
    `UIFocusUtils.DisableFocusNavigation` on the whole panel, which swallows `NavigationMoveEvent` —
    exactly the event UI Toolkit's own `KeyboardNavigationManipulator` drives a collection view off, so
    `ListView`'s built-in up/down does not exist in this project. `RawView` registers one `KeyDownEvent`
    on the TAB (not the list, so focus anywhere inside it works) in the capture phase, guarded by
    `UIFocusUtils.IsEditingText` so a focused field keeps its caret keys. Up/down walk the visible rows,
    right unfolds then steps IN, left folds then steps OUT. The selection is remembered as the NODE,
    never as a row index — every expand, collapse and structural edit renumbers the visible list.
  - **A versioned aggregate root shows `(v1.0)` beside its name**, in its own dimmed label rather than
    appended to the name text: it describes the FILE's structure — which envelopes the level is split
    into (`GameEditor`'s `RawVersionUtils`) — not the field, and reading as loudly as the name would say
    otherwise. Absent rows hide the label outright so it costs no width.
  - **`UXML/Utils/RawStyle.uss` exists for exactly one reason**: the default runtime theme hovers a
    collection item with a near-white background, which leaves the project's light text unreadable, and
    a `:hover` state is the one thing an inline style cannot express. It reuses the hierarchy tree's own
    two colours (`--color-background-hovered` / `--color-background-checked`).
  - **Everything that can outlast a frame yields.** The first expansion chunk runs inline so a
    five-field object opens in the same frame; a dictionary of a hundred thousand objects walks chunk by
    chunk and stops after `RawRules.ChunksPerExpansion`, leaving the rest behind a `… +N more` row. One
    `CancellationTokenSource` per visibility, so a closed tab loads nothing in the background.
  - **The override dot is session state, not a prefab override** (`Models/RawTouchedPaths`): filled
    means "this field was rewritten in this session", hollow means "something under this was". Without
    the second one a change three levels down a collapsed branch is invisible and a session looks empty.
    `HasChanges` off the same set is what makes `Apply` **absent** rather than disabled with nothing to
    commit — an empty commit is a level swap pushed onto the undo stack for no reason.
  - `RawAddView` is the `+` modal, generated per opening from the target slot (candidate types, a key
    row only for a dictionary, and the new element's own LEAF fields through the same
    `RawFieldFactory` the tree uses — anything nested keeps its default and is edited in the tree).
    It lives in `LevelSettingsScreen.uxml` rather than `EditorScreen.uxml` because that screen is a
    sibling instance drawn OVER the editor screen: a modal declared on the other side opens underneath
    it, which is the same effect `LevelSettingsView.OnOpenGeneratorRequested` closes the screen to
    avoid. That is also why the disclaimer here is a permanent in-tab banner rather than the shared
    `DangerousActionView`, which is unreachable from this screen. There is **no confirmation checkbox**
    — the banner is always on screen, and a tickbox that has to be found before the one button below it
    becomes usable is a step, not a warning.
- **ViewsUnmanaged/Resources/** — the "Level Settings" resource-management tabs. Beyond the
  originally-documented textures/fonts/audios/colliders, this now also covers **Effects, Prefabs,
  and Themes** as first-class resource categories, each with the same
  library-browser-+-in-level-list pattern, and Effects/Themes/Colliders additionally get a dedicated
  editor-with-canvas: `LevelEffectsView`/`EffectEditorView`/`EffectLibraryBrowserView`,
  `LevelThemesView`/`ThemeEditorView`/`ThemeLibraryBrowserView`, `LevelPrefabsView`/
  `PrefabLibraryBrowserView` (no editor view — a Prefab's content is edited through Prefab Mode
  itself, not a resource-tab editor; each row's "Edit" opens it there and closes this screen, since
  the tabs Prefab Mode uses live in `EditorView` underneath it), `ShapeEditorView`/`ShapeLibraryBrowserView`.
  Plus the shared canvases: `ShapePreviewCanvas`, `ShapeMeshCanvas`, `EasePreviewCanvas`,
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
  **Every field carries a `?` and a reset, and every group carries the same pair in its header**
  (`Utils/InspectorRowActions`, shared with the audio inspector). Three things about it are decisions:
  - **A reset goes through the group's OWN commit path**, never through `LevelEditor` directly - so
    draft mode, the per-`EffectId` fan-out and the undo entry are whatever a typed edit already had.
    The two bespoke operations are the exceptions and say so where they are: `StopLocalFrame` needs
    `Level.Settings.Framerate` and `TextureResourceId` carries the UV, so neither has an `ApplyTo`
    and each repeats its own two branches.
  - **What a group reset costs in undo steps is ONE**, whichever half of the tab it is in. The four
    polymorphic groups get it free (`OpLevelObjectEffectShape`/`Angle`/`Scale`/`Color` carry the
    whole value), and `Config`/`Core`/`Forces` buy it with `Utils/GroupBuilder` over their per-field
    operations. It puts the **type** back too, which is what makes it the group's reset rather than
    "all of its fields" - and that discards the sub-object, a curve's keys and a random pair with it.
  - **A reused slot's default and hint follow `_currentType`, decided in `UpdateLabels`** - Shape's
    first row is a circle's radius, a cone's top radius or a torus' minor radius, and Scale's A row
    is a size or a speed window. Label, hint key and default are written in that one place so they
    cannot describe three different fields; `InspectorRowActions.AttachTo` hands the `?` back for
    exactly this.
  **The whole tab's markup exists TWICE** - `EditorScreen.uxml`'s `inspector-effect-tab` and
  `LevelSettingsScreen.uxml`'s `effect-editor-view` - with identical element names, because
  `EffectEditorView` hands the same seven classes its own root. Anything authored for one is
  authored for both, the seven `effect-<group>-actions` rows included, and the window hint key is
  deliberately the same string in both files: one group, one article.
- **InspectorAudio/** — same shape as `InspectorEffect/`, for `AudioEffects` on a `LevelTrack`:
  `InspectorAudioView` (tab root, `inspector-audio-tab`) + `InspectorAudioEffectGroupView` (generic
  per-effect-type row) + `InspectorAudio/Groups/*` (11 files: Chorus/Compressor/Distortion/Echo/
  Flange/Highpass/Lowpass/Normalize/ParamEQ/PitchShifter/Reverb). Its own core fields are the usual
  five-touch-point pattern (`inspector-audio-speed` and `inspector-audio-volume` are `Slider`s bounded
  by `AudioRules.Min/MaxSpeed` and `Min/MaxVolume` rather than bare `FloatField`s, so the range is
  visible). **The Volume slider is the track's own fader, NOT its keyframed volume** - that one is
  authored on the Local timeline's Volume track and animates inside whatever this leaves it; the two
  multiply at playback (see the SDK's `LevelTrack.Volume`). Plus one button that is not a field edit:
  `inspector-audio-span-fit` runs `OpLevelAudioTrackSpanFit` with the clip's length and nothing else,
  and is disabled without a resolvable clip or at `Speed == 0` (a frozen track has no length to fit).
  **Every row here carries a `?` and a reset, and which of the two hint kinds it is decides where
  its key is WRITTEN.** A field's is a `HintTooltipButton` built in C#, so its key is a whole
  literal in the `FieldSpec` beside the field's own min/max/default - `LocalizationKeyAudit` scans
  source for whole literals, and a key composed out of pieces is invisible to it. An effect's is a
  `HintWindowButton` and is authored in `EditorScreen.uxml` instead, because a window resolves
  `_header`/`_body` and never the bare key, and only the UXML scan knows to ask for the pair. **That
  row is authored in the content and REPARENTED onto the Foldout itself**
  (`MoveActionsIntoHeader` + `EditorStyle.uss`' `.foldout-actions`), which is the only way to get it
  into the header: a uxml child of `<ui:Foldout>` lands in the CONTENT, and a button placed inside
  the header `Toggle` is fired by that Toggle and would fold the effect instead of opening the hint
  (`HintTooltipButton`'s own header states the rule). Laid over the right end of the 54px header
  band it costs no row, so the fields below keep their full width - and being a sibling of the
  content, both buttons stay reachable while the effect is collapsed. A field's reset writes
  `AudioRules.<Effect>.<Field>_Default`; the effect's writes `new TValue()`, which necessarily
  switches the effect OFF, since `MixLevel_Default` IS `MixLevel_Disabled`.
  `Tests/InspectorAudioSpecsTests` is what keeps each declared default equal to what the SDK
  constructor builds - the arrays are `public static` for exactly that, the views themselves being
  out of EditMode's reach.
- **Inspector/** — right-panel "Object" tab: `InspectorView` routes to one/more
  `BaseInspectorObjectView<TObject>` leaves by `ObjectType` (every object type binds
  `InspectorRectView` as its base fields; Shape/Effect/Text/**Prefab** objects additionally bind
  their own type-specific leaf — `InspectorShapeView` is a `ShapeObject`'s: shape/texture/collider pickers (the shape and collider
  rows share ONE `ShapeSelectorView` — same values, same two collections),
  the `ShaderType` dropdown (`inspector-shape-shader`), and next to it a **read-only** resolved
  label (`inspector-shape-shader-resolved`, "Auto → Opaque"/"Auto → Transparent") read straight off
  `LevelState.ShapeInstances.Shaders` — the same map the renderer consumes, never a re-derivation,
  since a label that disagrees with the pixels is the exact bug it exists to prevent.
  The shape row leads with **one more toggle than it used to**, `inspector-shape-link`: while it is
  on, picking a shape writes that same id into `ColliderId` as well, so a hitbox follows the
  silhouette without a second trip through the collider picker. Four things about it are decisions:
  it is a **mode, not a value** — `UserSettings.GameEditor.Interface.LinkColliderToShape`, per
  device, so `ShapeObject` grew no field and the level file did not change; it is a **modifier of
  one action** — only an explicit pick reaches it, and editing the collider on its own (either its
  picker or the `inspector-collision` toggle) is untouched; it **never consults the collision
  toggle**, so a collider that was Null is switched on; and **picking None never carries over**
  (`Utils/ColliderAutoBind`, `Tests/ColliderAutoBindTests`), since a Null `ShapeId` beside a real
  `ColliderId` IS how an invisible hitbox is authored. `OnShapePicked` is therefore the one picker
  handler that builds its own `GroupBuilder` rather than going through `ExecuteForAll` — two
  operation types, one undo step, because undoing half of it would leave a hitbox nobody authored.
  `InspectorPrefabView` is a placed `PrefabObject`'s leaf: an
  id-reference button to pick which `Prefab` template it points at, a read-only inner→materialized
  `ObjectId` list, the placement's own `Modifications` list — one row per per-instance override,
  value rendered via plain `ToString()`, clicking a row selects the object it targets, each row's
  `x` runs `OpLevelObjectRemoveModifications` and "Clear All" runs `OpLevelObjectClearModifications`
  — and "Edit Prefab"/"Save & Close Prefab" buttons calling
  `PrefabModeService.EnterPrefabMode`/`ExitPrefabMode`). `InspectorPrefabModeView` also lives in this
  folder but is a **tab root of its own** (`inspector-prefab-mode-tab`, a fifth alongside
  `Inspector`/`InspectorKey`/`InspectorEffect`/`InspectorAudio`): the *active template's* own
  resource-level settings (`PrefabId`/`Name`/`FrameDuration`) plus a collapsed-by-default list of every
  object in it, each clickable to highlight via `PrefabTimelineView.HighlightObject` — the single
  owner of Prefab Mode's local highlight state, since Prefab Mode never shares `SelectionService`
  with the rest of the editor. Shown only while `PrefabModeService.IsActive`; a placeholder covers it
  otherwise, same as every other "nothing to show yet" tab here. Also `InspectorObjectEffectView` (a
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
  `SearchPickerView` is the generic one every resource field goes through - it is not a sibling of
  these, it is the engine most of them are built on. See "Search" below.
- **InspectorKey/** — right-panel "Keyframe" tab: `InspectorKeyView` routes through **three**
  dictionaries by three interfaces, not "one of 10 leaves" — see the InspectorKey/ note below.
- **Timelines/** — `BaseTimelineView` (pan/zoom/scroll/click/pinch framework + a
  `TimelineSegmentTree` spatial index, the per-tab `timeline-buttons` row, the `timeline-time`
  playhead readout, and the tool/snapping plumbing — see "Timeline tools" below) plus **six**
  concrete users (not two): `LevelTimelineView`
  (one clip per object, lane = `Layer`), `LocalTimelineView` (one point per keyframe of the selected
  object, lane = `KeyTrack`), `AudioTimelineView` (`LevelTrack` clips, draws waveforms),
  `EventsTimelineView` (level-global event keyframes — Camera/PostProcessing/Player/`GameEvents` —
  plus the one lane whose items are clips rather than points, **Beat**: the level's tempo map,
  selected through `BeatSelectionService` and edited through `Operations/Beat/*`),
  `PrefabTimelineView` (Prefab Mode's own timeline - a self-contained data editor over the active
  template's own `Objects`, bounded by the template's own authored `Prefab.FrameDuration` rather than
  any specific placement's own `Span`, with no shared selection or live-preview tie to
  the rest of the editor - see that type's own header comment).
  **`BeatTimelineView` is the sixth, and the only one outside the bottom panel's `TabView`** - it is
  the Beat window's own strip (two lanes: the level's audio as read-only waveform clips, its beat
  segments as editable ones). It works there because `BaseTimelineView` resolves every element it
  needs through `Root.Q`, i.e. inside its own subtree, and decides whether to draw from
  `IsDisplayedInHierarchy` plus a parent-chain retry rather than from any tab's selected state -
  which is exactly what a modal needs, a closed window being a hidden subtree. It carries **no**
  `timeline-beat-snap` button: this strip's subject IS the beat grid, so snapping a segment to it
  would be snapping it to itself.
- **Timelines/Drawers/** — `ITimelineDrawer` implementations (grid lines, frame labels, lane
  labels, clip/point items, the playhead arrow, the level's markers), each independently
  pooled/virtualized. `MarkersDrawer` is the second one owning **two** layers (a line in the content
  + a flag in the ruler) — read its header for why that forces the flag to the ruler's bottom edge
  rather than a later registration index.
- **Timelines/Utils/** — `ITimelineItemsSource`/`ITimelineLaneSource`/`ITimelineMarkerSource` (data
  contracts the concrete timelines implement), `TimelineMarkerMath` (level-global marker frames →
  one timeline's own frame space), `TimelineBindings<T>` (int id ↔ domain object), `TimelineRulerMath`
  (shared step/range math so grid lines and frame labels always agree), `AudioWaveformCache`/
  `AudioWaveformElement` (downsampled bipolar waveform peaks + `Painter2D` rendering, used by
  `AudioTimelineView`), `ITimelineKeyNavigation` (shared by `LocalTimelineView`/`EventsTimelineView`
  so `InspectorKeyView`'s prev/next buttons work uniformly across both), `TimelineNavigationMath`
  (the arrow keys' four cones — see "Arrow-key navigation" below).
- **Models/ShapeMeshGraph.cs** — the shape editor's whole working model, deliberately outside the
  canvas that draws it: points, the edges between them, and the triangles those edges close (every
  3-cycle, rebuilt whole on each edge edit). The author edits points and edges; **triangles are
  derived, never edited**, which is what makes a corner shared by three triangles one thing to drag
  instead of three that come apart. Edges are editor-only — the format stores triangles — so an edge
  closing no loop is dropped on Save and reported rather than swallowed. `Build` runs the SDK's
  `ShapeGeometryUtils.Sanitize`, the same call `RuleShapeGeometry.Fix` makes, so a shape the editor
  accepts is by construction one the format accepts. It lives here rather than inside
  `ShapeMeshCanvas` for the reason `GeneratorFormBuilder` documents: UI Toolkit dispatches
  `ChangeEvent` only for a control on a live panel, so logic inside a `VisualElement` is untestable
  in EditMode by construction (`Tests/ShapeMeshGraphTests`).
- **Models/** — plain data types local to this assembly: `KeyId`/`KeyTrack` (keyframe identity —
  see InspectorKey), `SelectionData` (the click-to-go-deeper walk through a pick stack; the pick
  itself is `GamePlayer`'s), `LineChildrenData`/
  `MarchingLineChildrenHandle` (marching-ants overlay geometry handles), `GizmosMode`/
  `GizmoHandlePart`+`AnchorPoint` (see "Viewport gizmos" below), `LayerPolicy` (a
  `INativePoolPolicy<float>` handing out ever-increasing layers from `ValueRules.MinLayerSelection`,
  `MinLayerColliders`, `MinLayerBotDebug` or `MinLayerGizmos` in `MinLayerDelta` steps — this is how every editor overlay piece gets its own
  distinct draw layer above authored content, without z-fighting against its own siblings).
  `RawTouchedPaths` (the Raw session's changed-path set plus their ancestors — see ViewsUnmanaged/Raw/
  above, covered by `Tests/RawTouchedPathsTests`).
  Two things in here are **not** plain data despite the folder: `OverrideToggle` (a reusable
  Inspector checkbox showing/reverting a materialized prefab child's per-instance override for one
  or more field paths, via `OpLevelObjectRemoveModifications` — checking an unchecked box is
  immediately undone, since an override only ever comes from a real field edit; disabled, not
  hidden, when the bound object isn't a materialized child) and `LayerPolicy` above.
- **Settings/** — `EditorSettings` (the big one — UI/timeline/keyframe-inspector/world/collider/
  selector/gizmo tuning, almost everything else in this folder reads from it; gizmo-specific entries
  are `GizmosOverlayService.Config` snap steps, `GizmosInputService.HitTestConfig` margins and
  `GizmoScaleModifier`) and
  `CameraDragViewportSettings` (pan/zoom input tuning for `EditorInputCameraView`).
- **UI/** — `IValueField<T>` wrappers for the toolbar's drag-to-scrub frame/speed labels
  (`FrameLabelField`, `SpeedLabelField`).
- **Utils/** — static helpers: `AngleUnits` (radians↔display-unit conversion, only at the UI
  boundary), `GizmosMath`/`GizmosShapeFactory` (see "Viewport gizmos" below),
  **`EditorInputRoles`** (the editor's ONE input-ownership table — see its own section below;
  covered by `Tests/EditorInputRolesTests`), `ViewportPointerRoles` (the three-flag result that table
  hands the viewport — data only, no logic),
  **`EditorContextMenuItems`** (one row built out of a registered `EditorCommand` — the item type
  itself is `Services.Shared`'s now, and `EditorCommandRegistry` could not follow it down there),
  `GridMath` (the viewport grid's virtualization, its decade resolution and its half-cell snap step,
  pure, `Tests/GridMathTests`),
  `KeyTrackModificationPaths` (`KeyTrack` → the `Names.Xxx` `[JsonProperty]` path the matching
  `OpKeyXxx` declares as its `ModificationPath`; lets `LocalTimelineView` ask "does this track carry
  a per-instance override?" via `ModificationRecorder.TryFind` without renting a pooled operation
  just to read a constant off it — returns `null` for the two audio tracks, which aren't
  `RectObject`-scoped), `ShapePreviewUtils` (resolve a `ShapeId` to triangles for preview — applies NO offset of its own,
  and both tiers are dictionary lookups now: it used to linear-scan the 78 game-defined presets,
  which does not survive 497),
  `ShapePivotPresetFactory` (the "pivot on this form's centre of mass" buttons the Pivot field's
  `AlignmentPresetsView` shows — it lives here rather than beside that view because only this
  assembly can reach `ShapePreviewCanvas`, and drawing the real shape is what removed the last
  reference to the deleted preset atlas),
  **`InspectorRowActions`** (the `?`+reset pair every inspector field row ends with, and the
  `MoveActionsIntoHeader` trick a group's own pair needs - a uxml child of a `<ui:Foldout>` lands in
  its CONTENT, and a button inside the header `Toggle` is fired by that Toggle, so the row is
  authored in the content and reparented onto the Foldout, where `Style.uss`' `.foldout-actions`
  lays it over the right end of the 54px header band. Three entry points because the two inspectors
  build rows in opposite ways - `Wrap` makes a row, `AttachTo` extends one that exists, `WrapField`
  wraps one already placed by markup, moving the `inspector-fields` gutter onto the new row so the
  panel keeps one gutter rather than two),
  `EditorExtensions` (`LevelEditor.Execute/Undo/Redo` overloads taking `GameData` directly, and the
  entry point that pins `TargetScope`/`TargetCounter` on an operation before its first `Execute` —
  see `GameEditor`'s CLAUDE.md "Prefab Mode / `TargetScope`" section), `KeyOperationTypes` (`KeyTrack`
  → structural `OpKeyXxx` `Type`, for the 10 object value tracks), `AudioKeyOperationTypes` (same,
  for the 2 audio tracks), `LevelKeyOperationTypes`/`LevelKeyValueOperationTypes` (same, for the 25
  level-global event tracks — structural vs. in-place-value-edit respectively),
  `GeneratorFormBuilder`/`GeneratorTextService` (the generator system's UI half — see "Generators"
  below), `PanelLayoutMath` (the editor panel frame's share math, and the whole reason
  `EditorPanelsService`'s sizing is testable at all), `PanelTabMath` (its counterpart for which tab
  survives a tab going unavailable — see the tab-visibility note under `EditorPanelsService`), `ThemeDisplayUtils`
  (`Exists(gameData, themeId)` checked against the runtime `GameData.LevelState.Themes.Matrices`;
  `TryGetName(...)` is a separate best-effort lookup against game-defined/user-defined resources — a
  theme can `Exist` without a resolvable name; a past bug gated existence on the name lookup, making
  every game-defined theme read as "not found" — don't reintroduce that coupling).
  `UIFocusUtils` (which guards polled shortcuts like Delete/Space/Ctrl+C from firing while a text
  field has focus) **moved to `Services.Shared/Utils/`** when the shortcut service did — it is
  `BH.Services.Shared.Utils` now, not this assembly's.
  - **`LocalTracks` / `EventTracks`** are the clipboard's track-access pair, and they read the SDK
    MODEL rather than `LevelState` — that is what separates them from `EventsTimelineView`'s own
    `CollectFrames`, whose branches answer "what frames exist" for drawing. A copy needs the authored
    keyframe object itself, and only the model has one. `LocalTracks` covers the 12 per-object tracks
    plus an audio track's 2 (the SDK's own `ObjectTracks` covers the same properties but exposes only
    frames, which is all a frame-level modifier needs, and keys off `ObjectTrackMask` rather than this
    assembly's `KeyTrack`); `EventTracks` covers the 27 level-global ones. Adding an animatable field
    or an event track means touching these alongside `KeyOperationTypes`/`LevelKeyOperationTypes` and
    their `*Value` twins — the same "one track, several tables" bookkeeping that family already carries.
  - **`EditorFrameUtils`** owns the one place that decides which coordinate system the playhead is
    read in: local to the active placement while the Prefab tab is up, the template's own first
    frame when Prefab Mode was opened without a placement, global everywhere else. Both
    "create an object here" (`EditorView`) and "paste here" (`ClipboardService`) need that same
    answer, which is why it is not re-derived per caller.
  - **`KeyOperationTypes.GetValue`/`AudioKeyOperationTypes.GetValue` now mirror their `GetStructural`
    twins one-for-one.** They used to cover only the tracks gizmos drag; a paste adds a keyframe with
    the structural operation and then writes the copied payload with the value one, so every track
    a selection can hold has to be reachable.
- **Tests/** — `Services.GameEditor.Tests.asmdef`, `Shared.Tests`-style EditMode tests for this
  assembly's non-Unity-touching types: `KeyIdTests`, `GizmosMathTests` (every
  `WorldDeltaTo*` conversion against rotated/scaled parents, plus the snap helpers),
  `PanelLayoutMathTests` (the panel frame's share math, including the left-panel rescale),
  `GroupBuilderTests` (the batch's degenerate counts - 0 executes nothing, 1 executes itself
  unwrapped - plus scope pinning and the release-on-abandon path), `EditorInputRolesTests` (every
  row of the input-ownership table: viewport roles, the secondary press, the hold, the selection
  click, the shortcut guards, Delete's priority chain and the clipboard's tab routing - it absorbed
  the old `ViewportPointerRolesTests`/`SelectionClickPolicyTests`),
  `MultiSelectModeServiceTests` (transitions only: `KeybindingsService` resolves its InputActions at
  field-init, so anything touching `AdditiveClick` or `Initialize` is out of reach in EditMode) and
  `KeySelectionGroupingTests` and `ClipboardDomainPolicyTests` (what a buffer HOLDS - content flags,
  counts, the modal's labels; the tab→domain routing moved to `EditorInputRolesTests` with the rule
  itself - `ClipboardService` is out of reach for the same `KeybindingsService` reason),
  `PingCycleTests` (the Ping walk: its order is independent of the order ids arrive in, it wraps,
  it skips what the frame filter rejects and still advances past it, and a rebuild sends the cursor
  back to the front),
  `GridMathTests` (the viewport grid's virtualization: the run stays inside the camera rect and IS
  the whole intersection, panning by whole cells changes which lines are drawn and never how many,
  and a grid too fine to read reports itself as not drawable instead of returning half of one - plus
  the decades: one decade of zoom moves the cell by exactly one, the fine level has faded to nothing
  BEFORE the step under it changes, and the count the caller allocates excludes the lines a coarse
  one already draws),
  `TimelineNavigationMathTests` (the arrow cones: what each of the four reaches, the shared
  diagonal, the lane height deciding which cone an item falls in, and the tie-breaks that keep one
  press from answering differently per call),
  `RawTouchedPathsTests` (the override dot's whole state - the ancestor half is the part worth pinning,
  since a change down a collapsed branch is otherwise invisible; `RawEditService` itself stays out of
  reach, being `GameData`/`LevelEditor`-bound exactly like `LevelRulesService`),
  `HistoryGraphLayoutTests` (the History tab's git-graph layout: newest-first order, which lanes
  cross a row, and the row that emits the bend where a branch rejoins its parent - the layout is a
  plain static class precisely so it is reachable at all, the rule `ShapeMeshGraph`'s header
  records) and `EditorReadOnlyServiceTests` (nesting by count, and that a refused `Execute` RELEASES
  the operation it was handed rather than leaking it out of the pool). Per root CLAUDE.md's Testing section, `Models`/`Utils`
  stay the highest-value target here — `AngleUnits`, `KeyTrackModificationPaths`, `LocalTracks`/
  `EventTracks` and `TimelineRulerMath` are the obvious next candidates.

## Central services (read these first when touching selection/editing flow)

- `SelectionService` — the single source of truth for "which objects are selected"
  (`NativeHashSet<ObjectId>`), driven by raw-world-space clicks (`Process`, cycling through
  overlapping hits via `SelectionData`) or programmatically (`Select`/`Deselect`/`SelectAll`).
  **The picker itself is `GamePlayer`'s `OverlapDetectionProvider.PickAll`** — a shape answers with
  its own drawn shape OR its collider, everything else (and a shape carrying neither) answers with
  its rect, skipping inactive objects, and handing back the stack already sorted front to back. It
  was whole-rect for everything until the shape library made a rect mostly padding; the author can
  ask for that back with `GameEditorSettings.Selection.PickInvisibleAABB` (off by default), which
  `SelectionService.Process` reads per click. `SelectionData` owns only the WALK through that stack: a second
  click at the same point steps one deeper, and it steps only when the point AND the set of objects
  under it are both unchanged — a click elsewhere, or a stack that moved on under a still cursor,
  starts from the front again, and the index is bounded by the CURRENT result count rather than the
  one it was built against. Covered by `Tests/SelectionDataTests`.
  **Two event channels, and picking the wrong one is a real bug**: `OnAdd`/`OnRemove` (UniRx
  `Subject`s) are the per-id VISUAL channel every highlight-driving piece (`LevelTimelineView`,
  `FrameHierarchyView`, `InframeSelectionService`, ...) subscribes to, and they deliberately fire
  again on every `ReaffirmSelection`; `OnChanged` fires ONCE per real mutation of the set - once for
  the whole of `SelectAll`/`DeselectAll`, never from a reaffirm - and is what every multi-bind
  inspector rebuilds off. `KeySelectionService`/`AudioSelectionService` carry the same pair. `ReaffirmSelection()` re-emits `OnAdd` for the existing selection without changing
  it — needed because some listeners drive visuals off literal UI Toolkit panel focus, which
  unrelated UI interactions can silently steal.
- `SelectionRevealService` — the one channel behind "select it here, see it there"; see its own
  section below for why it exists instead of a `SelectionService.OnAdd` subscription.
- `KeySelectionService` — same shape as `SelectionService` but for individual keyframes (`KeyId`),
  narrower in scope (mediates `LocalTimelineView` ↔ `InspectorKeyView` only). Object selection and
  key selection are mutually exclusive by design — selecting one clears the other's event-domain
  keys / clears object selection respectively.
- `EditorService` — level lifecycle: `LoadLevelAsync`/`CreateLevelAsync`/`Save`/`Delete`, plus
  wiring `OperationBuffer`'s undo/redo events to force a player resimulate. `Save` is also the only
  place the level's advisory per-frame capacity hint is recomputed (`LevelCapacityUtils
  .GetPeakUsage` → `Level.Hints.Limits`), and `Initialize` flips
  `LevelPlayer.RoutineCapacityGrowth` on for the editor's lifetime (objects are created live here, so
  outgrowing the per-frame buffers is routine rather than an emergency) — same reset-on-Dispose shape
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

- `LevelRulesService` — the **Rules** tab: its own `RuleAnalyzer`/`RuleFixer`/`LevelGraphAnalyzer`
  over a DRAFT copy, committed by `OpLevelFixRules`. Manual, never on an edit. Rows are built by
  `Utils/RuleIssueFormatter` into `Models/RuleIssueEntry`, which SNAPSHOTS what a row said when it
  was analyzed - the SDK's `RuleIssue` re-reads the live model on every `GetValue()`, which is
  exactly wrong for a list the author is fixing one row at a time. A row is tinted by its
  `RuleGroup` (`.rule-row--error` and friends, `LevelSettingsStyle.uss`), which only became visible
  once the severities were real. **There is no severity filter, deliberately**: `FixOne(index)`
  indexes the SERVICE's list, so filtering the view would desync the two and repair the wrong
  finding - a real hazard traded for a cosmetic gain.
- `LevelBackupsView` (`ViewsUnmanaged/`) — the backups browser, opened from the Dangerous Zone tab
  beside Delete level. Three things about it are decisions: the **list reads file NAMES only** (a
  level is seconds of deserialization, and the timestamp in the name is the question the author is
  asking); the **confirmation is a sibling element declared AFTER it** in `LevelSettingsScreen.uxml`,
  since sibling order is draw order and the shared `DangerousActionView` lives in
  `EditorScreen.uxml`, which this screen covers; and a **row IS the button** rather than a label with
  one beside it, with `clickable` REPLACED per bind — rows are pooled, so an added callback would
  keep firing for the file the row used to hold. Restoring itself is
  `EditorService.RestoreBackupAsync` — a file copy plus an ordinary reload under one busy slot; see
  `docs/issues/AUTOSAVE_HISTORY.md` section 8 for why the three file steps happen in that order.

- `EditorStatisticsService` — the authoring half of the statistics: time in the editor, saves,
  autosaves and operations per level, plus the device-wide authoring counters. It writes only the
  EDITOR block of a level's file — a preview run launched from here sets no record, since it plays a
  level that exists in memory and differs from the one on disk (`Services.Game`'s
  `GameStatisticsService.MayRecord` is where that is decided). One submit per session rather than a
  write per operation: an edit is a keystroke away from the next one. Object creations, generator
  runs and resource additions are read off the applied operation itself rather than wired into each
  panel — `ICreateObjectOperation`, `OpRunGenerator`, and the resource operations' own namespace.
- `AutosaveService` — the editor's autosave, and it is POLICY only: the timer, the dirty flag and
  the snapshot. The files are `Core`'s `LevelBackupService`
  (`backups/<level id>/backup_level_<timestamp>.<the level's own format>`, outside the level's folder
  on purpose). Three things about it are decisions rather than defaults, all recorded in
  `docs/issues/AUTOSAVE_HISTORY.md`: the clock **only runs while the level is dirty** (so an idle
  editor writes nothing and the delay between an edit and its copy is one number rather than a range);
  dirtiness comes from `OperationBuffer.BufferUpdated`, the same signal the unsaved-changes indicator
  uses, cleared by `EditorService.LevelOpened`/`LevelSaved` (the first is not an optimization —
  opening a level clears the buffer, which raises `BufferUpdated` like any edit would); and it
  **does not take the busy slot**, unlike every `EditorService` entry point, because it writes
  somewhere a save cannot collide with and greying the toolbar on a timer is the interruption the
  save path was rewritten to avoid. It only waits for the slot, since a load or a delete is
  repointing the level underneath it.

- `LevelDirtyService` + `UnsavedChangesGuard` + `ViewsUnmanaged/UnsavedChangesView` — **the one gate
  in front of everything that can lose unsaved work**, which is seven operations rather than the two
  it started as. `LevelDirtyService` answers "are there edits the file on disk does not have" off
  `OperationBuffer.BufferUpdated`, cleared by `EditorService.LevelOpened`/`LevelSaved` — the same
  three signals `AutosaveService` uses, deliberately NOT the same flag: autosave clears its own when
  it takes a SNAPSHOT, and a backup leaves the level exactly as unsaved as it was.
  - **The seven askers**: the level browser (`EditorLevelsView`, open and copy-and-open), the
    create-level screen (`EditorCreateLevelView`), **Play** (`EditorLevelView`), **Quit to the menu**
    (`EditorSettingsView` and `LevelSettingsView`), **restoring a backup** (`LevelBackupsView`), and
    the Dangerous Zone's **copy-and-open**, **file-format** and **password** buttons
    (`LevelDangerousView`). Five of those used to call `EditorService.Save()` on the author's behalf
    and carry on, and two threw the edits away without a word — so which button was pressed decided
    what became of the work. That is what the gate removes.
  - **Save means save and CARRY ON** (`ConfirmReplaceAsync` returns `true` after saving). It used to
    return `false` — "saved, now press it again" — which reads as deliberate for a level browser and
    as a bug for Play and Quit, and five of the seven are Play and Quit's shape. Discard is the red
    button (`btn-dangerous1`) and the only one that loses work.
  - **Play is the one kind with TWO answers** (`ConfirmPlayAsync` → `UnsavedChangesKind.Play`), and
    the reason is not in the modal: the trip back from Game re-reads the level FROM DISK, so a
    Discard there would look like it worked and take the work at the RETURN. Discard is hidden, not
    disabled, and the title and Save button say what is about to happen
    (`editor_unsaved-changes_title-play`/`_save-play`).
  - **The element lives at the top of `EditorRoot.uxml`, after all three screen instances**, and that
    move is what made five of the seven possible at all: it used to sit inside
    `EditorSettingsScreen.uxml`, so only the two screens hosted there could ask it — a modal declared
    inside a sibling screen opens UNDERNEATH the screen covering it, the same trap `LevelBackupsView`
    and `RawAddView` each record. `EditorRoot.uxml` therefore carries a `Style.uss` import of its own
    now; it had none, and a class only resolves inside a subtree a sheet is attached to. `EditorView`
    `AddChild`s the view, where `DangerousActionView` already is.
  - Its labels are filled through `LocalizedBinder` rather than bound in the `.uxml` — hence
    `runtime-text` on all four — and the title and Save button are **rebound per ask** (`Unbind` then
    `BindText`), so the kind-specific pair follows a language change like the other two.
  - Covered by `Tests/UnsavedChangesViewTests` (which answers are offered, what they are called, and
    every path out that is not a button press). The guard itself is out of EditMode's reach for
    `MultiSelectModeService`'s reason — it needs `EditorService`, i.e. the whole service graph.
- **`EditorService.SaveInternal` is the only place `OperationBuffer.ResetDirty()` is called.** It used
  to be `EditorView.OnSaveClicked` and nothing else, so a save started from Quit, Play, a format
  change or the modal left `LevelDirtyService` saying clean while `OperationBuffer` still marked the
  node. One writer, one answer, whoever started the save.
- **The save button wears the dirty flag** (`EditorView`'s `save--dirty`, tinted `--color-warning` by
  `EditorStyle.uss`). `LevelDirtyService.IsDirty` had existed since it was written with nothing
  drawing it, so the modal was the first time an author heard there was anything to lose. Pushed from
  `Changed` **and** read back on build, since the service outlives this view.
- `EditorPanelsService` — single source of truth for left/right/bottom panel open state + which tab
  each is on + whether the two full-screen settings screens are up; also computes `PlayData`'s
  loop range (local-object loop vs. whole-level loop) every tick.
  **A right-panel tab is hidden while its own placeholder is showing** (`UpdateRightTabAvailability`,
  polled with the rest): the five inspector tabs are empty independently and often all at once, and a
  tab that costs a click to discover it has nothing is worse than no tab. The condition is read off
  each tab's placeholder element rather than re-derived, so the tab and its content can never
  disagree — the owning view stays the only thing that decides. All five empty hides the `TabView`
  itself behind one "No inspectors" (`right-panel-placeholder`), and a selection that empties the
  *current* tab moves it to the first tab that has something. Tab headers are reached by USS class
  (`unity-tab__header`) since a `Tab`'s header is not inside the `Tab`; a count mismatch there logs
  once and leaves every tab visible rather than guessing. The panel frame it sizes is
  **nested, not a flat row**: `container` is `[main-panel, right-panel]`, `main-panel` is
  `[top-panel, bottom-panel]`, `top-panel` is `[left-panel, container-panel]` — so the bottom panel
  runs under the left one and is narrowed only by the right one, while the left one is shortened by
  the bottom one. The share math is `Utils/PanelLayoutMath`; this service only assigns the results,
  and it assigns them to **`style.flexGrow`, never to `style.width`/`style.height`** — every element
  in the frame is authored `flex-basis: 0` / `min-width: 0` / `min-height: 0` so the ratios are the
  only thing sizing it. Read that file's header comment before touching either side: it covers the
  left panel's rescale and, more importantly, why a percentage cannot be used here (two flex levels
  deep it stops resolving, `bottom-panel` falls back to its content height, and the timelines
  silently draw nothing while their tab headers, buttons and scrollbars all still look fine).
  **A panel is a WIDTH now, not a bool**, and one handle per panel is its whole chrome. There used
  to be two buttons each — a floating arrow while closed, an X inside the panel while open, swapped
  by `display` — and that is exactly what made a swipe impossible: the element a gesture holds on to
  may not stop existing halfway through it. `left-panel-handle`/`right-panel-handle`/
  `bottom-panel-handle` are always present, and four things about them are decisions:
  - **They ride the panel's own edge, and three of them get there differently.** The right handle
    sits at `right: 0` of `top-panel`, which IS where the right panel begins, and the bottom one
    lives in the fixed `timeline-panel` strip, which rides on top of the bottom panel — both track
    the boundary by LAYOUT, with nothing written per frame. Only the left panel's edge is interior
    to `top-panel`, so that one takes `PanelLayoutMath`'s own resolved share as a percentage. The
    two horizontal handles live in `panel-handles`, an inset overlay declared as `top-panel`'s LAST
    child: UI Toolkit has no z-index, so painting over `container-panel` is hierarchy order or
    nothing.
  - **A drag is clamped into `[0, Max]` and a release decides**, both in `Utils/PanelSwipeMath`
    (pure, `Tests/PanelSwipeMathTests`). **A panel may REST closed or anywhere in [Min, Max], and
    nowhere else**, and **Min IS the panel's ordinary width** — each of the three is the narrowest
    its own layout survives, so anything under it breaks that panel's content rather than making it
    smaller. All nine numbers are authored in `EditorSettings.asset`, Min DUPLICATING the width on
    purpose so an author sees and moves them together; the `flex-grow` values in `EditorScreen.uxml`
    are a reference for whoever opens that file and never the real ones. Duplication is what
    `ShippedRanges_*` exist for — they read the ASSET rather than a fresh instance, since its numbers
    are not the code defaults (the right panel is 40 there against a default of 25), and drift
    between the two is the one failure this leaves: a Min under the width parks a panel narrower
    than its layout survives, a Max under it leaves no legal open width at all. `PanelsGroup` orders
    them on read as a last resort, degrading either case to "no headroom" — which is what the left
    panel is anyway, its width being what the rest of the editor was laid out against.
  - **What lies under Min is therefore the band between closed and open**, not a narrower panel: a
    swipe crosses it freely and may not be left in it, so a release there settles on whichever end
    is NEARER (ties open). One gesture still shuts a panel, and one that got most of the way opens
    it fully instead of collapsing. Above Min the width the author let go at is what stays, and it
    is session state — never written back to the asset.
  - **The arrow's angle is measured against MIN** — not against Max. The panel has two stable
    states, so the arrow has two stable angles: 0° closed, 180° at Min and at every width past it,
    sweeping between them only across that band. A partial angle therefore means a gesture is in
    progress and nothing else; measured against anything wider, a panel resting at Min sat
    half-turned and read as "partly open", which is not a state it has.
  - **A click animates, everything else does not.** `SetPanelOpen` from a keybinding, from Minimize
    All or from a tab auto-opening its panel is instant — the animation narrates the author's own
    gesture, and a panel appearing because a keyframe was selected has no gesture behind it.
  - **The transitions are a type of their own** (`Utils/PanelSwipeState`, `Tests/PanelSwipeStateTests`)
    because this is where the feature has already gone wrong once and none of it is reachable from
    EditMode inside a service that needs a `VisualElement` to construct. Two traps live there, both
    pinned by tests: **`Dragging` is raised by MOVEMENT, never by the press** (only a swipe is ever
    released, so a flag raised on the press stays up for good after a click — and `Step` refuses to
    animate a panel the finger is holding, so the click set a target nothing walked toward), and
    **the handle OWNS THE POINTER, which is why `BindHandle` removes the Button's `Clickable`**
    (`Utils/PanelSwipeHandle`). Sharing it with that manipulator broke this twice: it captures on
    pointer-down, so the handle's own second capture made UI Toolkit announce the first as lost — a
    `PointerCaptureOutEvent` one event after the press, correctly read as "someone took this from
    me", after which every move was ignored and a handle could be clicked but never dragged — and it
    releases on pointer-up BEFORE a callback registered after it is reached, so the capture-out
    arrived while the gesture was still being decided. `.btn1` styles `:hover` and `:focus`, both of
    which the element answers by itself, and no `:active`, so removing the manipulator costs nothing.
  - **The handle's own transitions are turned off** (`EditorStyle.uss`' `#container .panel-handle`).
    `.btn1` sets a `transition-duration` and no `transition-property`, which means ALL of them, so
    the handle's `left` and its `rotate` each eased over 0.15s while the panel they describe moved
    that same frame: the handle trailed the panel edge on a click and lagged the finger on a swipe.
    Naming the three colour properties keeps the hover fade. Both are ANIMATED ALREADY, by the
    service, and a second easing on top of an animation is not a slower animation but a wrong one.
  - **A swiped width lives as long as `EditorScope` does** — it is state on this service and nothing
    writes it to disk, so it survives closing and reopening a panel, Minimize All, and loading
    another level, and it is gone when the editor screen is.
- `SelectionSummaryService` — the one selection control every surface shows: its label
  (`Select (N)` / `No Selection`), its checked state and its action. See "Input ownership and the
  context menu" below; nothing else may format that label or decide what pressing it does.
- `ReferenceNameService` — what a reference is CALLED, for every field that holds one (shape,
  collider, texture, font, audio, theme, effect, prefab, object). It replaced `Utils/ReferenceLabels`,
  which printed the raw id on the grounds that a name can be missing, duplicated or renamed while the
  id is what the file stores — true, and the wrong trade for a BUTTON: an id is what a bug report is
  matched against, not what an author recognises, and the picker that fills the field lists names.
  **The id is the FALLBACK, never the value**, so a resource with no resolvable name still shows one
  thing that identifies it, and nothing here ever returns an empty string. Every lookup delegates to
  whichever helper already owns that domain's naming (`ShapePreviewUtils.TryGetName`,
  `SearchResourceTitles`, `ThemeDisplayUtils.TryGetName`), which is what keeps a picker cell and the
  button that opened it from disagreeing. `ShapePreviewUtils.GetDisplayName` stays the PICKER CELL's
  call — its `(unnamed)`/`(missing)` answers are readable only next to the preview drawn beside them
  — and `TryGetName` is the same two lookups without them. Every dependency may be null, since
  `GeneratorFormBuilder` is constructed without registries in an EditMode test.

- `PingSelectionService` — the **Ping** action (`ping`, the input-panel button beside `camera`, and
  the `Ping Selection` command): "show me this object", on all three surfaces at once. The viewport is
  framed on it (`EditorInputCameraView.FocusRect` — `CameraMath.CalculateContainHeightViewport` plus
  the same zoom clamp every pan/pinch obeys, so a zero-sized object cannot ask for an orthographic
  size of 0), and the timeline and the hierarchy are reached through `SelectionRevealService.Reveal`
  rather than by subscribing to either of them — one channel, so the two can never disagree about a
  ping. **It frames into `input-panel`, not into the screen** — see "Framing into the panel, not the
  screen" below; the `camera` button beside it takes the same route.
  Two decisions worth keeping: the walk order is REMEMBERED (`Utils/PingCycle`, sorted by `ObjectId`
  so it does not depend on a `NativeHashSet`'s bucket layout) and invalidated from
  `SelectionService.OnChanged` alone — pressing Ping repeatedly walks a multi-selection, and only
  touching the selection may start that walk over, which is why the cursor cannot be derived per
  press. And an object outside the current frame is SKIPPED, never dropped from the order: it is
  still selected and comes back when the playhead reaches its span, so removing it would renumber
  the walk on every frame change. `CanPing` (what the button's enabled state polls) therefore asks
  about the selection, not about the frame.
- `DeleteSelectionService` — carries out the global Delete keybinding. WHICH domains one press
  reaches is `EditorInputRoles.ResolveDeleteTargets`' answer (keyframes outrank the objects owning
  them); this service only executes it, one `TryDeleteXxx` per returned flag.
- `ClipboardService` — Ctrl+C/Ctrl+V/Ctrl+D plus the toolbar's own Copy/Paste buttons.
  **A PASTE is routed by the ACTIVE TIMELINE, a COPY by the SELECTION**, and the asymmetry is the
  design rather than an oversight: a paste has to land *somewhere* and the only honest answer is the
  timeline the author is looking at, while a copy has a source, so it takes a Delete-style
  most-specific answer (`EditorInputRoles.ResolveCopyDomain` — the active tab wins whenever it has
  something of its own, and the chain answers only when it does not; Prefab Mode takes level objects
  out of that chain entirely, since `SelectionService` is a no-op there and whatever it still holds
  is the selection from before the template was opened). Reading the tab for BOTH is what made
  `Ctrl+C` on an object selected while the Local tab was open copy nothing at all. `Ctrl+D` resolves
  the same way, since its source is the selection too.
  Five tabs, five independent buffers — copied clips can never be pasted over keyframes, because a
  paste never leaves its own domain (the paste routing itself is
  `EditorInputRoles.ResolveClipboardDomain`; `Utils/ClipboardDomainPolicy` keeps everything about
  what a buffer HOLDS, and is extracted for the same reason the table is: `KeybindingsService`
  resolves its `InputAction`s at field-init, so the service itself is out of reach in EditMode). All five buffers live in ONE
  `BH.SDK.Models.Clipboard.ClipboardData`, which is also exactly what the modal serializes.
  Four things worth knowing before touching it:
  - **Buffers are session state, cleared on `PlayerService.LevelInitialized`** — every id, resource
    reference and frame number in them is answered by the level that was open when they were filled.
  - **`Ctrl+D` writes to no buffer**: it is a copy and a paste of the same snapshot, and clobbering
    what the author copied earlier is the surprise every other editor avoids by keeping the two apart.
  - **A keyframe's `Frame` is local to its owner's span**, so a keyframe paste converts the playhead
    per owner; whole objects and audio tracks take one shared offset instead, which is what keeps
    their authored spacing. Layers move the same way (`Core`'s `LayerMath.FindFreeLayerOffset`).
  - **There is no "paste every buffer at once", deliberately.** An import used to apply itself as
    well, which wrote into the level at whatever moment a button in a settings-shaped modal was
    pressed - and inside Prefab Mode half the sections could not legally land anyway, since one
    group pins one `IObjectScope` (`EditorExtensions.PinScope`). `ReplaceAll` fills the buffers and
    stops; a paste always goes through the active timeline. Don't reintroduce a `PasteAll`.
  - A keyframe whose owner is gone, or whose target frame is out of range or already taken, is
    skipped and counted, with **one** message at the end - `RuleCollectionUnique(Frame)` is why the
    taken-frame case cannot just overwrite.
  - **Every outcome goes through one `Report`**, which emits a `ClipboardReport` (`Models/`) on
    `Reported` and additionally writes to `UserLogger` **only for problems** - an ordinary Ctrl+C
    succeeding is not console-worthy, but it is exactly what the modal exists to show. Within one
    operation a problem outranks the summary that follows it (`BeginOperation`/`ReportOutcome`): a
    paste that placed most of its keyframes and skipped three is a partial success, and "Pasted into
    Local." arriving last would bury the only half the author can act on.
- `PrefabModeService` — enters/exits **Prefab Mode**: editing a `Prefab` template's content. Doesn't
  build a synthetic `Level` or an isolated undo
  stack — it just repoints `GameData.ActiveObjectScope`/`ActivePrefabId` at the `Prefab`
  (see `Services.Shared`'s `GameData` "Prefab Mode surface" and `GameEditor`'s "Prefab Mode /
  `TargetScope`" section), so every existing operation/view keeps working unmodified. Selection is
  cleared on both `EnterPrefabMode`/`ExitPrefabMode` rather than saved/restored. Nested Prefab Mode
  (editing a nested placement's own template while already inside another Prefab Mode session) isn't
  supported — `CanEnter` refuses to re-enter while already active rather than silently losing the
  outer context.
  **A `PrefabId` is the whole entry condition; a placement is not part of it.** There are two ways
  in — through a placed `PrefabObject` (`InspectorPrefabView`'s "Edit Prefab", `InspectorRectView`'s
  "Open Parent Prefab"), which remembers it as `ActivePlacement` **for labelling only**, and
  `EnterPrefabMode(PrefabId)` straight off the resource list (`LevelPrefabsView`'s per-row "Edit"),
  which leaves `ActivePlacement` null. The second exists because a template referenced by ZERO
  placements is ordinary editable content — Prefab Mode derives its range from
  `Prefab.FrameDuration` and never reads a placement's `Span` — and because a template placed only
  INSIDE another template was otherwise unreachable: its one placement lives in a scope that can be
  opened only by entering Prefab Mode first, which `CanEnter` refuses.
  **Anything reading `ActivePlacement` must therefore null-check it while `IsActive` is true.** Two
  places do: `InspectorPrefabView`'s "am I the one being edited" comparison, and
  `Utils/EditorFrameUtils`, which answers the template's **first frame** rather than the level's
  playhead when there is no placement to convert through — the level's clock means nothing in a
  template's own time, and handing it over dropped created/pasted objects past the template's own
  `FrameDuration`.
- `PrefabFlattenService` — **the only place a placement is flattened from**, and the reason is that
  three surfaces offer it: the inspector's "Flatten Prefab" button, the hierarchy row's context menu
  and the command palette's `cmd_editor_flatten-prefab`. Each asks the same three questions — is this
  a placement the author may flatten, how many objects lose the link, did they confirm — and three
  copies of that answer is three chances for one to offer a flatten `OpLevelObjectPrefabFlatten` then
  refuses. `CanFlatten` excludes a placement that is itself another placement's materialized copy
  (`PrefabMaterializer.TryFindOwningPlacement`), matching the operation's own refusal.
  **The confirmation is not because flattening is destructive** — it deletes nothing, keeps the
  template and is one undo step — **but because it is invisible**: the level looks pixel-identical
  afterwards, so an accidental press is discovered much later, when a template edit stops reaching a
  placement that no longer exists. It goes through the app-wide `DangerousActionView`, which must
  never be `AddChild`ed (see `EditorView`'s own header). A multi-selection is ONE confirmation and
  one `ExecuteForEach` group, which is why the inspector button does not use `ExecuteForAll` like
  every other button on that view.
- `RawEditService` — the **Raw** tab's session, and deliberately `LevelRulesService`'s shape exactly
  (read that one first; every trap it documents applies here). Three states: `ReadOnly` (the tree reads
  the live model, nothing here has touched it), `Preparing` (a draft copy is being taken off the main
  thread — legal because the SDK assembly is `noEngineReferences`, so the model is plain managed data),
  `Editing` (every write lands on the draft; playback, selection and the undo stack all keep working).
  Out via `Apply` — one `OpLevelRawEdit` carrying the whole batch — or `Discard`. Blocked in Prefab Mode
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
    session — and cancels a copy still in flight rather than adopting one born stale.
  - After a commit it reports a resource-id drift to `UserLogger` as **information, not a warning about
    the data**: `AddLevel` does not rebuild `RegistryManager`, so textures/fonts/audio keep resolving
    against ids the level no longer uses until a reload. See `GameEditor`'s `LevelSnapshotOperation`.
- **`EditorReadOnlyService` + `OperationHistoryJumpService` — the History tab's engine.** The tab
  (`ViewsUnmanaged/LevelHistoryView`) draws `GameEditor`'s `OperationGraph`; clicking a row walks the
  level to that node. Four decisions carry it:
  - **The walk runs ONE OPERATION PER FRAME** (`UseFrameBudget`, a `static readonly bool` to switch
    to a per-frame time budget instead — not a `const`, or the branch it is not taking is
    unreachable and CS0162 breaks the build in whichever position it is not currently in). Every step fires `UndoApplied`/`RedoApplied`, which reaches
    `PlayerService.ForceUpdate` through `EditorService`, so the level visibly re-simulates between
    steps and a jump reads as the level rewinding rather than as a freeze. It is also honest about
    the cost: `AnyApplied` has ~28 subscribers, several of which rebuild wholesale.
  - **The loop lives here and not in `LevelEditor` for a mechanical reason**: applying takes
    `ref LevelState`, and a `ref` parameter cannot cross an `await`. So the driver sits where
    `GameData` does and calls `EditorExtensions.TryStepJump(target, gameData)` once per frame —
    exactly the shape `EditorExtensions.Undo(editor, gameData)` already had.
  - **The editor goes READ-ONLY rather than being blocked.** A full-screen panel would hide the very
    thing being watched. The hard gate is `LevelEditor.IsLocked`, set by `EditorReadOnlyService`
    (sessions nest by counting, `LoadingScreenService`'s shape) — everything that writes passes
    through Execute/Undo/Redo, so one flag covers keybindings, the command palette and a gizmo drag
    committing on release. `EditorView` and `LevelSettingsView` only make the refusal VISIBLE, and
    they fold it into the existing writers rather than adding a second one (`UpdateUndoRedo`,
    `RefreshClipboardStatus`) — the trap `BusyButtonView`'s own `available` parameter exists to
    avoid. **`input-camera` and the transport stay enabled**: panning, zooming and scrubbing are what
    "still interactive" means here.
  - **The busy slot is held too**, which is what keeps `AutosaveService` (already checking `IsBusy`)
    from writing mid-walk and makes a concurrent Ctrl+S refuse silently. **Cancel is safe by
    construction**: every step lands on a real node, so a stopped walk is an ordinary position rather
    than a half-state — nothing is unwound.
- `AudioSelectionService` — `SelectionService`'s analog scoped to `AudioId`, drives
  `AudioTimelineView` and the Audio inspector tab.
- `MultiSelectModeService` — the multi-selection mode. **Ctrl is the only modifier**, everywhere:
  entered by Ctrl-clicking, or by pressing the one selection control with nothing selected
  (`SelectionSummaryService`, reachable from the toolbar and from every context menu), and
  every click policy asks its `AdditiveClick` rather than reading an `InputAction` itself (see
  `EditorInputRoles.ResolveSelectionClick`). Shift is
  deliberately not a second way in - UI Toolkit's `TreeView` already owns shift-click as RANGE
  select, and a modifier meaning "toggle this one" in five places and "take everything between" in
  a sixth is worse than one that means the same thing everywhere. The timelines used to read
  `ShiftAction` directly for this and no longer hold a `KeybindingsService` field at all.
  **Entering is part of every entry point, not just the touch one**: a modifier-click that only made
  itself additive without entering the mode built a multi-selection the toolbar never learned about,
  which was the one way the status button could disagree with what was actually selected.
  **`IsActive` and `IsMultiSelectNow` are different questions and must not be conflated.** `IsActive`
  is the mode itself; `IsMultiSelectNow` is whether it applies to the click happening *right now*,
  which under `GameEditorSettings.Selection.MultiRequiresHold` (default **on**) additionally needs Ctrl
  held at that instant. Releasing Ctrl turns the second false **without leaving the mode or clearing
  anything** - what was picked stays picked, only the next plain click replaces it; turning the
  setting OFF makes the mode apply on its own, so an ordinary click adds instead of replacing.
  **That setting lives in `UserSettings` (SDK's `GameEditorSettings`), not on the `EditorSettings`
  asset**, and is read live off `GameData` per query - it is a preference of the person editing, and
  it moved specifically so the author can find it (Settings > Game Editor) and change it without a
  rebuild. Don't reintroduce a `SerializeField` copy. A mode entered
  from the menu is `sticky` and ignores that option outright: a finger has no key to hold, so gating
  it there would leave touch entering a mode that never applies.
  **A hold no longer enters the mode by itself** - it opens the context menu (see that section
  below), whose one selection control starts the mode when nothing is selected. **Timeline items lost
  their hold entirely**: a finger resting on a clip is the beginning of a drag, and the hold fought
  it. What is left is the hierarchy's own (`Utils/LongPressGesture`, one per recycled row - a row is
  not draggable), and it carries the rule that makes a hold work on touch at all, in that helper's
  own header: **PointerLeave is never a cancel**, since an ancestor taking pointer capture makes a
  perfectly still finger produce one, which silently killed every hold.
  **It deliberately depends on nothing that can reach a selection service**: the chain runs
  `MultiSelectModeService` → `EditorInputCameraView` → `SelectionService` → `PrefabModeService`, so
  taking one here would close a VContainer cycle. The two rules that need selection state - leave
  the mode when nothing is selected, leave it when Prefab Mode opens - are wired from `EditorView`,
  which already holds every piece involved.
- `LevelThemesService`, `LevelEffectsService`, `LevelPrefabsService` — same shape as
  `LevelResourcesService`/`LevelCollidersService` below (add/remove/rename a resource, routed through
  `OperationPool`/`LevelEditor.Execute`), plus `AddFromLibrary`/`ExportToLibrary` bridging to the
  device-wide library services in `Services.Root` (`ThemeLibraryService`/`EffectLibraryService`/
  `PrefabLibraryService`). `LevelPrefabsService` differs from Theme/Effect/Shape: prefabs have no
  game-defined preset tier ("prefabs are always per-level authored data"), so `AddFromLibrary`/
  `ExportToLibrary` are its only bridge to reuse across levels. **`ExportToLibrary` takes no format
  argument** — all four read `GameEditorSettings.Serialization.ResourcesMode` themselves, since the wire
  format is one device-wide preference rather than a per-export decision. That is why the resource
  rows no longer carry an `export-format` dropdown each (four `Level*Item.uxml` templates and the
  four views' `== "Bson" ? Bson : Json` ternaries went with them — see `Core`'s
  `SerializationModeUtils` for why that shape was a bug waiting on a third enum member).
- `EditorAudioMuteService`, `EditorPostProcessingService` — tiny editor-preview-toggle services (mute
  all audio / force post-processing off while editing); both reset their `LevelPlayer` flag to the
  "on" default in `Dispose` so leaving the editor never leaves gameplay silently muted/PP-disabled.
- `EditorSoundService` — **the only thing that makes a sound on this screen**, and it says what an
  edit RESULTED in rather than that one happened: a save, a refusal, an undo or redo, a deletion,
  a mode change. The app-wide `UiSoundRouter` is silent for the whole editor scope
  (`UiSoundScale.Editor`) — no click, no hover, no open, no close — because an author meets these
  controls for hours and the same rate of feedback is fatigue. Undo/redo is additionally gated on
  `LevelEditor.IsLocked`, or a history-tree jump (one operation per frame) would be a comb rather
  than a sound. See root CLAUDE.md, "Interface sound".
- **The audio-preview pool is `Services.Shared`'s `AppAudioService` now**, registered in
  `RootScope`. `EditorAudioService` was that pool, owned by this scope; it was promoted whole
  (same `Play`/`Finished` contract, so `LevelAudiosView`/`InspectorAudioView`/`AudioSearchProvider`
  only changed a field type) so that the sound of leaving a screen can outlive the screen. A
  preview plays under `Audio.Game`, not the editor's own fader: it is the level's content.
- `EditorAvatarService`, `EditorCameraService` — the preview/test avatar and its camera used for
  in-editor playback; `EditorAvatarService` is this screen's `BaseAvatarService`
  (`Services.Root.Utils`) subclass, the sibling of `Services.Game`'s `GameAvatarService`. Its toggle
  (`editor-player-active`) is **also the input-ownership switch**: creating the avatar claims every
  viewport touch (see `EditorInputCameraView` above), emits `TouchOwnershipChanged` for `EditorView`'s
  on-screen notice, and drops the gizmo mode to `None` (gated by
  `GameEditorSettings.Player.ResetGizmos` — handles that cannot be grabbed are worse than no handles).
  The toggle's starting state is `GameEditorSettings.Player.ActiveDefault`, and it is **off on every
  platform** — the editor opens to edit, and on touch the avatar takes the whole viewport the moment it
  exists. It was seeded per platform into a fresh settings file once (desktop on, mobile off, by
  `RootEntryPoint` off an `InputPlatformRules` answer); one behaviour everywhere beat a free preview on
  a mouse, so both the seed and that rule are gone and the field is the author's own from the first
  launch. Claims are released on `Dispose`, same shape as the service's
  existing `ClaimKeys`/`OverrideHoldButton` pair.
  **The bot is one bool on this screen, deliberately.** `GameEditorSettings.Player.BotControl` is a
  toggle, not a `BotKind` picker, and `EditorAvatarService` maps it to `BotKind.Reflex` — a bot
  here is a way of watching the level you are editing play itself, so the only one that fits is the
  one that needs nothing prepared and survives a scrub. A baked bot has nothing to replay while the
  level changes under it, so a dropdown here would be an option with one correct answer. The launch
  screens (menu + the editor's own Play tab) are where a real `BotKind` is chosen, per run.
- `FileSystemService` — native OS file-picker/reveal-in-explorer wrapper, with TWO backends: the
  vendored Standalone File Browser on desktop and the Editor, and the Storage Access Framework on
  Android (through `Services.Shared`'s `NativeStorageProvider`). **Its one `IsSupported` became four
  capabilities** — `CanPickFile`/`CanPickFolder`/`CanSaveFile`, `CanRevealFolder` and
  `CanUseRawPaths` — because Android has the pickers and neither of the other two. **The pickers are
  `UniTask` on every platform** (SAF answers through an Activity result), and **what they return is
  not always a path**: on Android it is a `content://` uri, and the only thing allowed to open one is
  `Services.Shared`'s `PickedLocationStores`. Ask `CanUseRawPaths` before handing a picked location
  to anything that takes a path - `ABFolderService` is exactly that and is desktop-only because of
  it. See root CLAUDE.md, "Reaching the file system on Android".
- `LevelPackageService` — exporting the open level as a **package**: a folder, a `.tar.gz`, or
  either of those encrypted. It owns only the host's half — which folder the author picked and
  which thread the compression runs on; the format itself is the SDK's (`Services/Package`,
  `Services/Archive`, `Services/Crypto`), and root CLAUDE.md's "Level packages" section plus
  `docs/issues/PACKAGE_HISTORY.md` are the record. Import is the other direction and is **not** a
  service here: it is a level generator (`gen_level_package`), for the same reason the Afterbeat
  import is one.
- `ABFolderService` — reading and writing Afterbeat level folders on disk, i.e. the half of that
  interop the SDK deliberately cannot do (`Interop/AfterBeat` reads no files). The mapping itself
  lives in the SDK; this is the file IO around it.
- `LevelLogoService` — setting, clearing and reloading the open level's cover image.
- `FrameSpanContextService` — resolves the PARENT span an object's or audio track's own span is
  displayed and fitted against. One service rather than each view walking the scope itself, because
  "what is this span inside of" has one answer and three consumers (`FrameSpanView`, the inspector's
  span row, the timeline's clamping).
- `AudioDurationReader` — static, reads a song's length out of its container header instead of
  decoding it. **Never throws**: an unreadable song is a level that falls back, not an import that
  fails.
- The **search stack** — `Services/Search/` + `Models/Search/` + `Views/Search/`; see its own
  section below. (It replaced a single `ObjectSearchService`, which no longer exists.)
- `LevelResourcesService` / `LevelShapesService` — add/remove/reimport a single custom
  texture/font/audio/shape on the currently open level, keeping `GameData.Level.Resources` (the
  persisted model) and `RegistryManager` (in-memory registries) in sync, routed through
  `OperationPool`/`LevelEditor.Execute` for undo/redo.
- `GizmosModeService` / `GizmosOverlayService` / `GizmosInputService` /
  `GizmosModeKeybindingService` — the viewport drag-handle set; see "Viewport gizmos" below.
- `SelectionColliderOverlayService` / `ColliderViewModeService` / `ColliderOverlayService` — the two
  collider overlays; see "Seeing the colliders" below.
- `ReflexDebugOverlayService` — the bot's own overlay, `BaseInframeService`; see "What the bot
  sees" below. Not part of the gizmo/collider/grid mode set: it answers to four preferences on
  `GameEditorSettings.Player`, not to a viewport mode.
- `GridModeService` / `GridOverlayService` — the viewport grid's session toggle and its renderer;
  see "The viewport grid" below. Deliberately not folded into `GizmosModeService`: the grid is drawn
  whichever handle is active, and it is the one overlay that also answers an INPUT question (what a
  position drag snaps onto).
- `MarchingLinesPool` — shared "marching ants" dashed-line renderer both `InframeSelectionService`
  (object selection outline) and `InframeCameraRectService` (camera bounds overlay) build their
  overlays out of; owns the actual inframe render objects, callers only hold
  `MarchingLineChildrenHandle`s. Thickness and dash step are **per line**, which is what lets the
  selection border give its four edges four different ones.
- `InframeSelectionService` — the selection border, at a **constant on-screen weight**: it multiplies
  `EditorSettings.InframeSelectionLine[Thickness|StepLength]` by the camera's zoom (the same
  `orthographicSize / CameraDragViewportSettings.DefaultSize` factor gizmos and the grid use) and
  divides the selected object's own `scale` back out, per axis — the dashes are that object's
  CHILDREN, so `RectTransform2D.Apply` would otherwise multiply their weight by it. Its `size` is
  deliberately not divided out: the border has to describe the rect. Both settings therefore read as
  "how wide on screen at the default zoom", not "how wide in the level". The geometry is
  `Utils/SelectionBorderMath` (covered by `Tests/SelectionBorderMathTests`), including the
  `MaxDashesPerStrip` cap — zooming in shrinks the world-space step, so a level-sized object would
  otherwise be cut into unboundedly many dashes, each a real inframe object.

## Search (two surfaces, one engine)

**THE ENGINE LIVES IN `Services.Shared` NOW** - `Services/Shared/Search/` holds `SearchService`,
`SearchIndexService`, `SearchSourceRegistry`, the `ISearchSource`/`ISearchProvider` contracts, the
value types and the shared cell and filter bar. It moved so the menu's level browser could be
built on the same pipeline, and the one thing that had pinned it here was that
`SearchIndexService` subscribed to `LevelEditor.AnyApplied` and `PlayerService.LevelInitialized`
itself. It does not any more: the index is a passive store with a public invalidation API, and
`Services/Search/EditorSearchInvalidator.cs` is what drives it for a level being EDITED.
`SearchInvalidation` stayed here with it - translating a `LevelEditorOperation` into "which
domains are stale and which objects moved" is knowledge about the editor's operation set, and
what crosses the boundary is the ANSWER, never the question. `SearchService` likewise asks for an
`ISearchLimits` rather than for `EditorSettings`; `EditorSettings.SearchGroup` implements it.

What is still here: the eleven providers under `Services/Search/Sources/` (each reads a level
being edited), `SearchNavigationService`, `EditorCommand`/`EditorCommandIds`/`EditorCommandRegistry`,
`SearchPaletteMode`, `SearchPickerRequest`, `ThemeMatrixPreview`, and both surfaces
(`SearchPaletteView`, `SearchPickerView`). One query pipeline serves **three** surfaces, and what
separates them is not the search but what choosing a row DOES.

- **Content search** (`SearchPaletteView` in `SearchPaletteMode.Content`, the `search-content`
  button and Ctrl+F) — every object of the active scope plus every audio track. Choosing selects the
  thing and takes the playhead to it (`SearchNavigationService.GoToObject`/`GoToAudioTrack`).
- **Command search** (the same view in `SearchPaletteMode.Commands`, `search-commands` and
  Ctrl+Shift+P) — `EditorCommandRegistry` and nothing else. Choosing runs it.
- **The pickers** (`SearchPickerView`, one modal for nine domains) — locked to one domain by whoever
  opened it. Choosing hands a payload back to the caller; nothing in the editor moves.

Four things about the shape of this are decisions, and three of them are things that were REMOVED:

- **Two buttons, not one palette with a filter.** The author knows whether they want a thing or an
  action before they press anything; a single mixed list made them restate that as a typed prefix,
  in a ranking where a shape preset could outrank the object they were looking for. The `>`/`@`/`#`
  prefixes went with it - `SearchQueryParser` now knows only `:120` (a jump, which no button
  expresses) and the `tag:`/`!tag:` tokens.
- **Resources are in neither palette.** A resource is picked through the field that needs it, by a
  picker that knows what it is filling; "find a shape" answered with "here is the Level Settings tab
  it lives on" was never the question. The eight resource domains still exist - they are what the
  pickers search.
- **The game-defined/user-defined axis is a FILTER, never a rank.** `SearchOrigin` was removed
  outright once and came back as one thing only: two chips in a picker plus a word on the cell's
  badge. Nothing in `SearchService.IsBetter` reads it - each provider still numbers BOTH of its
  tiers with one running `SearchEntry.Order`, which is what keeps the game's own presets in front of
  an untouched picker. Adding a resource provider means remembering that counter *and* setting
  `origin:` on both tiers.
- **`SearchDomain` lost Marker, Beat and Keyframe.** The first two were reachable only from the
  mixed palette and are already navigable on the ruler they are drawn on. The third never had a
  source: a keyframe is a track plus a frame (`KeyId`) and `SearchPayload` holds one int **or** one
  Guid, so the payload has to grow before that domain means anything.

Four filter axes, and they are four because they answer four different questions:

- **Domain** - which collection an entry came from. One per entry, a mask per query, locked by a
  picker (`SearchQuery.LockedDomains`; a lock may only ever NARROW - see `SearchQueryParser`).
- **`SearchContentKind`** - which kind of level content it is (the five `ObjectType`s plus
  AudioTrack). Deliberately NOT the domain axis: a picker asking for an object asks for an object,
  not for a subtype, while content search asks exactly the other question. Only
  `ObjectSearchProvider` and `AudioTrackSearchProvider` answer it; everything else leaves it `None`,
  and a NARROWED mask drops a `None` - outside the question, not the zeroth answer to it, the same
  rule `SpanFilter` applies to an entry with no span.
- **`SearchOrigin`** - whose resource it is: `Game`, `Level` or `Library`, two-state per chip like
  the kinds (all on, narrow by switching one off; switching the last off turns them all back on).
  Set by the eight resource providers alone; a narrowed mask drops a `None` entry, the same rule as
  above. The chips **and the badge** are offered only where `ISearchProvider.OfferedOrigins` holds
  MORE THAN ONE tier - `SearchFilterBar` hides a group of fewer than two chips, and
  `BaseSearchProvider.OriginBadge` blanks the badge under the same condition, so "Level" never
  appears on every row of a domain that has nothing else. That test counts BITS rather than
  comparing against `SearchOriginMask.All`, which is the one thing the third tier broke: a domain
  offering two of three tiers is exactly the prefab case. **A provider therefore names its tiers
  explicitly** (`Game | Level`) - the five that used to declare `All` would otherwise have started
  offering a Library chip that empties their list. A one-tier domain declares its real tier
  (`Texture` → `Level`, `Ease` → `Game`) rather than `None`: the day the game ships a texture of its
  own, that one line is the whole change. Neither palette offers it - neither searches a resource.
- **`Library` is the one tier whose entries are not in the level, and picking one IMPORTS it.**
  Only `SearchDomain.Prefab` offers it today (`PrefabSearchProvider` + `Services.Root`'s
  `PrefabLibraryService`, read once per session through `EnsureFetched` and re-read when
  `EditorSearchInvalidator` sees `EntriesUpdated`); the tier merge itself is
  `Utils/PrefabSearchEntries`, kept out of the provider so it is testable with no disk behind it,
  and an id present in both tiers yields ONE row, the level's. **A caller that offers this domain
  must stage the import in the same undo step as its own edit** - `LevelPrefabsService
  .TryStageFromLibrary` puts an `OpLevelAddPrefabResource` into an open `GroupBuilder` - or it
  writes a `PrefabId` the level cannot resolve. The two callers are `InspectorPrefabView
  .OnPrefabPicked` and `EditorView.PlacePrefab`; the other three device libraries (shapes, themes,
  effects) still go through their own `*LibraryBrowserView` modal and offer no Library tier yet.
- **`SearchTag`** - what state it is in, three-state per chip (off / require / exclude). `InFrame`
  and `Disabled` are resolved per query rather than indexed (`ISearchLiveTagSource`) - baking
  "is it in the frame being simulated" would invalidate the index on every tick of playback. Four
  declared tags (`Unused`, `HasOverrides`, `Opaque`, `Transparent`) are set by nothing yet and so are
  offered by nothing: a chip that can only ever empty the list reads as the search being broken.

**The shape picker has a fourth axis of its own** (`ShapeFacetFilter` + `Views/Search/ShapeFacetBar`),
and it exists because 497 built-in shapes is the only collection here big enough that typing a name
is not always the fastest way in. Four buttons - Form, Sector, Thickness, Invert - each CYCLING
through its values, Shift stepping back; thirty chips would have taken the room the grid needs.
Every option list is enumerated from `ShapeCatalogService`, never written out, which is the whole
point of an id that IS its parameters: a new form or thickness rung appears in the button on its own.
Slice and Variant are one control because a variant only means anything for a quarter. A composite
(level-authored) shape decodes to nothing, so it survives an unset filter and no other - and the
decode lives in `ShapeSearchProvider` (`ISearchScopedFilter`), never in `SearchQuery`, which stays
pure enough to test against the whole catalogue without a level.

`SearchFilterBar` builds its chips **per opening** (`Configure(kinds, tags)`) rather than drawing
everything it knows while each surface hides what does not apply - that is what replaced the old
`SetDomainsVisible`, and what keeps an unanswerable filter off every surface at once.

Indexing: `SearchIndexService` keeps one collected list per domain, rebuilt whole when dirty and
PATCHED by id for objects alone (`IPatchableSearchSource`) - a rename on a level near
`LevelRules.MaxObjects` cannot afford 262k entries. A patch is a RE-READ, never a delta, so a delete,
an undone creation and a redone one are one case. `SearchInvalidation` maps an applied operation to
what went stale; an operation it does not recognise dirties `Content`, which is coarse and never
wrong. Since nothing indexes a keyframe, the keyframe families now invalidate **nothing** (the audio
one still dirties `AudioTrack`, conservatively - its row is built from the `LevelTrack`).

## Timeline tools (Selection / Trim / Blade + snapping)

Every timeline tab carries its own copy of one button row (`timeline-buttons`) and one frame readout
(`timeline-time`). Both are wired in `BaseTimelineView`, so a concrete timeline only says what it
supports.

- **The button row costs no vertical space**: it is `position: absolute; bottom: 100%; right: 0`
  inside its own `Tab`, i.e. parked in the `TabView`'s header strip, to the right of the tab labels,
  laid out `row-reverse` (so the leftmost button on screen is the last one in the UXML).
  `bottom: 100%` rather than a negative pixel `top` so it tracks the header's real height instead of
  a number that goes stale with the font size. It is still a **sibling** of the timeline body, so a
  view swapping the body for a placeholder hides it explicitly (`SetChromeVisible`).
- **The header strip is a STYLE, and all three panels share it.** Buttons here are the same 50px as
  the transport's own `toggle-play`, which does not fit a default tab header, so
  `UXML/Editor/EditorStyle.uss` gives `.tabview1 .unity-tab__header` a `min-height` — the per-screen
  sheet rather than the shared `Style.uss`, since the number is this screen's. A `Tab`'s header is
  not inside the `Tab` (it lives in the `TabView`'s header container) so it cannot be authored
  inline in the UXML, but that makes it a stylesheet's job, **not** code's: an earlier version
  wrote the height from `EditorPanelsService` per `Tick` and is gone. The left/right panels' own
  close buttons live in that same band (`position: absolute; top: 5px; right: 0`, 50px), which is
  the other half of why all three strips take one height — a strip taller in one panel than in the
  others reads as a misalignment, not a feature.
- **The strip SCROLLS, and the tool buttons are reserved out of it** (`Utils/TabHeaderScroll`, built
  once per TabView in `EditorPanelsService.Initialize`). Two questions, kept apart: the buttons win,
  as a right margin MEASURED off the active tab's own overlay (the block holds a different count per
  tab and `--size-editor-tool-strip` moves, so a written-down number would go stale) - and only the
  active tab is laid out at all, every other `Tab` being `display: none`, which is what makes one
  measurement enough. The tabs then scroll in what is left. UI Toolkit's own overflow answer is a
  pair of 24px `RepeatButton` arrows pinned to the ends of the strip (`unity-tab-view__next-button`),
  which is exactly where the tool buttons sit and is no phone target either way; `Style.uss` hides
  them for `.tabview1` and a real ScrollView wrapping the header container replaces them. Unity's own
  scrolling is not fought for it - with the pair never clicked, the transform it animates stays at
  zero (measured). The left and right panels take the scrolling half and name no overlay.
- **A tab that supports only Selection carries no tool buttons at all** (Local) — a radio group of
  one explains nothing and costs a slot. `SupportedModes` is what actually makes such a timeline
  ignore a global Trim/Blade; the missing buttons only follow from it.
- **Events is the exception, and it is why `TimelineItemsDrawer.SpanToolsAllowed` exists.** Its Beat
  lane holds real clips while its other 27 lanes hold keyframe points, so a per-TIMELINE mask cannot
  answer whether Trim/Blade apply — the per-ITEM veto does, latched at pointer-down alongside the
  mode itself, and a vetoed item degrades to Selection rather than refusing the gesture (the author
  keeps click-to-select on every lane whichever tool is active). Its sibling `ItemClass` is what lets
  one drawer render both kinds out of one template and one pool: beat items take
  `.timeline-beat-item` (`EditorStyle.uss`), which drops the point icon and gives them a CLIP's
  hover/`:checked` border instead of a point's icon tint — a point shows selection by tinting an icon
  this element does not have. Those selectors carry both classes (`.timeline-point.timeline-beat-item`)
  so they cannot tie with `TimelineStyle.uss`'s own `.timeline-point` rules and lose on sheet order,
  and `GetItemTint` deliberately returns **null** for a beat item: the grid's lines already carry the
  segment's colour, and an inline colour outranks any `:checked` rule, which is precisely what made a
  selected segment look unselected.
- **A keyframe point keeps its size in PIXELS, not in frames** (`TimelineItemsDrawer.PointWidthPx`
  + its per-item `IsPointItem`, math in `Utils/TimelineItemGeometry`). A point is one frame wide in
  the segment tree, which is what keeps every query, snap and drag delta in frames - but drawing it
  one frame wide made the marker sub-pixel and unclickable zoomed out and a stretched bar zoomed in.
  The pinned box is CENTERED on the item's frame-space centre, so the marker never drifts off the
  frame it stands for, and the hit test is padded by exactly half that width and then measured
  against the box each candidate is actually DRAWN in - a widened query only offers more candidates,
  it never resolves a click onto something the author cannot see under the cursor (nearest centre
  wins, since zoomed far enough out several markers genuinely overlap). Events pins its keyframe
  lanes alone: its Beat lane holds real spans, which are still sized in frames. Same reasoning as
  `InframeSelectionService`'s constant on-screen line weight - a handle's job is to be grabbable.
- **There is no "focus the playhead" button.** Pressing the frame readout centres the viewport on
  the playhead, holding it keeps the view following (`ConfigData.focusMarkerHoldDelay` before the
  follow engages). A number that already means the playhead needs no icon beside it to say so. The
  readout is a plain `Label` in a plain container — no `Clickable`, hence no `ClickEvent`: the tap is
  resolved from `PointerDown`/`PointerUp` with a pointer capture, and the follow schedule lives on
  `Root` because the box itself sits inside the body a placeholder swaps out.

- **The mode is global, the capability is per-timeline.** `Services/TimelineToolModeService` holds
  `ActiveMode` + `SnapEnabled` (session state, `GizmosModeService`'s shape exactly — not persisted,
  and deliberately not a `GameEditorSettings` field: it is the current tool, not a preference).
  Only one tab is visible at a time, so a per-tab mode would silently change under the cursor on a
  tab switch. What IS per-tab is `BaseTimelineView.SupportedModes` (`TimelineToolModeMask`), folded
  through `Resolve` into "unsupported behaves as Selection" — one tested rule instead of five
  guards. Level/Audio/Prefab support all three; Local/Events are Selection-only (their items are
  keyframe *points*, with no span to resize and no content to slip), and carry no tool buttons at
  all to match — only Snapping and Reset.
- **The drawer performs the gesture, the view commits it.** `TimelineItemsDrawer` latches the mode
  at pointer-down (`_dragMode` — a shortcut fired mid-drag must not retarget a running gesture),
  resolves the grab zone through `Utils/TimelineDragMath.ResolveEdge`, and emits one of
  `ItemsDragged` (Selection), `ItemEdgeDragged` / `ItemsSlipped` (Trim) or `ItemBladed` (Blade).
  Trim and Blade act on the clip **under the cursor**, not on the selection: a click has no second
  job in those modes. The edge preview is the one that writes `style.width` — a resize cannot be
  shown transform-only — and `ClearGesturePreview` restores it explicitly, because `Draw` only
  writes width when the scale or the data changed and `MarkDirty` would not undo it.
- **Snapping is pixel-radius, and candidates are collected once per gesture.**
  `Utils/TimelineSnapMath` (sorted candidates + binary search, `TrySnap`/`TrySnapSpan` where both
  edges of a moved span compete) plus `BaseTimelineView.CollectSnapFrames`, which each timeline
  extends with its own clip edges, the level's **markers**, the level's **beat grid** and its own
  bounds. `LocalTimelineView` converts every candidate into the bound object's
  span-LOCAL space, since that is what its own clips are drawn in. The threshold and the edge-handle
  width live on `EditorSettings` as plain fields, never inside a `*Drawer.Config` struct — a new
  field in one of those reads back as `0` out of every existing asset.
- **Beat snapping is a SECOND toggle, not more candidates under the magnet** (`timeline-beat-snap`,
  `TimelineToolModeService`, session state, off by default). The two answer different questions — the
  magnet lines content up with other CONTENT (clip edges, markers, the level's end), the beat grid
  lines it up with the MUSIC — and one button meaning both would let the nearer of two unrelated
  answers win a drag. It is **one toggle and no subdivision**: a division setting existed (1/1…1/8)
  and was removed, because what an author snaps to is the grid they can SEE — a finer invisible grid
  is not a snapping preference but a different grid, and anything finer than a beat is authored by
  changing the segment's own tempo. `Timelines/Utils/TimelineBeatBinding` is what each view owns: it
  rebuilds the grid (global for Level/Audio/Events, rebased into the bound span for Local —
  `TimelineBeatMath`, the beat twin of `TimelineMarkerMath`), feeds `BeatGridDrawer`, and contributes
  the snap candidates — so what is DRAWN and what a drag CATCHES come out of one collection instead
  of two that have to be kept in agreement. The grid stays visible while the toggle is off; only the
  pull goes away. **Two surfaces carry no such button, for opposite reasons**: the Prefab tab,
  because a template's timeline is its own time and unrelated to the level's music; and the Beat
  window's strip, because its whole subject IS the beat grid, so snapping a segment to it would
  be snapping it to itself. The toggle stays session state either way - only the button is absent.
- **What each gesture commits**: an edge drag → the existing `OpLevelObjectSpan`/
  `OpLevelAudioTrackSpan`/`OpLevelBeatSpan` (so a drag and a typed number in the inspector are one
  edit); a slip → `OpLevelObjectSlip` (new), `OpLevelAudioTrackOffsetTime`, or — on a beat segment —
  `OpLevelBeatOffset`, since the one thing a beat clip HAS inside its span is the grid's phase; a
  cut → `OpLevelObjectSplit` / `OpLevelAudioTrackSplit` / `OpLevelBeatSplit`. See `GameEditor`'s CLAUDE.md for why slip and split are
  operations of their own rather than groups of keyframe moves.
- **Trimming the start edge retimes the content, on purpose.** Keyframe frames are stored local to
  the span, so moving the in-point slides them against the clip. Compensating would make Trim's two
  gestures redundant — slip exists precisely to move content inside a span that stays put.
- **The `timeline-time` label reads the playhead through `Redraw`, never through
  `TimeArrowDrawer.CurrentFrameChanged`.** That channel is the user-edit one and stays silent for
  `SetFrameWithoutNotify`, which is the playback path — subscribing to it would freeze the number
  exactly while the level runs. `PrefabTimelineView` has no arrow at all and shows an em dash.

## The Beat window (`ViewsUnmanaged/BeatWindowView` + `Timelines/BeatTimelineView`)

The level's tempo map, authored in one place. `docs/issues/BEAT_HISTORY.md` is the design record;
what follows is the shape that shipped.

- **It replaced FOUR surfaces that never showed the whole of it**: a tapper and a segment list in
  the left panel (`BeatPanelView`, deleted), the segment's fields plus a SECOND tapper in the right
  inspector, the Beat lane on the Events timeline, and the snap toggles. The two tappers drew on
  ONE shared `BeatTapService` history and were never on screen together, so which of them a given
  moment allowed — and that they were the same taps at all — was discoverable from nowhere.
- **FULL SCREEN, and that is what LIFTS a recorded constraint rather than ignoring it.** The left
  panel's header argued a tapper could not be a modal: tapping means watching the playhead with
  nothing selected, and the result must not be hidden behind a window that has to be dismissed
  before it can be looked at. All of it is INSIDE the window now — the strip, the playhead, the
  waveform, the grid, the segments and a live readout of the take in progress — so there is nothing
  left behind it to look at.
- **The level keeps playing while it is open**, and that is a requirement rather than a leniency:
  taps taken on a stopped clock all land on one frame and describe no tempo at all
  (`BeatTapMath.TryFit` returns false). The picture is covered, the sound is not, and rhythm work
  needs the second one. The window carries its own transport for the same reason `GeneratorsView`
  needs none — without one the author could start a pass and never stop or rewind it without
  closing the thing they came for.
- **ONE tapper, BOTH destinations, side by side** — *Create from taps* and *Apply to selected* —
  with `Utils/BeatCommitPolicy` deciding which are live. Pure, so the rule the whole
  "self-explanatory" claim rests on is testable without a level, a panel or a tap
  (`Tests/BeatCommitPolicyTests`).
- **The take is previewed BEFORE it is committed** (`Timelines/Utils/BeatTapPreviewSource`): a
  readout of tempo, phase and mean error, plus a ghost grid on the strip. All four numbers were
  already in `BeatTapFit` and none were ever shown, so the only way to learn what a take was worth
  was to commit it, look, undo and tap again. The ghost is a SECOND `ITimelineBeatSource` rather
  than a mode of `TimelineBeatBinding`, and that split is the point: the binding also answers what
  a drag SNAPS to, and a provisional grid must never become a snap candidate. Its lines come from
  `TimelineBeatMath` over a one-element segment list, so "the ghost is exactly what you will get"
  is structural rather than a claim (`Tests/BeatTapPreviewSourceTests`).
- **`T` fires only while the window is open** (`BeatTapService.IsCapturing`, set on show/hide). The
  flag lives in the service rather than the subscription moving into the view, because the
  focused-text-field guard needs the panel root and splitting the two would restate it in a view.
- **The Events lane STAYS, and both surfaces drive the same `OpLevelBeat*` operations** — so an edit
  made on either is one entry in history and the other is simply a different view of it. Nudging a
  clip while looking at the camera keys it lines up with is what that lane is for. **No new
  operation was added for any of this.**
- **Entry points**: the `open-beat` toolbar button (a fourth row in the right-anchored group), the
  `Open Beat Grid` command, and `shift+t` (`ShortcutId.EditorBeatWindow`, beside `t`'s tap). Before
  this the feature had NO command-palette entry at all — `t` was the only way in that was not a tab.
- **Read-only** (the history walk) drops the commit buttons through the same policy and greys the
  field block; `LevelEditor.IsLocked` refuses the operations either way, but a field that accepts a
  number and silently drops it is worse than one that will not take it.
- **It sits OUTSIDE `#container`, and that costs it every rung until it is asked for.** The modals
  are declared as siblings of `#container` so they draw over it, and `EditorStyle.uss` scopes
  `.editor-tool`, `.editor-tool-row`, `.brief-status`, `.timeline-ruler-row`, the 58px strip rung
  and the transport scrubber's height to `#container` — so the window's play button, its strip's
  five tool buttons, its ruler row and its brief line all came up unsized, and its scrubber kept the
  shared 60px slider minimum and swallowed the whole transport band. `#beat-view` is listed beside
  `#container` on those rules for that reason; restating the numbers would be the literal Rule 6
  forbids. **This is the same trap the close-cross note in that sheet records**, and it is the first
  thing to check when anything in a new editor modal comes out the wrong size.
- The strip's floor is ADDED UP rather than guessed — its own `#timeline-buttons` row (58) plus the
  ruler (62) plus two lanes at `AudioLaneHeight` (64) plus the horizontal scroller. Under that it
  clips a lane and grows a vertical scrollbar over two rows.
- **Its layout is the one part of the window authored in `EditorStyle.uss` rather than inline**, and
  only the five properties that flip are: an inline `style=` beats every USS rule, so a property a
  `.portrait` block has to override cannot live on the element. In portrait the two columns become
  two bands and all three button pairs stack — *Create from taps* beside *Apply to selected* clips
  both at any width worth opening the window at, and a button whose label is cut cannot be told
  from a disabled one. **Nobody sees that on a phone**: the editor scope is locked horizontal, so
  what reaches those rules is a desktop window dragged narrower than it is tall.
- `Timelines/Utils/AudioWaveformPainter` was lifted out of `AudioTimelineView` when the strip grew
  an audio lane: two timelines now draw the same waveform for the same track, and that mapping is
  the inverse of `BuildAudioJob`'s — a hand-copied second version would be a second thing to keep
  in step with playback.

## Drawing a lot of clips (`TimelineItemsMesh` + `TimelineItemsDrawer.NeedsElement`)

A `VisualElement` per clip is a cost that grows with the LEVEL, and it is paid in a paused editor
with nothing moving: style resolution, a layout entry, a clipping context and a draw range, per
clip, per frame. A level whose objects are collapsed onto a handful of layers and frames — an
AfterBeat import's own shape — puts thousands of them on screen at once, which is where that stops
being affordable. **Two draw paths therefore share one drawer.**

- **`NeedsElement` is the whole rule**, and it is written as four reasons rather than one number: a
  POINT marker is an icon and the mesh draws flat rectangles; an AUDIO clip's waveform lives in a
  real element's `Content` slot; a SELECTED clip is always an element (which is what lets the mesh
  have no notion of selection at all, and keeps a drag preview writing to something that exists);
  and everything else needs an element only from `MinElementWidthPx` (8px) up — the width at which
  a clip stops having a body to grab between its two trim handles.
- **`TimelineItemsMesh` draws the rest as one mesh**, `MeshGenerationContext.Allocate` in batches of
  16 000 quads (the 65535-vertex cap `AudioWaveformElement`'s header already records). It gives up
  rounded corners, borders, `:hover`, `:checked` and the label — none of which mean anything at three
  pixels wide. Its fill is a custom USS property (`--item-fill`) rather than a literal, which is why
  `EditorScreen.uxml` references `TimelineStyle.uss` as well as the two item templates do: the
  element is built in code, so a sheet reaching it only through `CloneTree` would never apply.
- **Hit testing did not change and did not have to** — it was always a point query against the
  segment tree, never an element pick. So a mesh-drawn clip is still clickable, and clicking it
  selects it, at which point the next `Draw` gives it a real element with its selection border. That
  is also why `SetItemSelected` now marks the view dirty: selection decides which path an item takes.
- **The release pass moved AFTER the draw pass** for the same reason: "does this id need an element"
  is no longer answerable from the viewport query alone — a clip that merely got too small is still
  visible and still has to give its element up.
- **A label is a third threshold** (`MinLabelWidthPx`, 24px): under it the `Label` is
  `display: none`, which takes the text mesh, the shaping AND the per-item string build
  (`ITimelineItemsSource.GetItemText` allocates one) out of the case that produces thousands of clips
  at once. `ItemElement.TextStale` is what makes a label that was hidden write its text again.
- **A clip clips, its container rounds** — see `ItemElement`'s constructor. UI Toolkit clips a square
  element in the shader and a ROUNDED one with a stencil mask; the two used to be the same element,
  so every clip on screen was its own mask and broke the batch. `.timeline-item-clipper` takes the
  radius and the plate off the clipping element; the container carries both at identical bounds.
- **Snap candidates are COLLECTED then SEALED**, not inserted in order (`TimelineSnapMath`) — the
  sorted insert was quadratic in the object count and was paid at the start of every drag.
- **A rebuild REPLACES the spatial index in one call**, `BaseTimelineView.RebuildTimeline(items)`,
  and every one of the five timelines hands it its own `_items` dictionary — which is what that
  dictionary always held. It replaced `ClearTimeline()` (a `Dispose` + `new` of the whole native
  index) plus one `AddTimelineItem` per item (a sorted insert, so a tail shift each, plus a shift of
  every lane after one that outgrew its capacity). See `Shared`'s CLAUDE.md on `TimelineSegmentTree`
  for `Build`/`Clear`/`LaneMaxWidth`. `AddTimelineItem`/`RemoveTimelineItem` stay for the one
  incremental caller (`LevelTimelineView.UpdateTestItem`).
- **Anything allocated per rebuild is a field instead**, since a rebuild runs after every applied
  operation: `BaseTimelineView._rebuildBuffer` and `LevelTimelineView._spanResolveCache` both used
  to be `new`'d with one entry per object in the level, per edit.

## What a ruler counts in (`TimelineTimeFormat`)

Every timeline ruler and both playhead readouts spell a frame the way one setting asks -
`UserSettings.GameEditor.Timeline.TimeFormat` (SDK `TimelineTimeFormat`: `Frames`/`Timecode`/
`TimecodeFrames`/`BarsBeats`), default **`Frames`**, which is what the rulers always printed. It is
additive with a zero default, so no model generation moved and no migrator exists.

- **A format names the MAXIMUM detail a label may carry, never its exact text.** `Shared`'s
  `TimeTextFormatter` prints only the components that can differ between two neighbouring labels at
  the current step, so `TimecodeFrames` on a ruler stepping in whole seconds collapses into
  `Timecode` rather than spelling a column of `:00`. Every entry point therefore takes a step; a
  readout passes 1.
- **The step ladder follows the FORMAT** (`TimelineRulerMath.SelectMajorStep`). `Frames` keeps the
  1/2/5x10^k ladder; a time format takes **divisors of the framerate** below a second and whole
  seconds (1, 2, 5, 10, 15, 30, 60, ...) at or above one - which is what puts a label on a round
  fraction of a second instead of on frame 50 of 60. A framerate with no proper divisor at all (a
  prime) falls back to the plain ladder; a composite one that has simply run out of divisors takes
  a whole second.
- **The line step is DERIVED from the label step by dividing it** (`SelectMinorStep`, largest of
  ÷10/6/5/4/3/2 that still fits). While both drawers picked out of one ladder anchored to frame 0,
  two independent calls could not disagree about where a mark goes; a time ladder has no such
  property, so "every label sits on a line" is now true by construction. `FrameLinesDrawer.Config`
  therefore carries `minLabelSpacingPx` as well, falling back to its line spacing when an existing
  asset deserializes it as 0.
- **`BarsBeats` is not an arithmetic progression and answers with a LIST**
  (`TimelineBarIndex` + `TimelineBarRulerMath`, thinned by INDEX rather than by distance so the
  labels do not move as the viewport scrolls). Both ruler drawers read that one collection. A
  stretch the tempo map does not cover collects nothing and falls through to the time ruler, which
  is what keeps an unmapped intro readable; `PrefabTimelineView` gets no index at all, the same call
  its missing beat-snap button makes.
- **The transport's own readout (`time-panel`'s `time-label`) ignores the setting entirely** and is
  always timecode plus frames. It is the one readout attached to no ruler, and the one place that
  has to answer "where am I" with both halves at once - the time to hear the level against and the
  frame to address it by. A timeline's own `timeline-time-label` does follow its ruler, since it
  labels that ruler's own space.
- **A playhead readout never spells a bar** (`TimeTextFormatter.ForReadout`): it sits wherever the
  clock left it, so "11.3" would name the beat it is nearest rather than where it is.
- **`FrameUtils.ToTimeText` delegates here** and keeps its own `MM:SS.FF` shape through one
  parameter - the inspector's frame captions read that, and it is not the author's setting.
- Player-facing surface: Settings > Game Editor > Timeline, and a **secondary press on the
  transport's `time-label`**, which opens the same four as a context menu - it sets what the RULERS
  spell, not what that label spells, and hangs there because that is where an author is already
  looking at time. The left button on that label was already spoken for - a tap opens the numeric
  input window, a drag scrubs - and that window stays a FRAME field whatever a ruler spells, since
  it opens a number pad on a phone and a colon cannot be typed into one.

## Arrow-key navigation (the hierarchy, and all five timelines)

Two surfaces move their selection with the arrow keys, and they answer two different questions
because their content has two different shapes. Both exist because
`UIFocusUtils.DisableFocusNavigation` covers the whole editor panel: UI Toolkit's own collection
navigation runs on `NavigationMoveEvent`, which that swallows, so every arrow in this screen is
handled by hand.

- **A tree is a list, so the hierarchy navigates like one** (`FrameHierarchyView`, the same four
  moves `RawView` already had, and deliberately the same code shape): up/down walk the VISIBLE rows,
  right unfolds and then steps IN, left folds and then steps OUT. The parent is found by
  **indentation depth**, not by id — TreeView's "no parent" answer is a sentinel, and this tree's
  ids are `ObjectId`s, one of which (`Camera`) is `-1`. A keyboard move goes through the TreeView's
  own notifying `SetSelection`, so it reaches `SelectionService` exactly as a click does.
- **A timeline is a plane, so it navigates by direction** (`Timelines/Utils/TimelineNavigationMath`,
  driven from `BaseTimelineView`): a circle around the selected item's centre, cut into four by its
  diagonals, and the nearest centre inside the pressed cone wins. A diagonal belongs to BOTH cones it
  separates, so nothing is unreachable. Distances are measured in **unzoomed pixels**
  (`ConfigData.pixelsPerFrame`/`laneHeight`), never in frames and lanes: those are different units,
  and zoom scales both axes equally so it cancels out — the same press finds the same item at any
  zoom. Navigating from a multi-selection starts at its LEADING item along the press, so an arrow
  never steps back into the block the author can already see.
- **The base owns the keys, a concrete timeline owns three hooks**: `CollectNavigationItems` (what is
  drawn), `CollectNavigationOrigins` (what is selected) and `NavigateToItem` (put the selection
  there). Each timeline routes the last one into its own domain — objects, keyframes, audio tracks,
  beat segments, Prefab Mode's highlight — and **replaces** rather than toggles: an arrow can never
  mean "and this one too", and landing on something already selected must not clear it.
  `PrefabTimelineView` skips its virtual root row, where a click means "clear the highlight".
- **Focus is what routes the arrows, and nothing here is focusable by default — that has to be made
  so explicitly.** This is the bug the feature shipped with and the one thing to remember from this
  section: a UI Toolkit collection view does **not** take keyboard focus from a click, so a
  `KeyDownEvent` handler on a tab's root is simply never on the event's path and every arrow press
  silently does nothing. `RawView` has always made its own rows focusable for exactly this reason;
  `FrameHierarchyView` now does the same in `GetRow`, and `BaseTimelineView` makes its scroll body
  focusable and focuses it on pointer-down. The surface the author last clicked owns the arrows.
- **Focus follows the selected row inside the hierarchy** (`SelectIndex` → `GetRootElementForIndex`
  → `Focus`), because rows are recycled elements: the one holding focus can be scrolled away and
  rebound to another object, taking the keyboard with it. That in turn is why `OnFocusOut` ignores a
  focus move that stays INSIDE the tab — otherwise stepping between rows would clear the very
  highlight the selection still has (`FocusOutEvent.relatedTarget` answers it).
- **The arrows belong to the preview avatar while one exists**
  (`EditorInputRoles.ResolveTimelineNavigation`, the keyboard twin of the pointer rules that table
  already carries): `InputSystem_Actions` binds the arrows to `Move` alongside WASD, and
  `EditorAvatarService` deliberately keeps moving whatever holds focus — one press that walked the
  player across the canvas AND moved the selection on the timeline behind it belongs to neither.
  That is the only reason `BaseTimelineView` takes an `EditorAvatarService` at all; nothing else
  there reads it. The hierarchy and the raw editor carry no such guard, and the difference is
  focus: their arrows only act because the author clicked INTO them, which is a choice the avatar
  cannot be said to have made — a timeline answers on tab visibility alone, so it is the one that
  has to defer.
- **Scrolling follows by the minimum**, not by centring (`BaseTimelineView.ScrollIntoView`): stepping
  through neighbours that are already on screen must not drag the timeline out from under the author.
  `Focus`/`FocusLane` still centre, and still belong to the jumps that mean "go there" (the playhead
  readout, `TryFocusKey`, a scene-click's lane).

## "Select it here, see it there" (`SelectionRevealService`)

Picking an object in the frame hierarchy scrolls the level timeline to its clip, and picking a clip
scrolls the hierarchy to its row. One channel serves both directions rather than two wirings — they
are the same rule, and a channel every surface both feeds and listens to cannot develop a preferred
direction.

- **Revealing is a SCROLL, never a navigation.** No panel is opened, no tab is switched: a surface
  the author is not looking at is scrolled where it stands, so switching to it later shows the
  object already in view. Both sides only scroll, so the two directions cannot loop.
- **It is not `SelectionService.OnAdd`, and that is the whole reason the service exists.** That
  channel is the VISUAL one and deliberately re-fires for the entire selection on every
  `ReaffirmSelection`, i.e. after every operation — a reveal driven off it would drag every surface
  back onto the selection each time the author edited anything, including the surface they had just
  scrolled elsewhere on purpose. `SelectionRevealService` remembers what it has announced and
  forgets it on deselect, so only a genuinely NEW selection reveals.
- **A hidden surface remembers the request instead of dropping it.** A hidden subtree's layout is
  frozen (its viewport reads as `NaN`), so both consumers defer: `BaseTimelineView
  .RequestScrollIntoView` keeps the item until `CheckBecameVisible`, and the hierarchy keeps the
  `ObjectId` until its row exists AND the panel is up — the tree is rebuilt per simulated frame, so
  the row for an object may not exist yet on the frame the selection was made.
- **`Reveal(ObjectId)` is the one way past the "genuinely new" filter**, and it exists for Ping
  (`PingSelectionService`): asking to be shown an object that is already selected is exactly the
  repeat this service swallows. It pushes into the same channel rather than adding a second one.
- Consumers today are `LevelTimelineView` (clips) and `FrameHierarchyView` (rows). `LocalTimelineView`
  is deliberately not one — it shows the selected object's own tracks, so there is nothing in it to
  scroll TO — and Prefab Mode has its own highlight rather than a `SelectionService` selection.

## The viewport grid (`GridModeService` + `GridOverlayService` + `Utils/GridMath`)

Authoring aid, drawn in the viewport behind the level's own content: an infinite world-space grid
whose cell is one world unit at the default zoom. Like the gizmos it is made of ordinary inframe
render objects — nothing here is a Unity Editor gizmo — and like them it keeps drawing while
playback is paused (`BaseInframeService`).

- **The split between session and preference is the same one the gizmos already have.** Whether the
  lines are on screen right now is the current VIEW (`Services/GridModeService`, session state,
  toggled by `viewport-grid` in the input panel and by the `Toggle Viewport Grid` command). How the
  grid LOOKS when it is up, and where a session STARTS, describe how the author works, so those are
  remembered: `GameEditorSettings.Grid.ActiveDefault` (default **true**),
  `GameEditorSettings.Grid.Size` (default `1`, floored at `ValueRules.MinGridSize`) and
  `GameEditorSettings.Grid.Opacity` (default `0.25`, `[0,1]`) — all per-device `settings.json`, all
  edited in Settings > Game Editor.
- **`ActiveDefault` is read ONCE, in `GridModeService`'s constructor, and never polled** — which is
  what makes it a starting state rather than a second switch: pushed live, changing it in Settings
  with the editor open would reach over and undo whatever the author had just toggled. The preview
  player's own `ActiveDefault` is the same shape (`EditorAvatarService` reaches `SetActive` once at
  creation), and `EditorView` needed no change for either: it already builds the `viewport-grid`
  button's checked state from `_gridMode.Enabled`.
- **The CELL follows the zoom by whole DECADES, copying Unity's own scene grid**
  (`GridMath.ResolveLevels`): every 10x of zoom divides or multiplies it by ten, anchored so that
  `Grid.Size` is what the DEFAULT zoom shows — the same `CameraDragViewportSettings.DefaultSize`
  every on-screen size in this screen is stated against, so a level authored on a half-unit grid
  still opens on one. **Two neighbouring decades are drawn at once**, the coarse one whole and the
  fine one fading in as the author zooms toward it, which is the whole reason the transition is
  invisible: a single snapped step changes the entire viewport in one frame and reads as the grid
  breaking rather than subdividing. The fade reaches zero **before** the decade boundary
  (`FadeStart`/`FadeEnd`, 0.3 and 0.85 of a decade) — so nothing pops when the step finally moves,
  AND the expensive level, ten lines per coarse one, is never drawn while too faint to read. That
  second job is what bounds the object count: worst case is ~220 lines at the default cell size and
  a 16:9 viewport, inside the `ResourceSettings.InframeCapacity` reserve shared with the gizmos, the
  marching ants and the collider overlays.
- **A fine line whose index is a multiple of ten is SKIPPED** — a coarse one already draws it, and
  two lines in one place blend the colour twice, so every tenth line would read as brighter. The
  skip is conditional on the coarse level actually being drawn, or it would punch a hole every ten
  cells. What is left is exactly the Unity look: major lines whole, minor ones at the fade.
- **Virtualization is the rest of the implementation** (`Utils/GridMath`, `Tests/GridMathTests`): the
  grid is infinite and only its intersection with the camera rect exists as objects, so the line
  count follows the SCREEN and panning across ten thousand cells allocates nothing after the first
  frame. A line's world position is its index times the cell, never an accumulated sum. Past
  `EditorSettings.World.GridMaxLinesPerAxis` a LEVEL switches itself off rather than being thinned,
  and the two resolve **independently**: a viewport holding no coarse line at all is ordinary at a
  large authored cell, and dropping a readable fine level with it would be a bug — only both failing
  draws nothing. Within one level, one axis failing drops both — half a grid reads as a bug, not as
  a limit. With the decades that cap is a guard rather than the working limit; the cell follows the
  zoom, so the count stays in one order of magnitude however far the author travels.
- **The HUE is never authored: it is the inverse of the camera background of the CURRENT FRAME**
  (`LevelFrameState.FrameBackground`, the same value `EditorCameraService` paints the camera with),
  so a level animating its background carries the grid with it instead of letting it disappear into
  one. **The background's own ALPHA is dropped, never multiplied in** — a level fading its background
  out would otherwise fade the grid out with it, and a guide that vanishes while the content it
  guides is still on screen is worse than no guide; the alpha is `GridOpacity`, whole. The settings
  asset is left owning one number, the thickness, which scales with zoom exactly as a gizmo handle's
  does — a line that thickens as the author zooms in reads as content rather than as a guide.
- **Every line shares ONE layer** (`ValueRules.MinLayerGrid` = 1250, between the selection band and
  the gizmos), unlike every other overlay here, which spends a `LayerPolicy` slot per piece. Those
  need distinct layers because their pieces overlap in different colours; a grid's lines are one
  colour, so the only place ordering could show is a crossing, where both answers look identical.
  The band itself is the point: above every authored layer (the grid is a backdrop for content),
  below the handles dragged across it.
- **Snapping: the magnet stays the switch, the grid only sets the STEP** — and the step is **half a
  cell** (`GridMath.SnapStep`). An author lines content up on the intersections and on the cell
  centres in equal measure, and a full-cell step makes whichever of the two the object did not start
  on unreachable. **The cell is the one the zoom resolved**, and which of the two decades it is is
  `Levels.SnapCell`'s answer: the fine one while it still reads as a grid, the coarse one once it
  has faded past `SnapVisibilityThreshold` (half) — snapping to lines the author cannot see is the
  same defect as ignoring lines they can, the other way up. `GizmosInputService` resolves it through
  the same pure `ResolveLevels` rather than reading `GridOverlayService`, so the two cannot disagree
  and neither is a frame stale. Only `GizmosMode.Position` is affected; rotation/scale/anchor steps keep their
  `EditorSettings.GizmosSnapConfig` constants, which is also what applies to position with the grid
  switched off.

## Seeing the colliders (`SelectionColliderOverlayService`, `ColliderViewModeService` +
`ColliderOverlayService`, `Utils/ColliderOverlayMath`)

A `ShapeObject`'s hitbox is its `ColliderId`, an id that need not agree with what it draws — the
selection border shows the object's RECT and says nothing about it, so before this nothing in the
editor could answer "where is the collider". Two overlays answer it, both made of ordinary inframe
render objects like the grid and the gizmos, and both drawing while playback is paused.

- **Per selection** (`SelectionColliderOverlayService`): the collider of every selected object, at
  the louder of the two opacities. **Off by default**, behind the one preference here that starts
  false — `GameEditorSettings.Selection.PreviewColliderOnSelect` (Settings > Game Editor). It is a preference
  rather than a session toggle for `GridSize`'s reason (it describes how the author works), and it
  starts off because the fill covers the object they have just picked and are about to work on.
- **The whole frame, behind a session toggle** (`ColliderViewModeService` + `ColliderOverlayService`,
  `viewport-colliders` beside `viewport-grid`, plus the `Toggle Collider View` command). Session
  state for `GridModeService`'s reason: which hitboxes are on screen right now is the current view,
  not a preference.
- **The global one walks the collision jobs' own arrays** — the frame's `ShapeIndexSpace`,
  `ColliderIds`, `ShapeIndex2Index`, `GlobalActiveMasks`, `GlobalTransforms` — never the authored
  model, so what is drawn and what is tested cannot disagree. Its own overlays are shapes in that
  same index space and do not draw each other only because every inframe object is registered with
  `ColliderId` Null (`ShapeInstancesGroup.AddInframe`). The **player's own circle**
  (`OverlapDetectionProvider.CircleData`) is collected alongside them, from the same value the
  collision pass tests with.
- **Nothing is drawn for an object with no collider, or an inactive one**, and that absence is the
  feature: it is how an author learns a bullet is decoration. `Active` gates collision too, so an
  inert hitbox must not read as a live one.
- **An overlay is a ROOT object carrying the target's OWN composed transform**, not a child parented
  to it — parenting would fold size and anchors in a second time. Handing the transform over
  unchanged is correct only because collision and rendering now share one mapping (see `GamePlayer`'s
  CLAUDE.md on `CollisionUtils.LocalToGlobal`); `Utils/ColliderOverlayMath` is deliberately the one
  place that could ever introduce a conversion, and it introduces none.
- **Its own layer band**, `ValueRules.MinLayerColliders` = 1400 (above the grid, below the handles),
  one `LayerPolicy` slot per fill rather than the grid's single shared layer: translucent fills at an
  equal z pick their own draw order and flicker.
- **Off-screen fills are culled and the count is capped.** Culling is against the camera rect, so the
  count follows the SCREEN (the grid's rule); past `EditorSettings.World.ColliderViewMaxObjects` the mode
  switches ITSELF off with a message rather than drawing some of them — a partial answer to "where
  are all the colliders" reads as a complete one. That cap sits inside
  `ResourceSettings.InframeCapacity`, which is shared with every other overlay here; raising one
  means raising the other.

## What the bot sees (`ReflexDebugOverlayService` + `Utils/ReflexDebugOverlayMath`)

Settings → Game Editor → Player → **Show What The Bot Sees**: the reflex bot's clearance field,
the cell it is heading for and how far it believes it can get, drawn in the viewport. The bot itself
is `GamePlayer`'s (`Bots/Reflex/`) and its record is `Docs/Bots/REFLEX_BOT.md` §8 — what
belongs here is why the overlay is shaped the way it is.

- **It COMPUTES NOTHING.** Every number is read back off the lookahead the decision came from, so
  what is on screen and what the bot acted on cannot disagree. Same rule `ColliderOverlayService`
  follows by walking the collision jobs' own arrays rather than the authored model — an overlay
  that re-derives its subject is an overlay that can lie about it.
- **A `BaseInframeService`** (`Services.Root.Utils`), like the grid and the collider view, so it
  keeps drawing **while playback is paused** — which is most of when an author looks at it, and
  the one state where the bot's decision is completely stable.
- **It draws the REFLEX bot and nothing else**, which is why it asks `BotService` for that driver by
  name rather than through `IBotDriver`: a clearance field is what this bot happens to think in, not
  what a bot is. Another kind playing draws nothing at all.
- **The ramp is the design.** `ReflexDebugOverlayMath` reads clearance and answers with a colour,
  running red at zero clearance through to fully transparent at the influence radius — so a cell
  the bot considers safe draws nothing, and what an author sees is exactly the shape of the danger.
  The math is out of the service for the same reason `ColliderOverlayMath`/`GridMath` are: testable
  without a `LevelState`.
- **A master OFF with three parts ON.** Opening the master is meant to show the whole picture at
  once and the parts exist to take pieces of it away again, so defaulting a part off would make the
  master do nothing. Band `ValueRules.MinLayerBotDebug` (1450) — above the colliders, below the
  gizmo handles.


## Framing into the panel, not the screen (`EditorInputCameraView.FocusRect`)

Every "show me this" jump — **Ping** (`PingSelectionService`) and **Ping Camera** (`EditorView
.OnCameraClicked` → `FocusCamera`) — lands its target inside **`input-panel`**, the hole the docked
panels leave, rather than inside the screen. Both go through the one private `FocusRect(center, size,
margin)`, which is where the whole decision lives; nothing else in this folder moves the camera by
jumping.

- **The camera is still full-screen, and that is deliberate.** Level content keeps rendering
  underneath the panels — they are drawn OVER it — so shrinking `camera.rect` to the panel would
  black out everything behind the inspector and the timelines. This is a framing decision alone:
  which world point sits at the panel's centre, and how much of the world fits across it.
- **Two pure calls carry it**, both in `Core`'s `CameraMath`: `CalculateContainHeightViewport`
  (full-screen camera height that fits a target whole inside a normalized sub-rect) and
  `CalculateViewportCenterPosition` (the camera position that puts the target at that sub-rect's
  centre). They are two calls rather than one because the height is **clamped** between them by
  `CameraDragViewportSettings.Min/MaxSize`, and the off-centre offset has to be measured against the
  half-size that survived the clamp. Covered by `Core.Tests/CameraMathTests`.
- **`input-camera` and `input-panel` are separate elements answering separate questions.** The view's
  own `Root` is `input-camera`: full-screen, `safe-area-ignore`, the surface pointers are read on (a
  press behind an open panel never reaches it anyway). `input-panel` is injected alongside it and is
  read for its `worldBound` alone — hence `EditorScope` registers this view by hand with **named**
  parameters, since `RegisterViewUnmanaged`'s `WithParameter(element)` binds by type and the two
  `VisualElement`s would collide.
- **`ResolveViewportRect` normalizes against `PanelSettings.GetResolutionUI()`** — the same
  full-screen reference every pointer mapping here uses — and flips Y exactly once (UI Toolkit
  measures from the top, a viewport rect from the bottom). It falls back to the whole screen for any
  answer it cannot trust: no element, a NaN `worldBound` (before the first layout pass), or a
  zero-sized panel. That fallback IS the pre-panel behaviour, so a degenerate layout frames exactly
  as it used to instead of putting the camera somewhere arbitrary.
- Nothing is read per frame: the rect is resolved at the moment of the jump, so opening or minimizing
  a panel needs no notification and the next press is already correct.

## Input ownership and the context menu (`EditorInputRoles` + `ContextMenuView`)

**One table answers "who owns this press", and one view draws every context menu.** Both replaced
rules that used to sit next to whichever piece consumed them, and both are worth reading before
adding any gesture to this screen.

- `Utils/EditorInputRoles` — the table. Three regions: **Pointer** (`ResolveViewportRoles`,
  `ResolveSecondaryPress`, `ResolveHold`, `ResolveSelectionClick`, plus the button constants and
  `AvatarSteeringButton`), **Keyboard** (`EditorClaimedKeys`, `ResolveShortcut`) and **Action
  priority** (`ResolveDeleteTargets`, `ResolveClipboardDomain`, `ResolveCopyDomain`). Nothing in its signatures is a
  `VisualElement` or an `InputAction`: the live sensors stay where they are (`UIFocusUtils` reads the
  focused element, `EditorAvatarService` knows whether the avatar exists) and hand their answer over
  as a `bool`, which is the only reason any of it is testable in EditMode.
  - **The preview avatar is the only thing that redistributes ownership, and it reaches exactly one
    surface.** With an avatar up, the viewport's secondary press is steering and a held finger there
    is nothing; everywhere else both are the menu, whatever the viewport is doing.
  - **A hold opens the menu on every pointer, mouse included.** It used to be the finger's secondary
    press and only that (`ResolveHold` answered `None` for a mouse and a pen, on the grounds that a
    second, slower way in opens a menu on every paused drag); the gesture is now the same on a phone
    and on a desktop, and that cost is real - `GameEditorSettings.Selection.LongPressDelay` and
    `LongPressMoveThreshold` are the two numbers it is tuned by. The one exception is a held FINGER
    in the viewport while the preview avatar exists; a mouse keeps its hold there, since the avatar
    takes the secondary button and the hold is then the only way into that surface's menu.
    `HoldRole.MultiSelect` is kept in the enum with no branch returning it, as the record of what a
    hold used to do.
- **`ContextMenuView` IS NOT IN THIS ASSEMBLY ANY MORE** — it is `Services.Shared`'s, hosted by
  `context-menu-view` in `Root.uxml`'s `overlay-host`, and the editor resolves the very same
  instance out of the root scope. It moved when the level browser needed a menu, and the move was
  forced rather than tidy: declared in `EditorScreen.uxml` it rendered UNDER
  `EditorSettingsScreen.uxml`, which is where the editor's own browser lives - the same trap
  `LevelBackupsView` and `RawAddView` each record. `DangerousActionView` moved with it and for the
  same reason. **Nothing here may `AddChild` either of them**: they initialize themselves through
  `IInitializable`, and `EditorView` adopting one as well is not merely a double `InitializeImpl` -
  it makes them stop working after the FIRST editor session. `ViewParent.DisposeImpl` calls
  `ClearChildren`, which disposes every adopted child, while VContainer dispatches `Initialize` once
  per session; the second entry into the editor then re-ran `InitializeImpl` against
  `CompositeDisposable`s that were already disposed, and adding to a disposed composite disposes the
  subscription on the spot. The menu opened with a dead backdrop AND dead item clicks - no press
  could close it. Both `DisposeImpl`s now `Clear()` rather than `Dispose()` so a re-initialize can
  work at all, but the adoption itself is the bug and is gone.
  Everything else about them is unchanged - items rebuilt per opening, elements pooled, a disabled
  item shown rather than dropped - plus one addition: `ContextMenuItem.Destructive` draws a row as
  the red one, which the level browser's Delete uses.
- **`ContextMenuAnchor` is a snapshot, and that is a correctness rule.** It carries the press
  in panel space (where to draw) and in the opening surface's own space (what to act on), captured
  once at the press. The editor keeps running under an open menu - the level plays, so the camera
  moves; a timeline scrolls - so resolving "here" when the item is finally clicked would create the
  object somewhere the author never pointed. The surface converts, since only it holds the camera or
  the scrollers; the menu never interprets it. `Services.Shared`'s `AnchoredPopupLayoutMath` (moved
  out of this folder once `Services.Root`'s hint tooltip needed the same placement, and Root sits
  BELOW this assembly; tests moved with it to `Services.Shared.Tests`) then flips the menu at a
  screen edge rather than sliding it, so no item ends up under the cursor that opened it.
- **A timeline's menu belongs to EMPTY SPACE only.** A press landing on a clip, a keyframe or a beat
  segment opens nothing at all (`BaseTimelineView.OpenContextMenu` asks `IsOverItem` →
  `TimelineItemsDrawer.TryGetItemAt` and returns). Items there are drag targets first — moved,
  trimmed, slipped, bladed — and a menu competing for the same press competes with the gesture the
  author came for. **Timeline items have no hold gesture either, for the same reason**: a finger
  resting on a clip before it moves is the beginning of a drag, not a command, and the hold that used
  to live there (multi-select, then briefly a menu) additionally had to swallow the click that
  follows it to avoid undoing itself. The hierarchy keeps its hold — a row is not draggable.
- **Right-clicking a keyframe no longer deletes it.** Local/Events used to remove it outright, with
  no confirmation and no affordance; Delete now goes through the selection, like every other delete.
- **One selection control, everywhere** (`Services/SelectionSummaryService`). The toolbar's
  `multi-select-status`, the viewport menu, the level timeline's menu and every hierarchy row's menu
  show the SAME label — `Select (N)` or `No Selection`, never "Multi select" — and run the SAME
  action: with something selected it drops the selection, with nothing selected it starts multi-select
  mode. Mode shows as the control's checked state, not in its text. Two consequences: the button stays
  enabled with an empty selection (that is when it starts the mode), and multi-select always starts
  from an empty selection — extending a set picked under different rules reads as the next click
  having selected more than it touched. It lives in its own service because it needs every selection
  service, which `MultiSelectModeService` deliberately cannot take (see its own header).

## Viewport gizmos (read all four services together — they only make sense as a set)

The editor's on-canvas drag handles. **Nothing here touches Unity's `OnDrawGizmos`/Editor gizmo
API** — handles are ordinary inframe render objects (`LevelStateBuilder.AddInframeShape`),
parented to the selected object itself exactly like `MarchingLinesPool`'s dashes, so
`BuildInstancesJob`/`BuildInstancesParentingJob` compose their world transforms for free. That's the
central design decision: the overlay only ever thinks in the object's own **local** space, and
hit-testing reads each handle's already-composed `GlobalTransforms` entry instead of doing manual
matrix math.

- `GizmosModeService` — single source of truth: `ActiveMode` (`GizmosMode`: None/Position/Rotation/
  Scale/Size/Anchors/Pivot, the 7 mutually-exclusive `gizmos-*` toolbar buttons in `EditorView`) plus
  `SnapEnabled` (the independent `gizmos-magnet` toggle, **on by default**). `None` isn't "gizmos
  off as a feature" — it's the plain-selection mode where only `InframeSelectionService`'s border
  shows. Emits `OnModeChanged`/`OnSnapChanged` (UniRx).
- `GizmosModeKeybindingService` — binds `KeybindingsService.SubscribeDigit1..7` to those 7 modes 1:1
  (1 = None). Guarded by `UIFocusUtils.IsEditingText` like `DeleteSelectionService`'s Delete —
  without it, typing a digit into any number field would switch the active gizmo.
- `GizmosOverlayService` — a `BaseInframeService` (`Services.Root.Utils`), so it runs **regardless
  of pause**, same as the selection border; only the *ability to drag* is pause-gated, in
  `GizmosInputService`. Reconciles one handle set per selected+in-frame object (same per-object
  `Reconcile` shape as `InframeSelectionService`, generalized from always-4 pieces to N-per-mode).
  Every piece gets its **own** layer out of a `NativePool<float, LayerPolicy>` — distinct per piece,
  not per handle set, so a shaft and its own head meeting at the tip don't z-fight. Exposes
  `ActiveHandles` (keyed by the **selected object's** id, not the handle ids) for hit-testing. Its
  `Config` (snap steps: position/rotationDegrees/rotationRadians/scale/anchorPivot) is the only
  numeric config this feature puts on `EditorSettings`; handle *shape* geometry stays as local
  consts inside `GizmosShapeFactory` so each mode can be tuned independently.
- `GizmosInputService` — turns a grab-drag-release gesture from `EditorInputCameraView` into exactly
  the `OpKeyXxx`/`OpKeyXxxValue` operations the rest of the editor already uses. Its public
  `IsDragging` exists for one consumer: `EditorAvatarService` denies avatar input while a handle is
  held — the two no longer share a button, but a handle drag is an authoring gesture and the avatar
  must not wander off mid-drag because the steering button happened to be down (`ClaimPointer` only
  reaches this view; the avatar reads the mouse straight off the Input System). **Dragging itself
  creates no operation**: each tick writes the live value straight into the object's own native
  keyframe slot, bypassing undo/redo entirely, so the ordinary per-frame `Simulate` moves both the
  object and its handles — there is no separate "live preview override" render path to maintain. The
  real operation is executed only on release. Hit-test margins live on `EditorSettings`
  (`HitTestConfig`) rather than as consts, because the right padding depends on real on-screen handle
  size. Grabbing a `ShaftX`/`ShaftY` is translated to `AxisX`/`AxisY` inside `TryHitTest`, so nothing
  downstream needs to know shafts exist separately.
- `Utils/GizmosMath` — pure math converting a world-space drag delta into whichever local space the
  target track actually stores: `WorldDeltaToLocal` (anchored position — unrotate/unscale by the
  **parent**), `WorldDeltaToAnchorDelta` (normalized, by the parent's `FullSize`),
  `WorldDeltaToPivotDelta` (normalized, but by the object's **own** rotation/size, since pivot lives
  in its own box), plus the snap helpers. Every function is the inverse of a specific step in
  `RectTransform2D.Apply`/`GetAlignmentPoint` — read those first, and keep the pairing if either
  side changes. Covered by `Tests/GizmosMathTests`.
- `Utils/GizmosShapeFactory` — returns the local `RectTransform2D` for each handle piece
  (`BuildAxisShaft`/`BuildAxisArrowHead`/`BuildCenterHandle`/`BuildRotationRing`/`BuildScaleShaft`/
  `BuildScaleHandleBox`/`BuildScaleCenterHandle`); the caller owns which texture/color renders it.
  Each mode's geometry constants sit in their own `#region` deliberately, so tuning Position's arrow
  length can't disturb Scale's numbers. Every `Build*` takes a `sizeMultiplier` that
  `GizmosOverlayService` recomputes each `Tick` from the camera's `orthographicSize` +
  `GameEditorSettings.Gizmos.Scale`, keeping constant **on-screen** size at any zoom.

## Generators (no UI is written per generator — read this before adding one)

The SDK's generator system (`BH.SDK.Generators`, see its own `Generators/README.md`) is authoring
automation: a generator produces level content from a few parameters. **Its whole UI is generic** —
adding a generator means adding a class in the SDK and nothing at all here.

- `Utils/GeneratorFormBuilder.cs` — builds the parameter form by reflection over the generator's
  `ParametersType` public fields. The editor for a field comes from its **type** (primitives/enum →
  stock UI Toolkit fields, `IFloat`/`IVector2`/`IVector3`/`IColor3`/`IColor4`/`IString` → the
  existing `Composites/Values/*ValueView`, the id structs + `EaseType` → the existing
  `Inspector/Contextual/*SelectorView`); everything a type can't express comes from the generator's
  `GeneratorHints`. **Field order is `Hints.Order`, never `GetFields()`** — the CLI doesn't specify
  that ordering, so a form built on it can reshuffle after an unrelated recompile. Rows are then
  **grouped by `Hints.SectionOf`** (sections in first-appearance order — `Main` before `Additional`
  for every shipped generator) with a header per group; grouping reorders, so a Main field listed
  after an Additional one still comes first. A form with one section gets no header, and a section
  whose rows are all hidden hides its header too. `TextureResourceId`/`ColliderId` get the same
  preview the Inspector shows beside them (atlas `Image` + `uv`, `ShapePreviewCanvas`), and **every**
  id row is labelled by `Services/ReferenceNameService` — the same resolver the Inspector's own rows
  use, so a picker button and the cell that filled it cannot disagree about what a thing is called.
  Its id fallbacks stay here as `IdLabel`/`GuidLabel`/`ObjectLabel` (the service is allowed to be
  absent, which is what keeps this builder constructible without registries in an EditMode test), and
  a Guid shown raw is shown **in full**, never truncated to its first block. An unmapped type
  degrades to a disabled placeholder row rather than throwing. A field in `Hints.ReadOnly` gets its
  **editor** disabled but keeps its label live — it is there to be read (`mod_framerate_remap`'s
  current framerate beside its target), which is why `GeneratorsView.Select` calls
  `GeneratorExternalInputsService.Fill` **before** `Build`: a control reads its value once, at
  creation, so filling afterwards would leave the author looking at a default. Returns a
  `GeneratorForm` the caller disposes; typed fields commit debounced through `AsyncRunner`+`GameEditorSettings.Interface.DirtyFieldDelay`,
  toggles/dropdowns commit instantly, and every commit re-runs the `Visible` predicates (one field
  can show/hide another).
  **Every editor writes through `GeneratorForm.Write(fieldName, value)`, never `FieldInfo.SetValue`
  directly.** That one place converts what a control hands over into what the field takes (a
  dropdown gives the enum member's *name*, not the enum), **clamps it to `Hints.Ranges`** (plain
  numbers plus the literal `FloatValue`/`Vector2Value`/`Vector3Value` variants — a `Composites/Values`
  editor hands over a whole `IVector2` and can't know the generator's limits) and commits exactly
  once. It is also what
  makes the write path testable: UI Toolkit dispatches `ChangeEvent` **only when a control is
  attached to a panel**, so in an EditMode test `toggle.value = true` updates the control and
  reaches nothing — an event-only write path would be untestable outside a live editor by
  construction. Don't reintroduce a direct `SetValue` in a new editor branch.
- `Utils/GeneratorTextService.cs` — key → display text. A generator's `NameKey`,
  `{NameKey}_{field}` and its section keys are the only identity a user ever sees; **class names are
  never shown**. Humanizes for now, becomes a localization lookup later without any generator
  changing.
- `ViewsUnmanaged/GeneratorsView.cs` — the modal for `Content`/`Modifier` generators (toolbar button
  `open-generators` → `EditorView.OnOpenGenerators`): list from `GeneratorRegistry`, auto-form,
  live `Estimate` + the reason it can't run (`LevelScope` in Prefab Mode, empty selection, over
  `LevelRules.MaxObjects`), then one `OpRunGenerator` per Generate, after which the modal **closes**
  (what it generated is now selected behind it). The start/end frame, layer and seed live on this
  screen, **not** in any generator's parameters — every generator needs those four, and so is
  "Group Into One Object" (`GeneratorContext`'s grouping, named after the generator's own label) and
  "Layer Per Object" (its layer split) — both **on by default**, both disabled for Modifiers, which
  create nothing to group or spread. A generated run is **never parented to the selection** (unlike
  `EditorView`'s single-object create): a batch inheriting whatever happened to be selected takes on
  its transform, layer and lifetime, which reads as the generator having produced the wrong thing —
  it parents to the scope root, or to its own container. The selection still feeds a Modifier's
  target set. A **`Content`** run that would add nothing is refused with the reason rather
  than offered as a Generate that silently does nothing — which is what an `ExternalAnalysis`
  generator with no usable data looks like (`gen_beat_flash` needs **markers inside the window**:
  markers are this project's beat grid, there is no detector). A `Modifier` is exempt from that
  check, not as an edge case: it edits and deletes rather than adds, so `GeneratorCost.Zero` is its
  correct estimate, and the check applied to it left every shipped `mod_*` permanently disabled.
  "**Whole Level**" (`generators-whole-level`) is the third run-wide switch: it writes
  `[0, FrameDuration - 1]` of the active timeline into the two frame fields and **disables** them
  rather than bypassing them, so everything downstream still reads the window from one place and the
  author sees the numbers the run will actually get. It is what makes `mod_content_remover`'s
  "clean the whole level" case one click instead of two typed numbers. All four numeric fields are
  clamped on edit, not on run: frames into `[0, FrameDuration - 1]` of whichever timeline is active
  (the *template's* `FrameDuration` inside Prefab Mode) and never crossing each other, layer into
  `ValueRules.[Min|Max]Layer` — an out-of-range window makes objects the format then rejects
  (`RuleLevelFrame`), which would only surface later as a level that won't validate. Parameters and
  the selected generator survive a close/reopen (`_parametersByKey`/`_currentKey`).
  Its `generators-view` element is declared in `EditorScreen.uxml` **before** every
  `*-selector-view`/`*-editor-view`: sibling order is draw order, and this is the one modal whose own
  form opens those pickers, so declared last it renders on top of whatever it just opened.
  **It is FULL SCREEN**, like Level Settings and Editor Settings, rather than the inset card every
  other modal here is — it holds a list, a form of a dozen fields and the context block at once, and
  the card gave the form a third of the height. It still has no `.uxml` of its own; the whole screen
  is that one element. Two consequences: the backdrop is fully covered, so `SubscribeBackdropClose`
  is unreachable and Cancel/`close` are the ways out; and the safe-area margin is what keeps the
  window off the physical edge, which is what still makes its rounded corners read.
  **The context block is a `Foldout`** (`generators-context-foldout`) — seven controls that belong
  to no generator, set once per run, and open they take the height the form needs. Its own `value`
  is the whole memory: the markup is built with the screen, so a collapsed block survives Open/Hide
  with no field on the view. **Its labels are cut with an ellipsis rather than wrapped**
  (`EditorStyle.uss`' `#generators-view` block, which also carries the row margins the wrapping grid
  needs and the exception that keeps the generator LIST wrapping) — a two-line caption in a
  two-column grid makes its own row twice as tall as the one beside it. Each of those controls binds
  its caption to its `tooltip` off the same table entry, so what is cut is one hover away.
  The list's two section headers are `editor_generators_content`/`_modifiers`, resolved through
  `_loc` like everything else here — they were English literals over translated rows.
- `ViewsUnmanaged/EditorCreateLevelView.cs` — the same treatment for `Level` generators: preset
  buttons come from `GeneratorRegistry.OfKind(GeneratorKind.Level)`, parameters from the same
  auto-form. The two file-format dropdowns stay hand-written (they describe how the level is
  *written*, not what is generated); both start on `GameEditorSettings.Serialization.LevelMode` and stay
  overridable for this one creation — the setting is the author's usual answer, not a lock.
- `Services/GeneratorExternalInputsService.cs` — the host half of
  `GeneratorRequirements.ExternalAnalysis`. A generator declares *what* it needs by implementing one
  of the SDK's `Generators/External/` interfaces; this decides *how* it is obtained from the running
  editor: waveform peaks from `AudioWaveformCache` (the same ones the audio timeline draws), beat
  frames from the level's **markers** (there is no beat detector, and markers are what an author
  already places on the beat), pixels from a registered `Texture2D`. `GeneratorsView` calls `Fill`
  on every estimate refresh, not once on selection, because these inputs usually depend on a field
  the author just edited (which texture, which track) — and once more *before* building the form, for
  `ICurrentFramerateInput`, the odd one out: not analysis at all, just the level's own framerate
  mirrored in so a `Hints.ReadOnly` row can show it. Everything is best-effort and silent: a
  generator handed nothing produces nothing, and the estimate showing zero is the feedback.
  `EditorCreateLevelView` adds the one input that predates a level - the audio file picker for
  `gen_level_audio_file`; the clip's duration is deliberately left unmeasured (decoding is async and
  needs a loaded level), so the generator falls back to its default length.
- `GeneratorFormBuilder` is registered in `EditorScope.ConfigureUI` (not `ConfigureChild`) because
  it injects the contextual selector views registered just above it.

## The brief line (`Views/Brief/`)

The header line at the top of each of the six inspector tabs. It was four hand-formatted strings in
four views (`id=12, pid=0`, `AudioId=3`, `N objects selected`) — a debug readout, in English
literals, absent from two tabs; it is one formatter now, and the three rules it follows are written
on `BriefInfoFormatter` itself.

- **Keys, never text.** `BriefInfoFormatter` is pure — models in, a `BriefLine` of localization keys
  and literals out, no `ILocalizedText`, no Unity, no registries. `BriefInfoView` is the only half
  that resolves, so a language change re-renders the line already on screen and
  `BriefInfoFormatterTests` asserts which PARTS a selection produces rather than a translation.
- **A part is a KEY or a LITERAL, and the distinction is not cosmetic.** A sentence is translated; an
  identifier the author reads as a token is not. The object TYPE is a literal for a specific reason:
  the same five words the type dropdown two rows below lists as its `choices`, which are authored in
  markup and bound to nothing — translating one half of that pair would be worse than translating
  neither. `KeyTrack` is a literal for the cheaper reason that it has 43 members.
- **An id slot first, wherever an id is worth reading at a glance.** It is the one thing the fields
  below never show and what a bug report is written in. The `pid=` that used to sit beside it is
  gone — the Parent button one row down is that answer. A beat segment's slot is `start=`, because a
  segment IS its start frame everywhere in this project. **Prefab Mode has no slot at all**: a
  `PrefabId` is a 36-character GUID shown in a read-only, selectable field one row below, and a
  header line is for reading at a glance while a GUID is for copying.
- **The status line is where silent failures surface**, and every one of them is legal authored data
  behaving as designed: an object outside its parent's span (`FrameSpanFitMath.TryResolve` false)
  renders nowhere and reports nothing, an inactive ancestor hides a subtree whose own Active toggle
  is ticked (`Core`'s `ActiveMath.IsAncestryActive` — the object's OWN flag is deliberately not
  reported, since the toggle two rows below already shows it), an `EffectId` or an audio clip that
  does not resolve looks exactly like one that did. Warning for the first two, error for the last
  two.
- **It is a SECOND LABEL (`brief-status`), not rich text inside the first.** Its colour is a
  `--color-*` token and a `<color=…>` tag cannot read one; `.warning1`/`.error1` in the shared sheet
  carry it and the view swaps between them. A second label also lets a sentence wrap.
- **The `?` beside it is `hint-btn--field` and the row carries no `.editor-tool-row*` class.** That
  pair IS the sizing fix: `--fill` takes its height from the row, so the same button was 73px on two
  tabs, 58 on a third and 42 on the fourth, beside a 30px line of text. 54px is the rung every
  Foldout header's `?` in the same panel already sits on.

## Conventions specific to this folder

- **`InspectorKeyView` routes through three dictionaries, not "one of 12 leaves"**: it holds
  `Dictionary<KeyTrack, IInspectorKeyTrackView>` (12 entries — Position/Rotation/Scale/Size/
  AnchorMin/AnchorMax/Pivot/Color/UV/FontSize plus TextObject's own Fillment/Appearing, the
  per-object value tracks; the "10" is correct only
  for this one dictionary), `Dictionary<KeyTrack, IInspectorAudioKeyTrackView>` (2 entries — Volume,
  StereoPan), and `Dictionary<KeyTrack, IInspectorEventKeyTrackView>` (27 entries — CameraPosition/
  Rotation/Zoom/Pivot/Shake, Marker, Checkpoint, ScreenLimit, Background, Theme, the 12
  `InspectorKey/Tracks/PostProcessing/*` tracks, PlayerVisible/Control/Collision via the generic
  `InspectorEventKeyBoolTrackView`, and PlayerSize/PlayerSpeed via the generic
  `InspectorEventKeyPlayerFloatTrackView`) — 39 leaves total. `Utils/KeySelectionGrouping.Split` is what
  branches three ways on `key.IsEventKey`/`key.IsAudioKey`/else, once per rebind, into one bucket
  per (domain, `KeyTrack`) — extracted so it is testable at all (`Tests/KeySelectionGroupingTests`).
- **EVERY track the selection touches is bound and visible at once**, not one. A selection can hold
  Position and Rotation keys, keys of several different objects, and object/audio/event keys
  together; showing only the last-clicked key's track would hide most of what the author just
  selected. Structurally this is `InspectorEffectView`'s "one foldout per group, all visible" shape.
  Each track view binds a SET (`IReadOnlyList<ObjectKeyTarget>` / `AudioKeyTarget` / bare frames —
  see `Tracks/KeyTrackTargets.cs`), and the owner travels WITH the frame because one selection can
  span several owners, which a single "current object" field cannot express.
- **The Ease picker is cross-track, so it does not execute — it fills a batch.**
  `IInspectorKeyTrackView.AddSetEase(GroupBuilder, EaseType)` (and the audio/event twins) only ADD
  to a builder `InspectorKeyView` owns, so a selection spanning Position and Rotation becomes ONE
  undo step. This is the single place the operation layer's `GroupBuilder` reaches into a view
  interface; it is deliberate, the alternative being a service owning the batch for one caller.
  `CurrentEase` is `EaseType?` for the same reason every other multi-editable read is nullable —
  null means the bound keyframes disagree, and the button dims rather than showing one of them.
- **The frame field is disabled while several keys are selected.** `Frame` is unique per track
  (`RuleCollectionUnique`), so typing one number for N keys would collapse them onto each other and
  silently drop all but one. Moving several keys at once is the timeline drag's job.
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
  `IInspectorEventKeyTrackView`) exposes `Bind(targets)`/`Unbind()`, guarded by an `IsBind` check,
  and is driven from the parent view — never by directly polling selection state.
- **Multi-editing: bind a SET, drive it off `OnChanged`, fan edits out through one undo step.**
  Three rules make the difference between working and subtly wrong:
  - **Subscribe `OnChanged`, never `OnAdd`/`OnRemove`.** `SelectionService.ReaffirmSelection`
    re-emits `OnAdd` for the WHOLE selection after every operation, so a per-id bind path rebinds N
    times per edit; `OnChanged` fires once per real mutation and never from a reaffirm. Every
    rebind is additionally coalesced onto the next frame (`Root.schedule.Execute`), so the
    `DeselectAll` + N × `Select` storm an Undo produces costs one rebind rather than N + 1.
  - **Hold targets by id, re-resolve on read.** `OpLevelChangeObjectType` REPLACES the `RectObject`
    instance, so a cached reference goes stale on an ordinary edit — see
    `BaseInspectorObjectView.Objects`. It is also what lets a refresh survive an operation that
    deleted part of what was bound (`AnyApplied` fires before the scheduled rebind).
  - **The "already this value" check moves INSIDE the fan-out**, per target
    (`EditorExtensions.ExecuteForEach`'s `Func<TOp,TTarget,bool>` overload). Checking only the
    representative suppresses a legitimate "make them all 8" whenever the first one already was 8 —
    the single most repeated bug shape across the ~60 call sites this touched.
- **What a disagreement looks like is `MixedValueUI`'s call, not each view's.** `BaseField<T>`
  descendants get UIElements' own `showMixedValue`; hand-drawn controls (colour wheel, alignment
  grids, a `Button` standing in for a resource picker, a `Painter2D` preview) get the project's
  `.mixed-value` class and, where they show text, the em dash. Per-component where the control has
  components: `IMixedAware.SetMixed(ValueMixedMask)` marks X/Y/Z/W and the variant dropdown
  independently, because three positions sharing X and differing in Y must read as the number
  beside a dash, not as two dashes. Write the VALUE first and the flag second, and clear the flag
  when the targets agree — a control left flagged shows a dash over a good value forever.
- **The Effect tab fans out over distinct `EffectId`s, not over objects.**
  `OpLevelObjectEffectXxx` is keyed by `EffectId` and already reaches every `EffectObject` pointing
  at it, so five selected objects sharing one preset is ONE operation. Only
  `OpLevelObjectEffectId` (which preset an object points at) is per-object. Two different presets
  disagree about all of their fields at once, so the marker there is one class on the tab's own
  root rather than a per-field dash.
- **Contextual pickers** (`Inspector/Contextual/*`) all share one shape: `Open(current, Action<T>
  onPicked)` populates a grid/list and shows the view; `Pick(value)` hides first, then invokes the
  callback once; Cancel/Close just hide with no callback. Copy this shape for any new picker.
  `ShapeSelectorView`/`TextureSelectorView`/`AudioSelectorView` add an opt-in `allowNone` that
  reveals a "None" button
  picking `Null` — **the caller decides, and it defaults to off**, because whether Null is legal is a
  property of the *field*, not of the picker: `ShapeObject.ColliderId` and a spawning generator's
  `Collider` treat Null as decoration, `ShapeObject.ShapeId` Null is an invisible hitbox and
  `ShapeObject.TextureResourceId` Null is the *default* (an untextured shape — the SDK dropped that
  field's `[RuleIPrimitiveIntNotNull]` for it), and a generator's clip parameter reads Null as
  "nothing to visualize",
  but `LevelTrack.AudioResourceId` carries `[RuleIPrimitiveIntNotNull]`, so `InspectorAudioView`
  leaves it off.
- **`OperationPool.Get<TOp>()` + `Init(...)` + `LevelEditor.Execute(op, gameData)`** is the only way
  UI code should mutate level data — never mutate `GameData.Level`/`LevelState` fields directly.
  `EditorExtensions.Execute/Undo/Redo` are the `GameData`-shaped overloads used everywhere in this
  folder instead of the raw `LevelEditor` signature.
- **`AsyncRunner<TEvent>`** (`BH.Shared.Async`) wraps every debounced text/number field commit
  (`InspectorRectView`'s name/frame fields, `LevelMetadataView`, `BaseLevelResourceView`'s Add
  button) — always read the *field's own current `.value`*, not the event's payload, since UI
  Toolkit's `ChangeEvent<T>` is pooled and reset by the time a debounced callback runs.
  `GameEditorSettings.Interface.DirtyFieldDelay` is the shared delay.
- **`UIFocusUtils.IsEditingText(root)`** (now `BH.Services.Shared.Utils`) must guard any polled
  shortcut handler (Delete, Space, digits 1-7, ...) that isn't itself routed through UI Toolkit
  focus, or it fires while the author is typing in an unrelated text field. The `Cancel` action is
  the one exception, and only because `KeybindingsService.SubscribeCancel` now carries the guard
  itself — Escape gives a focused text field up first and closes on the second press.
- **Per-instance override status is read, never written, from UI code.** Views ask
  `GameEditor`'s `ModificationRecorder.TryFind(scope, objectId, path, ...)` whether a field/track
  currently carries an override (`OverrideToggle`, `LocalTimelineView`'s per-track marker via
  `KeyTrackModificationPaths`), and revert through `OpLevelObjectRemoveModifications`/
  `ClearModifications`. Overrides are *created* only as a side effect of a normal field edit, by the
  operation's own `ModificationPath` — never by UI code writing `placement.Modifications` directly.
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
- **Creating an object is ONE toolbar button, not six.** `add-shape`/`add-effect`/`add-text`/
  `add-rect`/`add-prefab`/`add-audio` were six copies of the same Plus icon with a different corner
  glyph — six slots spent saying "create" once, plus a legend to learn. `add-object` opens the shared
  context menu instead (`EditorView.OnAddObject`), anchored under the button so it drops like a
  dropdown, and its rows are `ContextMenuItem.OfCommand` over the six `EditorCommandIds.AddXxx` that
  the palette and the shortcuts already run — so nothing here can name an action differently from the
  rest of the editor. Audio sits behind a separator: it is the one row that adds a TRACK rather than
  an object.
- **EVERY write in this assembly takes the busy slot, whether or not it goes through
  `EditorService`.** The service's own entry points always did; what did not were the paths a view
  does its own file IO from — `LevelDangerousView`'s package export, `BaseLevelResourceView`'s
  reimport, the four `Level*View` exports into the device library, and `LevelMetadataView`'s logo
  pair. Each was a double-click away from two concurrent writes to one path, and the library exports
  additionally passed their own "does this file exist yet" check twice, filing the entry in the
  library list two times over. A row button inside a `ListView` is pooled and rebound, so for those
  the slot is the WHOLE guard — there is no fixed button for a `BusyButtonView` to grey.
- **A button wired to an `AsyncRunner` checks `IsBusy` in front of it too.** `CallAsync` cancels the
  run in flight BEFORE it invokes the body, so a gate sitting only inside the body lets a second
  press abandon a write already running and then refuse to replace it — strictly worse than refusing
  the press outright, and for the package export it left a `.tar.gz` truncated by the `FileMode
  .Create` that had already opened it. `LevelDangerousView.OnPackageExportClicked` is the shape.
- **A write that greys a button gets its availability THROUGH `BusyButtonView`, never beside it.**
  That wrapper takes an optional `available` predicate and exposes `Refresh()` for when the answer
  changes (`LevelDangerousView`'s two exports, `EditorCreateLevelView`'s Create). A screen calling
  `SetEnabled` itself alongside one is the bug that shape exists to remove: the two writers overwrote
  each other, so a panel refreshed mid-save re-enabled a greyed button and the release at the end of
  a write enabled one that was never usable on this platform. The level browser has no button at all —
  a level is opened by choosing a row — so `EditorLevelsView` disables the whole `ListView` instead.
- **The `multi-select-status` toolbar button is one instance of ONE control, not a status line of its
  own** — label, checked state and action all come from `Services/SelectionSummaryService`, exactly as
  they do for the same control inside every context menu (see "Input ownership and the context menu").
  `Select (N)` / `No Selection`, `:checked` only while `IsMultiSelectNow`, always enabled. It is
  polled from `EditorView.Tick` as well as pushed from the selection/mode events, since the checked
  state follows Ctrl rather than the mode, and rewritten only when the answer actually changed (a
  per-frame text write is UI Toolkit layout plus text shaping - the same cost the timeline drawers
  guard against).
- **Everything showing the playhead binds two ways, and only the user's direction may notify.** A
  frame number is a *snapped* time, so writing one back into `PlayData.timeLevel` throws away
  whatever the clock had accumulated past that frame's start. Do that on a timer and the master clock
  bleeds real time: the level ran ~11-15% slow, and audio (which correctly follows the DSP clock)
  hard-resynced every ~17 frames — heard as a stutter, and chased through two rewrites of
  `GamePlayer`'s `AudioProvider` before the cause turned out to be here. Three bindings had it, all
  now split into a notifying user path and a silent mirror path:
  - every timeline's `SyncArrowFromPlayData` → `TimeArrowDrawer.SetFrameWithoutNotify`
    (`OnArrowFrameChanged` stays the user path, as does `SetCurrentFrame` navigation),
  - `EditorView.Tick` → `FrameLabelField.SetFrameWithoutNotify` + its `FrameEdited` subject,
  - the same for `SpeedLabelField.SetSpeedWithoutNotify` / `SpeedEdited`, since that one quantizes
    to `FrameRules.SpeedStep` on the way in.

  `_timelineProgress` was always correct (`SetValueWithoutNotify`) — copy that shape. Anything new
  that mirrors `PlayData` into the HUD or a timeline must not report it as an edit.
- **Timeline drawers** never touch `VisualElement.style.left/top` for per-frame movement — always
  `style.translate` (transform-only, doesn't invalidate layout). Width/height changes are gated
  behind an explicit "did scale/data actually change" check for the same reason (see any
  `Drawers/*.cs` `Draw()` method for the pattern: pool `Rent`/`Release` by a `_needed` vs `_active`
  diff, then position every needed element every `Draw`).
- **A marker is level-global; a timeline's frame space may not be.** `GameEvents.Markers` frames are
  always level frames, and `MarkersDrawer` draws them on Level/Audio (where that IS the frame space)
  *and* on Local (where it is not). Local rebases every marker onto the bound object's/track's own
  span and **drops the ones outside it** — a marker the selection can't reach doesn't exist on that
  timeline, it isn't merely scrolled off. That conversion now lives in two places that must stay in
  lockstep — `TimelineMarkerMath.CollectLocal` (what is drawn) and `LocalTimelineView
  .CollectSnapFrames` (what a drag snaps to) — and a global frame fed to either raw puts the marker,
  or the key snapped to it, on the wrong frame. Events draws no marker layer: markers already have
  their own lane there, and they carry their authored color through `GetItemTint` instead.
- **Moving the playhead is `MarkArrowDirty`, not `MarkDirty`.** A full `BaseTimelineView.Redraw`
  queries the segment tree and walks every drawer's pool, and a pool `Rent`/`Release` flips
  `display`, which invalidates the whole timeline's layout — for a cursor that moves on *every*
  changed frame (scrub, playback) across all four timelines. No drawer other than `TimeArrowDrawer`
  reads the current frame, so `MarkArrowDirty` redraws that one alone; a `MarkDirty` arriving
  afterwards upgrades the already-scheduled pass to a full one (never the reverse).
- **Per-frame UI work is gated on real visibility, and "real" means the ancestor chain.** A
  collapsed panel or an unselected tab keeps ticking a view's scheduled items and its VContainer
  `Tick`, while a hidden subtree's own layout stays frozen — so `resolvedStyle.display` *on the
  element itself* still reads `Flex`. Use `Shared`'s `VisualElement.IsDisplayedInHierarchy()`.
  Nothing notifies an element that an ancestor became visible again (a restored layout identical to
  the frozen one fires no `GeometryChangedEvent`), so a skipped update records a debt and a cheap
  parent-chain poll repays it — see `BaseTimelineView.CheckBecameVisible` /
  `FrameHierarchyView.CheckBecameVisible`.
- **`FrameHierarchyView` rebuilds on a composition signature, not on every simulated frame.** Its
  `SetRootItems` + `RefreshItems` rebinds every visible row, and each rebind writes a `Label`'s text,
  so the cost lands in UI Toolkit layout + text shaping rather than in anything the view appears to
  do. `ComputeFrameSignature` fingerprints exactly what the tree is built from (ids, types,
  parenting, the inframe filter); anything else a row shows (the `Active` checkbox, and object names once they
  stop being derived from the id) is invisible to it and is covered by the `LevelEditor.AnyApplied` /
  `PlayerService.LevelInitialized` subscriptions that invalidate it outright. Extend both together.
- **What the author has UNFOLDED survives that rebuild, and it is stored as a DEFAULT plus its
  exceptions** (`Models/HierarchyExpansion`, `Tests/HierarchyExpansionTests`). `SetRootItems` builds
  the row identities from scratch, resetting expansion exactly as it resets selection, so a tree the
  author had opened into snapped shut on the next edit; `RestoreExpansion` re-applies it between
  `SetRootItems` and `RefreshItems`, in the same suppressed window `ResyncTreeSelection` uses and for
  the same reason. Three things about the shape are decisions:
  - **A `HashSet` of nodes that DISAGREE with `DefaultExpanded`, never a flag per row.** Expand All /
    Collapse All (`hierarchy-expand-all`/`hierarchy-collapse-all`, the two arrows left of the panel's
    `?`) are then ONE write plus a `Clear`, and the restore costs O(exceptions) rather than O(rows) on
    a level with 19k objects. The invariant - the set never holds a node whose state equals the
    default - is what makes `IsExpanded` one lookup, and it is what those tests pin.
  - **`_suppressExpansionSync` is `_suppressSelectionSync`'s twin.** `ExpandItem`/`CollapseItem`/
    `ExpandAll` all raise `itemExpandedChanged` exactly as a click on the arrow does, so without it a
    restore records itself and one Expand All fills the set with every node in the tree. That event
    is also the ONLY capture point - the arrow, the left/right keys and the buttons all reach it - and
    an alt-click reports a whole subtree as one change on its root, which is why
    `isAppliedToAllChildren` walks the descendants.
  - **It is session state and a level load clears it** (`OnLevelInitialized`), which is also the only
    sweep the set gets: a node whose object was deleted keeps its entry until then, costing one hash
    entry and answering nobody, since the tree never asks about a row it does not have. Nothing is
    written to the level or to `settings.json` - what is unfolded is a property of the view, not of
    the content.
- **Inframes are OFF, and it is a preference rather than a panel toggle.**
  `GameEditorSettings.Interface.RenderInframes` (SDK, per-device `settings.json`, default false) decides
  whether the objects an effect SPAWNS get rows of their own - engine-owned rows that cannot be
  selected or edited and that appear and vanish on their own as the playhead moves, i.e. a
  diagnostic view of the simulation rather than the content the tree exists to navigate. It used to
  be a `Toggle` inside this panel's own options window, reached by a `…` button beside a
  "Frame Hierarchy" title - a menu, a title and a header row for one checkbox, all three now gone.
  It is edited on the **Editor Settings** screen (Home), which writes it through the same
  `FileLoaderService.DebounceSave` + `GameData.SettingsChanged` pair `SettingsView` uses; the
  hierarchy reads it live and additionally rebuilds on `OnSettingsChanged`, since nothing simulates
  a frame while a settings screen is open.
- **The hierarchy's own styling lives in `UXML/Utils/FrameHierarchyStyle.uss`**, referenced by BOTH
  `FrameHierarchyButton.uxml` (one row: the Active checkbox's size and centring) and
  `EditorScreen.uxml` (the `TreeView` those rows sit in: the muted grey selection, the label-coloured
  expand arrow). Neither file can carry all of it — the row is its own `.uxml` and the tree is not —
  which is why it is a shared sheet rather than a per-screen one. Per root CLAUDE.md's Rule 6, a new
  sibling sheet is how this folder gets styling `Style.uss` doesn't cover; don't edit the shared one.
- **A hierarchy row is sized by its TEXT, and a LEAF KEEPS ITS ARROW'S SLOT.** A row's label is
  `--size-text-min` (30px) at most, and the icon, the Active checkbox and the arrow beside it were
  68, 50 and 60 - so the panel read as a list of icons with captions. All three take
  `--size-hierarchy-glyph` now, declared on `#frame-hierarchy-tree` itself (a sheet attached to a
  subtree has no `:root` to reach), and the row height is `fixed-item-height` in `EditorScreen.uxml`,
  which no stylesheet can supply - the two are kept in step by hand. Unity lays a leaf's arrow out
  and merely turns it INVISIBLE (`visibility: hidden` with `display: flex`, measured), and that is
  the behaviour `FrameHierarchyView.UpdateNesting` restates rather than replaces: collapsing it
  outright (`display: none`) was tried and made an icon's left edge meaningless, since a leaf spent
  no arrow and sat a whole glyph left of an expandable sibling at the SAME depth - a nested leaf
  could line up left of the thing it hangs under. The reserved slot puts every icon at one depth in
  one column, which is in turn what lets the indent step be HALF a glyph
  (`--size-hierarchy-indent`, 20px = `UpdateNesting`'s `IndentWidth`): nesting is read off the
  column, not off the arrow's width, and 40px a level ran a third-level row off a docked panel.
- **Generic keyframe value tracks** (Position/Rotation/Scale/Size/Anchors/Pivot/FontSize) all
  subclass `InspectorKeyValueTrackView<TValue, TKeyframe, TValueViewImpl>` — only implement
  `GetKeyframes`/`ExtractValue`/`BuildKeyframe`. Color and UV are hand-rolled
  (`InspectorKeyColorView`, `InspectorKeyUVView`) because their payload shape isn't a single
  polymorphic value.
- **A numeric field whose SDK rule has real bounds is a `BoundedFieldRow`, not a bare `FloatField`.**
  The 12 `InspectorKey/Tracks/PostProcessing/*` leaves are the worked example: each builds its rows
  from `PostProcessingRules` (`new BoundedFieldRow("Intensity", ValueRange.Of(Bloom.IntensityMin,
  Bloom.IntensityMax), settings.MaxSliderSpan, settings.DirtyFieldDelay, "Bloom.Intensity")`),
  subscribes to `ValueChanged` and reads `.Value` — the row owns the debounce, so these views no
  longer carry an `AsyncRunner` of their own. `InspectorAudioEffectGroupView`'s `FieldSpec` is the
  older declarative form of the same idea and stays as it is; anything new uses the row. Still on
  bare fields, and next in line: the `*ValueView` family (Position/Scale/Size/Anchors/Pivot/Zoom
  take no range at all yet), `InspectorRectView`'s Layer, `InspectorEventKeyScreenLimitView`,
  `InspectorEventKeyCameraShakeView`, `InspectorEffectCoreView`/`ConfigView`.
- **Rotation is stored/processed in radians everywhere except the UI boundary** — only
  `InspectorKeyRotationView` (via `Utils/AngleUnits`) converts to/from `GameEditorSettings.Interface.RotationDisplayUnit`.
- Selection border/camera-bounds overlays (`InframeSelectionService`, `InframeCameraRectService`)
  subclass `BaseInframeService` (`Services.Root.Utils`) and read `defaults.xxx` as the fallback for
  zero-keyframe slices — see root CLAUDE.md's note on empty keyframe collections being valid data.

## The author's guide (`Models/GuideCatalog` + `ViewsUnmanaged/GuidelinesView`)

Editor Settings' Guidelines tab. Until recently it derived its rows from the string table - every
`hint_*_header` entry, grouped by the key's second segment - which made it an index of the
CONTEXTUAL hints, and a contextual hint away from its own panel says nothing: `hint_gen_test_odd`
and `hint_editor_inspector_ease` are correct text in the wrong place.

- **`GuideCatalog` is written by hand, in code**, and its header records why: reading order is half
  the value of a guide and no rule derived from a key can produce it. It also buys the lock every
  other code-declared key has - `Audit Keys` and `LocalizationTableTests` fail the build on an
  article listed here whose text was never written, so a blank window is not a state that ships.
- **A row is a title plus a one-line summary** (`guide_*_summary`), which is the layout difference
  from the old list. Thirty bare titles read as a menu; the summary is what makes it a table of
  contents.
- **The window is `HintWindowView`.** It resolves `<key>_header`/`<key>_body` for ANY key, not only
  a `hint_` one, so the guide needed no second modal - and it now also navigates: a `<link="key">`
  in a body opens that key (`PointerUpLinkTagEvent`, deferred one frame so the click is not resolved
  against text that is being replaced under it). Every article ends with two or three of those, which
  is what turns 26 windows into something readable in an order.
- **Every article is addressed by exactly one key** and nothing may point a row at somebody else's
  window. `guide_reference_glossary` proves it rather than breaking it: its header and body are
  GENERATED into that key by `Tools/Localization/Rebuild Glossary` (`GlossaryTool.GlossaryKey`), so
  the glossary is an ordinary article whose text happens to come from `Terms.tsv`. It used to be
  `hint_editor_glossary` and moved scope when the derived list did - no `?` button anywhere carries
  that key, so after the rewrite it had no declarer at all.
- Sections are added in waves as their text is written, so this catalog is expected to be
  incomplete rather than final. The full planned list lives in the localization sheet, not here.
- The key grammar, the three-entry shape and the writing style are in
  `Assets/Addressables/CLAUDE.md`, "`guide_` is the hint system's opposite half".

## Files that punch above their size (read before extending)

- `Services/SelectionService.cs` — selection stack-cycling on repeated clicks (`SelectionData`),
  the `ReaffirmSelection` focus-stealing workaround.
- `Services/EditorPanelsService.cs` — panel/tab/settings-screen state machine + loop-range
  computation; large but single-purpose.
- `InspectorKey/InspectorKeyView.cs` + `InspectorKey/Tracks/InspectorKeyValueTrackView.cs` — the
  keyframe inspector's routing/generic-track-base pair; read both together.
- `Timelines/BaseTimelineView.cs` — pan/zoom/pinch/click/scroll input handling and the layered
  z-order trick (`CreateContentLayer`/`CreateHorizontalLayer`/`CreateVerticalLayer`) every drawer
  depends on. It used to also clear `UsageHints.GroupTransform` off its three ScrollViews, without
  which the timelines drew nothing at all: UI Toolkit's stencil clipping did not work while URP drew
  the overlay UI. Those calls are gone with the real fix — the UI now renders into its own texture
  (`Services.Root`'s `OverlayUIPanelService` + `Shared`'s `OverlayUICompositeFeature`). If a timeline
  ever draws nothing again, those two are the first thing to check, not this file.
- `Timelines/Drawers/TimelineItemsDrawer.cs` — clip/point rendering (points at a pinned pixel width,
  see `PointWidthPx`), click resolution via a point-query against the same spatial tree, and the
  drag-to-move gesture (threshold, cosmetic live-preview, commit as `ItemsDragged`).
- `Timelines/LevelTimelineView.cs` / `LocalTimelineView.cs` — how real level data feeds the
  generic timeline framework (`RebuildFromLevelState`/`RebuildTracks`, full-rebuild-not-diff policy
  on every `LevelEditor.AnyApplied`).
- `ViewsUnmanaged/Resources/BaseLevelResourceView.cs` — the shared add/remove/reimport/preview
  wiring every resource tab (`LevelTexturesView`/`LevelFontsView`/`LevelAudiosView`) extends;
  read this before adding a new resource category.
- `ViewsUnmanaged/EditorInputCameraView.cs` — multi-pointer pan/pinch-zoom input state machine
  (mobile + desktop unified). **On a mouse the left button is the primary one and does all three**:
  drags gizmo handles, pans when dragged, selects when clicked (within `ClickTolerance`); the middle one
  also pans. The right button has **none of those three roles** — it belongs to the preview avatar
  when one exists (`KeyboardMouse` Absolute mode holds a button to follow the cursor and reads the
  mouse straight off the Input System, so it cannot be routed through this view), pointed there by
  `EditorAvatarService`/`ControlService.OverrideHoldButton` for as long as this screen is up, and to
  the **context menu** when one does not (`EditorInputRoles.ResolveSecondaryPress`, watched through a
  `SecondaryPressGesture` rather than folded into the pointer state machine — a press with no role
  must never become an `Entry`). **A finger
  has no second button to move steering onto, so it takes turns with the avatar instead**: while the
  preview player exists, every touch loses all three roles (`SetAvatarOwnsTouch`, pushed by
  `EditorAvatarService` on avatar create/destroy) and the viewport goes deaf — no pan, no pinch (the
  second finger never becomes an entry either), no tap-to-select, no gizmo drag. A pen sides with the
  mouse, not the finger. The whole table is `Utils/EditorInputRoles` (pure, so it is testable at
  all — a `PointerDownEvent` cannot be constructed in EditMode), and the split is
  `Entry.Pans`/`Entry.Interacts`/`Entry.Selects`, assigned once on pointer-down; a press with none of
  the three is dropped before it ever becomes an entry, since every mouse button shares one `pointerId`
  and an entry made for the steering button would block the next real press. Taking ownership mid-drag
  **ends** the running touches (up event first, so `GizmosInputService` commits normally) rather than
  dropping them.
- `InspectorEffect/Groups/InspectorEffectColorView.cs` — swaps visible fields by `EffectColorType`,
  opens the shared `GradientEditorView` modal, and is reused in "draft" mode by `EffectEditorView` —
  read before adding a new `EffectColorType` variant.
- `Services/PrefabModeService.cs` — the entire Prefab Mode enter/exit mechanism in ~100 lines; read
  its own doc comment (explains why it repoints `GameData` scope pointers instead of building a
  synthetic `Level`/undo stack) before touching Prefab editing flow.
- `Services/GizmosInputService.cs` — by far the largest service here: hit-test, per-mode drag state
  machine, the "write live values straight into the native keyframe slot, commit an operation only
  on release" trick, and per-track keyframe-add-on-first-drag. Read it with `GizmosOverlayService.cs`
  (handle reconciliation + per-piece layer allocation) and `Utils/GizmosMath.cs` as one unit.
