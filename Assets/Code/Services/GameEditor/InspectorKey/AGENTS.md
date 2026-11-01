# AGENTS.md - `Assets/Code/Services/GameEditor/InspectorKey`

Read `Assets/Code/Services/GameEditor/AGENTS.md` first - it carries the composition root, the folder
index and the assembly-wide conventions. This file is folder-local. The full text of everything below
is `Docs/Editor/INSPECTOR.md`, "Keyframe tab".

The right-panel "Keyframe" tab. `InspectorKeyView` + `Tracks/InspectorKeyValueTrackView.cs` are the
routing/generic-base pair - read both together.

## Invariants and traps

- **Three dictionaries by three interfaces, not one** - `IInspectorKeyTrackView` (object tracks),
  `IInspectorAudioKeyTrackView`, `IInspectorEventKeyTrackView`; `Utils/KeySelectionGrouping.Split`
  buckets per (domain, `KeyTrack`). A new `KeyTrack` needs all four tables ("One track, four tables").
- **EVERY touched track is bound and visible at once**; each binds a SET (`Tracks/KeyTrackTargets.cs`)
  and the owner travels WITH the frame.
- **Subscribe `OnChanged`, never `OnAdd`/`OnRemove`**; rebinds coalesce via `Root.schedule.Execute`.
- **Hold targets by id, re-resolve on read** - `OpLevelChangeObjectType` replaces the instance.
- **The "already this value" check sits INSIDE the fan-out**, per target
  (`EditorExtensions.ExecuteForEach`'s `Func<TOp,TTarget,bool>`), never on the representative.
- **Ease fills a batch, never executes** - `AddSetEase(GroupBuilder, EaseType)`, one undo step across
  tracks; `CurrentEase` is `EaseType?` (null = disagree).
- **The frame field is disabled for several keys** - `Frame` is unique per track (`RuleCollectionUnique`).
- **A disagreement is `MixedValueUI`'s call** (`showMixedValue`, `.mixed-value`,
  `IMixedAware.SetMixed(ValueMixedMask)`): write the VALUE first, the flag second, clear it on agreement.
- **ThemeRef picking goes through the injected `IThemeRefPicker`** (`ThemeRefSelectorView`, one
  `RegisterViewUnmanaged` registration); never reintroduce a static bridge.
- **A bounded number is a `BoundedFieldRow`**, never a bare `FloatField` (`PostProcessing/*` is the
  model); `FieldSpec` is the older form, left as it is.
- **Radians everywhere but the UI boundary** - only `InspectorKeyRotationView` via `Utils/AngleUnits`.
- **A leaf's `Unbind` is unconditional and idempotent.**
