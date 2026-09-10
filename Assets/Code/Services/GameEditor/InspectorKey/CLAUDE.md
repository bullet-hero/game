# CLAUDE.md — Assets/Code/Services/GameEditor/InspectorKey

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first — it carries the composition root, the folder index and the assembly-wide conventions. This file is folder-local.


## InspectorKey/

right-panel "Keyframe" tab: `InspectorKeyView` routes through **three**
  dictionaries by three interfaces, not "one of 10 leaves" — see the InspectorKey/ note below.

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
