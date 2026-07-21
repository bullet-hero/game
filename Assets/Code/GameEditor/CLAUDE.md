# CLAUDE.md — Assets/Code/GameEditor

This file is scoped to the `GameEditor` asmdef — the engine/UI-agnostic level-*editing* domain
logic: an operation/command pattern implementing undo/redo over `Level`/`LevelMeta`/`LevelState`.
Depends on `Core`, `Shared`. **Not** depended on by `GamePlayer` — this is edit-time only. Consumed
by `Services.GameEditor` (the VContainer scope + UI Toolkit screens; see that folder's own
`CLAUDE.md` for the UI-facing side of the level editor — selection, timelines, inspector).

Read root `CLAUDE.md` first for project-wide rules (only `.cs`/`.md` edits, no `.asmdef` creation,
English-only comments, empty keyframe collections are valid data, etc.) — this file only adds
folder-local context.

## Mental model

Every edit to a level is a `LevelEditorOperation` instance: `Init(...)` captures parameters,
`Redo(level, meta, ref levelState)` applies them (also called for the *first* execution — Execute
just calls Redo), `Undo(...)` reverts. Operations are **pooled, not `new`'d** — `OperationPool`
reflects over every `LevelEditorOperation` subclass at static-init and keeps one `ObjectPool<T>`
per concrete type. `OperationBuffer` is the undo/redo `CircularBuffer<LevelEditorOperation>` pair.
`LevelEditor` is the facade tying them together (`Execute`/`Undo`/`Redo`/`Clear`) and is what
callers actually hold onto; it emits `UndoApplied`/`RedoApplied`/`AnyApplied` (UniRx).

**Caller-side pattern** (from `Services.GameEditor` or elsewhere):
```csharp
var op = operationPool.Get<OpLevelObjectName>();
op.Init(objectId, newName);
levelEditor.Execute(op, level, meta, ref levelState);
```
Never mutate `Level`/`LevelMeta`/`LevelState` fields directly outside an operation — that's what
breaks undo/redo.

## Why three data targets (`Level`, `LevelMeta`, `LevelState`)

- **`Level`** (`BH.SDK.Models`) — the persisted/serialized model (what gets saved to disk).
- **`LevelMeta`** — persisted level metadata (name, description) — separate from `Level` itself.
- **`LevelState`** — the runtime/native-collection mirror (`NativeListedHashMap`s, `Frame2Id`
  interval index, `TextureInstances`, ...) that `GamePlayer`'s jobs actually read every frame.

Most operations must keep both in sync in one atomic step (see `OpLevelObjectStartFrame`'s
`Frame2Id` remove+re-add, `OpLevelAddTextureResource`'s `TextureInstances.AddTexture` alongside the
`Level.Resources.Textures.Add`). `LevelStateBuilder` (`Core`, injected as `StateBuilder` on every
operation via `Construct`) is what actually builds/adds/removes `LevelState` entries for a whole
object (`AddObject`/`RemoveObject`) — reach for it before hand-rolling native-collection writes.

## `Base/` — operation base classes (read before adding a new `OpXxx`)

Pick the narrowest base that fits; only fall back to a bare `LevelEditorOperation` subclass when
none of these match (see "Direct `LevelEditorOperation`" below).

- **`LevelEditorOperation`** — the abstract root. `Redo`/`Undo` take `(Level, LevelMeta, ref
  LevelState)`; `Reset()` is the pool-release hook (must null/zero every field so a pooled instance
  never leaks state into its next `Init`); `StateBuilder` is injected by `OperationPool` at
  creation, not by the caller.
- **`UpdateValueOperation<TValue>`** — single scalar/value edit across up to 3 independently
  toggleable targets (override `ActiveLevel`/`ActiveMeta`/`ActiveLevelState` + the matching
  `GetValue`/`SetValue` overload pair per target). Used for level-wide settings and meta fields
  (`OpLevelSettingsFramerate`, `OpMetaLevelName`, `OpMetaLevelDescription`). Unused target overloads
  default to `throw new NotImplementedOperation()` — only override the pair(s) you actually enabled.
- **`EditObjectOperation<TValue, TObject>`** — same idea as `UpdateValueOperation` but scoped to one
  `RectObject` by `ObjectId` (`ActiveLevel`/`ActiveState` only — no meta target). This is the
  workhorse for simple single-field object edits (`Operations/Objects/*` — Name, Visible, Layer,
  ColliderId's siblings, StartFrame/EndFrame, TextureId). Both `UpdateValueOperation` and
  `EditObjectOperation` cache the *previous* value in an `OperationValueCached<TValue>` on Redo so
  Undo can restore it without re-deriving it.
- **`CreateObjectOperation<TObject>`** (`TObject : RectObject, new()`) — object creation. `Redo`
  builds a brand-new object with a fresh `ObjectId` only on the *first* call (cached afterward via
  `OperationValueCached<TObject>`, so redo-after-undo re-adds the exact same instance/id rather than
  minting a new one); `Undo` removes it. Leaves only implement `NewObjectNamePrefix` and
  `UpdateCreatedObject` (type-specific field seeding — often empty, see `OpLevelCreateRectObject`).
- **`KeyframeOperation<TObject, TKeyframe, TKeyState>`** — structural Add/Remove/Move of a single
  keyframe on one track of one object (`Operations/Keyframes/*`, `IKeyframeOperation` non-generic
  surface for callers that only have a `System.Type`, e.g. `LocalTimelineView` /
  `KeyOperationTypes`). All the hard parts — sorted-list binary search (`FindIndexByFrame`,
  `FindInsertIndex`, `FindNearest`), keeping the SDK's `List<TKeyframe>` and the native
  `NativeListedHashMap<ObjectId, TKeyState>` group in lockstep, the Move-onto-occupied-frame no-op
  (`MoveSkipped`) — live here once; leaves implement only 4 abstract accessors
  (`GetKeyframes`/`GetGroup`/`ToState`/`BuildNewKeyframe`). **Read the class-level XML doc comment
  on `InsertState`** before touching it — it explains why a naive `group.SetSlice`/`SetRange` here
  silently corrupts trailing entries (this bit a real bug once).
- **`KeyframeValueOperation<TObject, TKeyframe, TKeyState>`** — in-place edit of an *existing*
  keyframe's payload/ease (Frame never changes — that's `KeyframeOperation`'s Move). Deliberately a
  separate hierarchy from `KeyframeOperation` even though it duplicates the tiny sorted-search
  helper, to keep "structural" and "value edit" concerns from tangling. `Operations/KeyframeValues/*`
  (`IKeyframeValueOperation` mirrors `IKeyframeOperation`'s non-generic-surface role, consumed by
  `InspectorKeyXxxView` track views).
- **`NotImplementedOperation`** — thrown by the unused `GetValue`/`SetValue` overload pair on
  `UpdateValueOperation`/`EditObjectOperation` when a target you didn't opt into gets called; not a
  general-purpose exception type.

### Direct `LevelEditorOperation` subclasses

Reach past the bases above when an edit touches more than one field/target atomically, or needs
custom state bookkeeping the bases don't model:
- `OpLevelDeleteObject`, `OpLevelChangeObjectType` — whole-object remove/replace via
  `StateBuilder.AddObject`/`RemoveObject`.
- `OpLevelObjectColliderId` — needs `levelState.TextureInstances.Colliders` updated in lockstep with
  the model field; `EditObjectOperation` has no hook for a side-channel state write like that.
- `OpLevelObjectMove` — drag-gesture op: shifts `StartFrame`/`EndFrame`/`Layer` together in one undo
  step (three separate `EditObjectOperation`s would need three undo presses to revert one drag).
- `OpLevelObjectParent` — reparenting can transitively stretch ancestor frame ranges to keep the
  invariant "a parent spans its child's full `[StartFrame, EndFrame]`"; caches every stretched
  ancestor's old range (parallel lists) so Undo reverts the whole chain atomically.
- `Operations/Resources/*` — resource add/remove/update (textures/fonts/audio/colliders) via
  `RegistryManager` (`Core.Services`). **Redo/Undo are asymmetric by design**: Add's first Redo
  performs the actual (async-triggered-elsewhere, but already-completed-by-the-time-this-runs)
  registration; Undo only removes the persisted-list entry, it does **not** reload memory on a
  subsequent Redo — a redo-after-undo relies on the level's "Reimport" flow to actually get the
  resource back into `RegistryManager`. Read the comment block in `OpLevelAddTextureResource`
  before changing this family.

## Naming conventions

- Operation class names: `Op<Scope><Subject>[<Detail>]` — `OpLevel...` for level-model edits,
  `OpMeta...` for `LevelMeta`, `OpKey...` for structural keyframe ops, `OpKey...Value` for in-place
  keyframe value edits. Matches folder placement (`Operations/Objects/`, `Operations/Keyframes/`,
  `Operations/KeyframeValues/`, `Operations/Resources/`, loose files directly under `Operations/`
  for level/meta-level ops with no more specific bucket).
- `OperationNameKey` — a localization-key-shaped string (`"op_level_object_name"`,
  `"op_game_create-rect-object"`) shown in editor UI/undo history; not a display string itself.
  Inconsistent `_`/`-` separators across existing files — match the nearest sibling file, don't
  invent a third convention.
- One keyframe field = one `OpKeyXxx`/`OpKeyXxxValue` pair (Position, Rotation, Scale, Size,
  AnchorMin, AnchorMax, Pivot, TextColor, TextFontSize, TextureColor, TextureUV) — adding a new
  animatable field means adding both, plus wiring `KeyOperationTypes` in `Services.GameEditor`.

## `Composites/` and `Values/`

- **`Composites/`** — typed field-editing widgets for the SDK's polymorphic `IFloat`/`IVector2`/
  `IColor` "Value" interfaces (each has Value/RandomMinMax/... variants selected by a
  `DropdownField`). `IValueView<TValue>` is the contract (`Bind`/`Unbind`/`ValueChanged`
  `IObservable<TValue>`); `FloatValueView`/`Vector2ValueView`/`Color4ValueView`/`Color3ValueView` are the concrete
  leaves, `Vector2Fields` a smaller reusable "X/Y pair" building block used both inside
  `Vector2ValueView` and directly by UV editing (concrete `Vector2Value`, no dropdown needed).
  Deliberately **Operation-agnostic** — they only ever emit a brand-new `TValue` on change; the
  owning `Services.GameEditor` view decides how to turn that into an `Execute(...)` call. This is
  what lets one view be reused unmodified across every track sharing that value shape (e.g.
  Rotation and FontSize both `IFloat`).
  - Switching the dropdown variant carries the current scalar/point over as a seed instead of
    resetting to 0/default — preserves the author's place mid-edit. Copy this when adding a new
    variant to any of these.
  - `BaseCompositeField<TField>`/`FloatCompositeField`/`IField` are an older, mostly-stubbed
    parallel abstraction (`OnTypeChanged` still has a `// TODO operation` placeholder) — treat as
    legacy/in-progress, prefer the `IValueView<T>` family above for anything new.
- **`Values/OperationValueCached<T>`** — the tiny "was this Set yet" cache struct
  (`UpdateValueOperation`/`EditObjectOperation`/`CreateObjectOperation` all hold one or more of
  these). Not related to `Composites`/UI despite the folder split — this is pure operation-side
  bookkeeping.

## `Services/`

- `OperationBuffer` — undo/redo `CircularBuffer<LevelEditorOperation>` pair with dirty-tracking
  (`IsDirty` compares live undo depth against a `ResetDirty()` checkpoint, e.g. "since last save");
  pushing a new op after undoing clears the redo branch (`_dirtyBranchChanged` flags if that branch
  contained the save checkpoint).
- `OperationPool` — reflects `ReflectionUtils.GetImplementations<LevelEditorOperation>()` once
  (static ctor) to build one `ObjectPool<T>` per concrete operation type; `Get<TOp>()`/`Get(Type)`
  both exist because some callers (timeline drag/drop) only have a `System.Type` at hand. Always
  pair `Get` with either an `Execute` (pool releases it on `LevelEditor.Clear()`, when it eventually
  ages out of the undo buffer) or an explicit `Release` if you decide not to execute it after all.

## Testing

- `Tests/KeyframeOperationTests.cs` — EditMode tests for `KeyframeOperation<,,>`'s protected static
  sorted-list helpers (`FindIndexByFrame`/`FindInsertIndex`/`FindNearest`), exercised through a
  minimal `PosKey`/`Float2KeyState` stand-in subclass. No `.asmdef` exists yet for this folder — per
  root CLAUDE.md's Testing section, put new tests here anyway and ask the author to add
  `GameEditor.Tests.asmdef`.
- Coverage priority per root CLAUDE.md: the sorted-list/native-collection helpers in `Base/` and any
  new plain math/data logic are the highest-value target here (no Unity dependency, pure logic) —
  concrete `OpXxx` leaves are mostly thin glue and lower priority unless they carry nontrivial logic
  of their own (`OpLevelObjectParent`'s ancestor-stretching, `KeyframeOperation`'s Move-skip check).
