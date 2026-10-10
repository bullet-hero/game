# CLAUDE.md - Assets/Code/GameEditor

This file is scoped to the `GameEditor` asmdef - the engine/UI-agnostic level-*editing* domain
logic: an operation/command pattern implementing undo/redo over `Level`/`LevelMeta`/`LevelState`.
Depends on `Core`, `Shared`. **Not** depended on by `GamePlayer` - this is edit-time only. Consumed
by `Services.GameEditor` (the VContainer scope + UI Toolkit screens; see that folder's own
`CLAUDE.md` for the UI-facing side of the level editor - selection, timelines, inspector).

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, etc.) - this file only adds folder-local context.

**This layer's documentation is per-subfolder.** Each file below loads only when you touch a file in
that folder.

## Folder index

| Folder | File |
|---|---|
| `Agent/` | `Agent/CLAUDE.md` |
| `Base/` | `Base/CLAUDE.md` |
| `Composites/` | `Composites/CLAUDE.md` |
| `Operations/` | `Operations/CLAUDE.md` |
| `Raw/` | `Raw/CLAUDE.md` |
| `Services/` | `Services/CLAUDE.md` |
| `Tests/` | `Tests/CLAUDE.md` |

## Mental model

**The in-game editor is easy to confuse with Unity Editor tooling, and one clarification is worth
repeating**: `Services.GameEditor`'s viewport gizmos (`GizmosModeService` / `GizmosOverlayService` /
`GizmosInputService`) are this editor's own drag handles, built out of ordinary inframe render
objects. They are unrelated to `MonoBehaviour.OnDrawGizmos` and call no Unity Editor gizmo API.
`Assets/Code/GameEditor/` is the editing domain logic; `Assets/Code/Services/GameEditor/` is the
VContainer scope and the UI Toolkit screens wrapping it.

Every edit to a level is a `LevelEditorOperation` instance: `Init(...)` captures parameters,
`Redo(level, meta, ref levelState)` applies them (also called for the *first* execution - Execute
just calls Redo), `Undo(...)` reverts. Operations are **pooled, not `new`'d** - `OperationPool`
reflects over every `LevelEditorOperation` subclass at static-init and keeps one `ObjectPool<T>`
per concrete type. `OperationBuffer` is the undo/redo facade over `OperationGraph`, a branching tree
(`Docs/Architecture/OPERATION_GRAPH.md`).
`LevelEditor` is the facade tying them together (`Execute`/`Undo`/`Redo`/`Clear`) and is what
callers actually hold onto; it emits `UndoApplied`/`RedoApplied`/`AnyApplied` (UniRx).
`UndoApplied`/`RedoApplied` mean a step through history (Ctrl+Z/Ctrl+Y, a History jump) and nothing
else - a fresh `Execute` fires `AnyApplied` alone, so anything that must follow every edit listens
there. `OperationBuffer.BufferUpdated` fires AFTER the operation has run (`LevelEditor` calls
`NotifyApplied`), never when the pointer merely moves, so a listener reads the edited level.

**`Execute` never leaves a failed edit in the history.** It still records BEFORE it applies (the
object-budget lag, `OperationGraph.RetainedObjects`), and takes the node back with
`OperationGraph.TryRetractLast` when `Redo` throws (logged, rethrown) or the operation reports
`WasRefused` - the way an operation declines (no write, `Undo` a no-op). Either way it releases the
operation, fires no signal and returns `false`, so a caller reads nothing off it afterwards.
`OpGroup.Redo` is atomic over exceptions, and a group is refused only when every child is.

**Caller-side pattern** (from `Services.GameEditor` or elsewhere):
```csharp
var op = operationPool.Get<OpLevelObjectName>();
op.Init(objectId, newName);
levelEditor.Execute(op, level, meta, ref levelState);
```
Never mutate `Level`/`LevelMeta`/`LevelState` fields directly outside an operation - that's what
breaks undo/redo.

## Why three data targets (`Level`, `LevelMeta`, `LevelState`)

- **`Level`** (`BH.SDK.Models`) - the persisted/serialized model (what gets saved to disk).
- **`LevelMeta`** - persisted level metadata (name, description) - separate from `Level` itself.
- **`LevelState`** - the runtime/native-collection mirror (`NativeListedHashMap`s, `Frame2Id`
  interval index, `ShapeInstances`, ...) that `GamePlayer`'s jobs actually read every frame.

Most operations must keep both in sync in one atomic step (see `OpLevelObjectSpan`'s
`Frame2Id` remove+re-add, `OpLevelAddTextureResource`'s `ShapeInstances.AddTexture` alongside the
`Level.Resources.Textures.Add`). `LevelStateBuilder` (`Core`, injected as `StateBuilder` on every
operation via `Construct`) is what actually builds/adds/removes `LevelState` entries for a whole
object (`AddObject`/`RemoveObject`) - reach for it before hand-rolling native-collection writes.

## Naming conventions

- `Operations/Objects/` is dominated by the 26-file `OpLevelObjectEffectXxx` family
  (Render/Loop/ParticleCount/Lifetime/Shape/Angle/Scale/Color/Gravity/Velocity/OrbitalVelocity/...).
  Despite the `OpLevelObject` prefix these subclass `EditEffectResourceOperation<TValue>` and edit a
  shared `EffectData` **resource** by `EffectId`, not one object by `ObjectId` - see the `Base/`
  entry. Only `OpLevelObjectEffectId` (which preset an `EffectObject` points at) is an actual
  per-object edit.
- Operation class names: `Op<Scope><Subject>[<Detail>]` - `OpLevel...` for level-model edits,
  `OpMeta...` for `LevelMeta`, `OpKey...` for structural keyframe ops, `OpKey...Value` for in-place
  keyframe value edits, `OpGameKey...`/`OpGameKey...Value` for level-global event-track keyframes
  (Camera/PostProcessing/Player/most `GameEvents` tracks, e.g. `OpGameKeyTheme`). Matches folder
  placement (`Operations/Objects/`, `Operations/Keyframes/`, `Operations/KeyframeValues/`,
  `Operations/Resources/`, `Operations/Audio/` - `LevelTrack`/`AudioId`-scoped field edits (its
  keyframe ops, `OpKeyVolume`/`OpKeyStereoPan`, sit in `Keyframes/`), backed by
  `Base/AudioTrackFieldOperation`/`AudioKeyframeOperation`/`AudioKeyframeValueOperation`,
  the level-track counterparts of `UpdateValueOperation`/`KeyframeOperation`/`KeyframeValueOperation` -
  `Operations/LevelKeyframes/` + `Operations/LevelKeyframeValues/` - backed by `Base/LevelKeyframeOperation`
  (`ILevelKeyframeOperation` mirrors `IKeyframeOperation`'s non-generic surface), loose files
  directly under `Operations/` for level/meta-level ops with no more specific bucket).
- `OperationNameKey` - a localization-key-shaped string (`"op_level_object_name"`,
  `"op_game_create-rect-object"`) shown in editor UI/undo history; not a display string itself.
  Inconsistent `_`/`-` separators across existing files - match the nearest sibling file, don't
  invent a third convention.
- One keyframe field = one `OpKeyXxx`/`OpKeyXxxValue` pair (Position, Rotation, Scale, Size,
  AnchorMin, AnchorMax, Pivot, ShapeColor, ShapeUV, TextColor, TextFontSize, TextAppearing,
  TextFillment) - adding a new animatable field means adding both,
  plus wiring `KeyOperationTypes` in `Services.GameEditor`.
