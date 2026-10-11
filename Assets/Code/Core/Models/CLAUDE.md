# CLAUDE.md - `Assets/Code/Core/Models`

Read `Assets/Code/Core/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local; the full text of everything below is
`Docs/Architecture/RUNTIME_MODEL.md` unless a line names another doc.

## Folder index

- **(root)** - `LevelState` lives one level up; here: `AudioLoadMode` (ZERO = `DecompressOnLoad`),
  `ThemeMatrix`, `ProtectedEnvelope` (`NeedsPassphrase` is answered by ASKING), `RandomSource`,
  `RandomKey`, `EffectPropertyType`, `FrameData`, `LevelMetaInfo`, `ResourceContext`, `TimeData`.
- **`Controls/`** - `PlatformKind`, `InputPlatformRules`, `ControlDeviceMask`.
- **`Groups/`** - the `LevelState` sub-structs; `TextsGroup`/`CurvesGroup`/`ColorCurvesGroup` are
  the managed ones.
- **`Instances/`** - per-object runtime-only structs (`RectInstance`, `AudioInstance`,
  `EffectInstance`, `TextInstance`).
- **`KeyStates/`** (+ `PostProcessing/`) - keyframe + still-tagged value, `IKeyframeState`.
- **`States/`** - non-keyframed values; `Effects/` (the 7 `EffectXxxState`s + `EffectState`, read
  that first), `Audio/` (one per mixer effect), `PostProcessing/` (one per URP volume effect).
- **`Interfaces/`** - constrain helpers `where T : unmanaged, IXxxState` (no boxing).
- **`Primitives/`** - `ResourceId` (runtime only), `FrameIndex` (render-buffer index, `0` = camera).
- **`Components/`** - ECS components; build them via `Utils/ComponentUtils.CreateXxx`, not inline.
- **`Scriptables/`** - presets consumed by `GameResources`.

## Invariants and traps

- **`LevelState` is NOT `unmanaged`** and never enters a job; jobs take groups, so job-read groups
  stay unmanaged and managed data (`Texts`, `Curves`, `ColorCurves`) sits in groups *beside* them.
- **`IdsGroup.Frame2Id` holds the RESOLVED span, `RectInstance.startFrame` the AUTHORED one** -
  swapping them is silent; teardown walks `Instances.ObjectTypes`, never the interval tree.
- **Every group copies one shape**: capacity constructor, `Add`/`AddDefault`(/`AddInframe`),
  `Remove`/`Clear`, `Dispose`. A managed group must stay safe to copy by value.
- **Versions are content hashes, never counters.** `EffectInstancesGroup.StateVersions` (`xxHash3`):
  `SetState` is an edit, `SetStatePerFrame` leaves the version alone; never index `States` to write.
  `TextsGroup` hashes `(Text, Mask)` and folds 0 to 1 (`NullVersion`). `EffectState.curvesHash`
  folds curve content in.
- **Managed groups are threaded into the owning group's write methods** (`AddDefault(obj,
  framerate, texts)`, `AddState(..., curves, ...)`); providers copy them per `Apply`, main thread.
- **`ColorCurvesGroup` is keyed by keyframe FRAME** - a keyframe move must re-key it
  (`AddManaged`/`RemoveManaged`); null curves become shared neutrals on the way in.
- **Inframe objects** get one keyframe per field and ids from `ObjectId.MaxInframeValue` downward;
  anything that changes is driven per frame (`SetInframeShape`/`SetInframeCollider`/
  `SetInframeColor`, `RectInstancesGroup.SetInframe`); `ColliderId` has no default.
- **`CheckpointKeyState` is a mirror nothing reads** (`Utils/CheckpointMath` reads the level) - keep
  it in lockstep anyway.
- **ColorCurves breaks the PostProcessing 1:1 shape**: no `ColorCurvesState`; `ColorCurvesFrameData`
  carries an ADDRESS (`Docs/Issues/COLOR_CURVES_HISTORY.md`).
- **Controls: Permitted (static, per platform, here) vs Present (runtime, driver's `IsPresent`)** -
  do not conflate; `InputPlatformRules` takes the platform as an ARGUMENT.
- **Preset `AudioResourceId`/`FontResourceId` are FROZEN** - hand-authored, recorded in
  `GamePresetCatalog`; never renumber or reuse. `ShapePresetLibraryScriptable` is generated output;
  `GameResourceMetaScriptable` is one asset per license, read via `GameResourceMetaRegistry`.

## Determinism

A random value is `HashRandom.Hash(seed, frame, layer, startFrame, track, channel)` - addressed by
what the author typed (`RandomSource` + `RandomKey`, effective layer via `LayerMath.GetGlobalLayer`,
never `ObjectId`). `RandomTracks` ids are append-only; the seed ladder lives in `SettingsGroup`
(`ResolveSeed`, `GenerateSeed` is the only draw). Full text: `Docs/Architecture/RANDOMNESS.md`,
"How `Core` resolves a value at runtime".
