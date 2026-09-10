# CLAUDE.md — Assets/Code/GameEditor

This file is scoped to the `GameEditor` asmdef — the engine/UI-agnostic level-*editing* domain
logic: an operation/command pattern implementing undo/redo over `Level`/`LevelMeta`/`LevelState`.
Depends on `Core`, `Shared`. **Not** depended on by `GamePlayer` — this is edit-time only. Consumed
by `Services.GameEditor` (the VContainer scope + UI Toolkit screens; see that folder's own
`CLAUDE.md` for the UI-facing side of the level editor — selection, timelines, inspector).

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, etc.) — this file only adds folder-local context.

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
  interval index, `ShapeInstances`, ...) that `GamePlayer`'s jobs actually read every frame.

Most operations must keep both in sync in one atomic step (see `OpLevelObjectSpan`'s
`Frame2Id` remove+re-add, `OpLevelAddTextureResource`'s `ShapeInstances.AddTexture` alongside the
`Level.Resources.Textures.Add`). `LevelStateBuilder` (`Core`, injected as `StateBuilder` on every
operation via `Construct`) is what actually builds/adds/removes `LevelState` entries for a whole
object (`AddObject`/`RemoveObject`) — reach for it before hand-rolling native-collection writes.

## Prefab Mode / `TargetScope`

Every `LevelEditorOperation` also carries `TargetScope` (`IObjectScope`) and `TargetCounter`
(`IObjectIdCounter`), pinning which object dictionary/id-counter it reads/writes: `level.Game` by
default, or a `Prefab`'s own template while editing it in **Prefab Mode** (entered via
`Services.GameEditor`'s `PrefabModeService`). `Services.GameEditor`'s `EditorExtensions.Execute` sets
`TargetScope` once, right before an operation's first `Redo`, and it's replayed against that pinned
scope for the operation's whole undo/redo lifetime — every operation base below (`EditObjectOperation`,
`CreateObjectOperation`, `KeyframeOperation`, `KeyframeValueOperation`, and the `Audio*Operation`/
`LevelKeyframeOperation` families) reads `TargetScope ?? level.Game` instead of `level.Game` directly.
`LevelEditorOperation` is injected with a `PrefabMaterializer` (alongside `StateBuilder`) via
`Construct` for this reason; `OperationPool`'s constructor takes the `PrefabMaterializer` it threads
through, same as `StateBuilder`.

Two consequences worth knowing before touching any operation base:
- An edit whose `TargetScope` is a `Prefab` (made *inside* Prefab Mode, editing the template itself)
  has no corresponding `LevelState` entry to write — only a placement's *materialized* copy does — so
  `ActiveState` writes are skipped whenever `(TargetScope ?? level.Game) != level.Game`.
- `LevelEditor.Execute`/`Redo`/`Undo` all call a private `ResyncIfPrefabScoped` before firing
  `UndoApplied`/`RedoApplied`/`AnyApplied`: if the edit landed inside a Prefab template,
  `PrefabMaterializer.Resync` fans it out to every placement referencing that template; if the edit
  targeted a placement's own fields directly (e.g. dragging it), it resyncs that placement's own
  materialized children instead. This is core undo/redo plumbing now, not an edge case.

## Flattening a placement — `Operations/Objects/OpLevelObjectPrefabFlatten.cs`

The inverse of placing, and Unity's own "Unpack Prefab": the link to the template goes, every object
the placement materialized stays exactly where it is as an ordinary object. **The materializer is
never called** — that is the whole difference from `OpLevelObjectPrefabId`, whose `DestroyPlacement`
deletes those copies. The operation replaces each `PrefabObject` with a plain `RectObject` under the
same `ObjectId`, so children keep pointing at it, and caches the originals for `Undo`. In `LevelState`
the two differ only by their `ObjectType` tag, so the entry leaves and comes back — the same
remove/add `OpLevelChangeObjectType` does, and the reason that operation still refuses a placement
outright.

**It takes the placement's whole CHAIN, and that is correctness rather than convenience.** A template
holding a nested placement materializes flat: the nested placement is copied as an ordinary entry
that is still `PrefabObject`-typed, and its own `ObjectIds` names ids in the TEMPLATE's scope.
`PrefabMaterializer.FindPlacements` skips such a copy for exactly one reason — its id appears as a
value in the outer placement's `ObjectIds`. Flatten the outer one without it and that reason is gone:
the copy reads as a genuine placement, and the next resync of the inner template writes refreshed
objects over host ids belonging to something else. `Core.Tests`' `PrefabFlattenResyncTests` is that
scenario end to end. The chain is collected on the FIRST `Redo` and cached, since it is read off the
very tables the operation clears.

A placement that is itself another placement's materialized copy is **refused** (one log line, an
empty step): its owner's next resync would put it back, so the owner is what has to be flattened —
and the chain takes this one along. The SDK owns the pure half (`BH.SDK.Utils.PrefabFlattenUtils`)
so the operation and the `mod_prefab_flatten` generator cannot drift; `Services.GameEditor`'s
`PrefabFlattenService` owns the three UI surfaces and the confirmation they share.

## Per-instance prefab overrides (`Modifications`) — `Base/ModificationRecorder.cs`

A direct edit landing on a **materialized prefab child** (outside Prefab Mode) must not just mutate
that copy — the next `PrefabMaterializer.Resync` would throw the copy away and rebuild it from the
template. Instead the edit is *also* recorded as a `Modification` on the owning `PrefabObject`
placement, which `PrefabMaterializer.ApplyModifications` re-applies after every
materialize/resync. See the SDK's CLAUDE.md ("Prefab system") for the data shape
(`ModificationKey` = template-inner `ObjectId` + `[JsonProperty]` field path).

`ModificationRecorder` (a plain `public static` class, deliberately not a member of
`LevelEditorOperation` — so `Services.GameEditor`'s UI can call it too, and so it can reach
`PrefabMaterializer.TryFindOwningPlacement` without the CS0176 shadowing workaround an inherited
property would need) has three entry points: `TryFind` (read-only status query),
`Record` (write the override, hand back the previous value), `Revert` (restore it on Undo).

**Opting an operation in = override `ModificationPath` to a `Names.Xxx` constant.** `null` (the
default) means that field never participates. Three bases implement the plumbing:

- `EditObjectOperation<,>` — records the scalar `Value` itself, per field.
- `KeyframeOperation<,,>` / `KeyframeValueOperation<,,>` — record the **whole current keyframe
  list** (`GetKeyframes(obj).CopyList()`), i.e. a *track-level* override, not a per-keyframe one.
  There is no way to override one keyframe of a track independently — by design.

Three rules that are easy to get wrong:
- **Always pass the operation's own pinned scope**, `TargetScope ?? level.Game`. `ObjectId`
  numbering is scope-relative (every `IObjectScope` mints from 1), so searching the wrong scope isn't
  a harmless miss — it can false-positive against an unrelated object sharing that numeric id.
- **Don't add a "skip if in Prefab Mode" guard.** `TryFindOwningPlacement` already returns false for
  a scope's own natively-authored content, which is exactly the case that must record nothing; a
  blanket guard would additionally break the legitimate case of editing a *nested* placement's
  already-flattened children while inside that template's Prefab Mode.
- Recording is re-derived on **every** `Redo`, not just the first — matching
  `OperationValueCached`'s "capture what was there right before this specific application"
  semantics.

Removal has its own two operations, both targeting the **placement** (not the overridden child) so
`ResyncIfPrefabScoped`'s `IObjectTargetedOperation` case fires and the field visibly snaps back to
the template's value: `OpLevelObjectRemoveModifications` (a subset of keys — the Inspector's
per-entry `x` button, or one `OverrideToggle` bound to several paths at once, e.g. Text Alignment's
Horizontal+Vertical reverting as one undo step) and `OpLevelObjectClearModifications` (all of them).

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
  (`OpLevelSettingsFramerate`, `OpLevelSettingsSeed`, `OpMetaLevelName`, `OpMetaLevelDescription`).
  `OpLevelSettingsSeed` is the one where the two targets deliberately hold **different** numbers: the
  model keeps what the author typed (0 included, meaning "reroll every run"), while `LevelState`
  keeps what playback actually runs on, resolved through `SettingsGroup` and never zero. Unused target overloads
  default to `throw new NotImplementedOperation()` — only override the pair(s) you actually enabled.
- **`IObjectTargetedOperation`** (`ObjectId TargetObjectId`) — not a base class, a marker interface
  implemented by `EditObjectOperation<,>` and every direct `LevelEditorOperation` subclass editing
  one existing object by id. It exists so `LevelEditor.ResyncIfPrefabScoped` can detect "this edit
  changed a `PrefabObject` placement's own fields directly" (dragging it in the level timeline,
  removing its overrides, ...) and resync that placement's materialized children — without a per-
  operation case in that switch. **Implement it on any new single-object-targeted operation.**
- **`ICompositeOperation`** (`IReadOnlyList<LevelEditorOperation> Children`) — not a base class, a
  marker interface, in exactly `IObjectTargetedOperation`'s role: it is what lets `LevelEditor`
  and `OperationPool` see through a composite without a per-type case. Implemented only by
  `OpGroup` (see "Direct `LevelEditorOperation`" below). Two consequences worth knowing:
  `LevelEditor.ResyncIfPrefabScoped` recurses through it for the `IObjectTargetedOperation` case
  (a group's CHILDREN carry that identity, the group deliberately does not) but NOT for the
  `TargetScope is Prefab` case (the scope is pinned identically on group and children, so recursing
  would resync one template once per child); and `OperationPool.Release` returns children BEFORE
  the group, because the pool's own release hook runs `Reset()`, which empties the child list.
- **`EditObjectOperation<TValue, TObject>`** — same idea as `UpdateValueOperation` but scoped to one
  `RectObject` by `ObjectId` (`ActiveLevel`/`ActiveState` only — no meta target). This is the
  workhorse for simple single-field object edits (`Operations/Objects/*` — Name, Active, Layer,
  ColliderId's siblings, the FrameSpan lifetime, TextureId, `ShaderType`). `ActiveState` writes are skipped whenever
  the edit's `TargetScope` isn't `level.Game` — see "Prefab Mode / `TargetScope`" above; `Resync`
  propagates the change to placements instead. Both `UpdateValueOperation` and `EditObjectOperation`
  cache the *previous* value in an `OperationValueCached<TValue>` on Redo so Undo can restore it
  without re-deriving it.
- **`CreateObjectOperation<TObject>`** (`TObject : RectObject, new()`) — object creation. `Redo`
  builds a brand-new object with a fresh `ObjectId` only on the *first* call (cached afterward via
  `OperationValueCached<TObject>`, so redo-after-undo re-adds the exact same instance/id rather than
  minting a new one); `Undo` removes it. Leaves only implement `NewObjectNamePrefix` and
  `UpdateCreatedObject` (type-specific field seeding — often empty, see `OpLevelCreateRectObject`).
  `FindFirstFreeLayer(scope, startLayer, parentId)` picks the new object's `Layer`: it searches
  upward for the smallest **local** layer whose **effective** (parent-chain-summed, via `Core`'s
  `LayerMath`) layer isn't already taken anywhere in the scope. Two objects under different parents
  can share a local layer without colliding, and can collide despite differing local layers —
  so never collision-check `obj.Layer` directly. `startLayer` is `ValueRules.DefaultLayer` for a
  plain create, or the lane the author right-clicked for timeline create-in-place.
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
- **`EditEffectResourceOperation<TValue>`** — `EditObjectOperation`'s counterpart for a field that
  lives on a shared `EffectData`/`EffectState` **resource** (keyed by `EffectId`,
  `LevelState.EffectInstances.States`) rather than on one object. An `EffectObject` only *references*
  a reusable `EffectData` preset — it doesn't own its own `Core`/`Forces`/`Shape`/`Angle`/`Scale`/
  `Color`/`Config` — so editing one of these is a resource edit that intentionally updates **every**
  `EffectObject` pointing at that `EffectId`. This is what the ~25 `Operations/Objects/
  OpLevelObjectEffectXxx` leaves subclass despite their `OpLevelObject...` name; don't model a new
  effect-field edit as an `EditObjectOperation<..., EffectObject>`.
- **`ModificationRecorder`** — the per-instance prefab override recorder; see its own section below.
- **`ShapeVerdictResync`** — the opaque/transparent counterpart of `SpanStateResync`: recomputes
  `LevelState.ShapeInstances.Shaders` after an edit that could flip a `ShapeObject`'s `Auto` verdict
  (colour alpha, UV track, texture, `ShaderType` itself). Nothing is cached for Undo — restoring the
  model and resyncing again *is* the revert. Opt in per operation with `ResyncsShaderVerdict`
  (`EditObjectOperation`/`KeyframeOperation`/`KeyframeValueOperation` all honour it), the same
  opt-in shape as `ModificationPath`. `ResyncAll(level.Game, ...)` is the level-wide form the
  texture/theme resource operations use, since those change the inputs of *every* object's verdict
  at once. **Scope-gated exactly like every other `LevelState` write** (`TargetScope == level.Game`),
  and here that is not merely a wasted lookup: `ObjectId` numbering is scope-relative, so a
  template-inner id can collide with an unrelated level object's, and resyncing against the template
  would overwrite *that* object's verdict with a reading taken from a different object. A template
  edit reaches the canvas through `PrefabMaterializer.Resync` instead.
- **`ResourceMetaSync`** — keeps `LevelMeta.ResourcesMeta` in step with the level's own resource
  dictionaries when a resource is imported. A record is created **at import**, not left for the
  author to add later, because that is the only moment the content hash can be taken at all: the
  bytes are in hand exactly once, and nothing downstream can recover them from a resource that has
  since moved, been re-encoded, or vanished behind a dead URL. The record it creates is deliberately
  EMPTY apart from its identity and hash (license `NoSpecified`, no authors, no url) — an honest
  description of what is known one click after a file picker, which a publish profile then refuses
  until the author fills it in.
- **`LicenseInfoSettings`** (folder root) + **`Composites/Values/LicenseValueView`** — the
  authoring side of attribution. **Where a licence can be READ is not something the format knows**:
  `TypicalLicenseType` is an identity the level file stores, while the address of the text behind it
  is presentation — it changes when a steward moves their site and belongs to no level — so it
  lives beside the editor rather than in the SDK, the same split `EditorSettings` already makes
  against `LevelRules`. Those addresses used to be the enum's own `///` comments, which is exactly
  the problem this replaces: a url in a doc comment is readable by a developer holding the source
  and by nobody else, so an author picking "CC BY-NC-SA 4.0" had no way to find out what they were
  agreeing to. `LicenseValueView` is an ordinary `IValueView<ILicense>` (NoSpecified / Typical /
  Custom) that queries pre-existing named elements off whatever root it is handed, so the level's
  own licence block and the per-resource one are one piece of code against two pieces of markup.
  `Docs/LICENSING-STRATEGY.md` is the wider record.
- **`LevelSnapshotOperation`** — the whole-aggregate swap: `Init(before, after, beforeMeta, afterMeta)`
  and a `Redo`/`Undo` pair that runs `StateBuilder.RemoveLevel` → `LevelSnapshotUtils.Apply` (level and
  meta together) → `StateBuilder.AddLevel`. Two leaves, `OpLevelFixRules` and `OpLevelRawEdit`, and
  both exist for the same reason: their session writes by reflection to arbitrary properties, so there
  is no per-field operation to decompose into and no incremental `LevelState` path that covers "an
  object appeared, a resource left, a polymorphic value changed shape" at once. `RemoveLevel` MUST run
  against the OLD model (it reads the level's own `Resources` to decide what leaves `LevelState`).
  Shared known limit: `RegistryManager` is not rebuilt, so a batch that re-files a resource under a
  different id leaves its id map stale — both callers compare the resource id sets across the commit
  and tell the author to reload.
- **`NotImplementedOperation`** — thrown by the unused `GetValue`/`SetValue` overload pair on
  `UpdateValueOperation`/`EditObjectOperation` when a target you didn't opt into gets called; not a
  general-purpose exception type.

### Direct `LevelEditorOperation` subclasses

Reach past the bases above when an edit touches more than one field/target atomically, or needs
custom state bookkeeping the bases don't model:
- `OpGroup` — several operations applied, undone and redone as ONE step; the only
  `ICompositeOperation`. **Undo runs the children in reverse**, and that is correctness rather than
  symmetry: a group deleting a parent and its child restores nothing if the child is re-added
  before the parent exists, and reparents do not commute either. It owns no scope of its own —
  `Services.GameEditor`'s `EditorExtensions.PinScope` pins `TargetScope`/`TargetCounter` recursively
  onto every child once, before the first `Redo`, because a child left unpinned falls back to
  `level.Game` and, `ObjectId` numbering being scope-relative, would edit an unrelated object inside
  Prefab Mode. `OperationNameKey` forwards whatever key its caller passed, so a forty-clip drag
  still reads as `op_level_object_move` in the log. Built through
  `Services.GameEditor`'s `GroupBuilder`, which never wraps 0 or 1 operations — zero executes
  nothing, one executes itself unwrapped, keeping every ordinary single-selection field edit on
  exactly the path it has always been on.
- `OpLevelDeleteObject`, `OpLevelChangeObjectType` — whole-object remove/replace via
  `StateBuilder.AddObject`/`RemoveObject`.
- `OpLevelPasteObjects` / `Operations/Audio/OpLevelPasteAudioTrack` — the clipboard's insert half.
  Deliberately not `CreateObjectOperation`/`OpLevelCreateAudioTrack` subclasses: those BUILD their
  object and have no way to take one that already exists, and a pasted subtree's internal parent
  links only become valid once every id in it has been minted, which is one step by construction.
  Both follow `CreateObjectOperation`'s "mint once, replay forever" cache (`OperationValueCached`),
  so a redo-after-undo re-inserts the same instances rather than a second copy. The object one
  delegates the copy/remap/shift arithmetic to `Core`'s `ObjectSubtreeUtils` (`Collect` on the copy
  side, `Materialize` here) and re-runs `PrefabMaterializer.MaterializePlacement` for any copied
  `PrefabObject`, whose `ObjectIds` arrive deliberately empty. Neither implements
  `IObjectTargetedOperation` — a paste has no one target, same as `OpGroup`.
- `OpLevelObjectColliderId` / `OpLevelObjectShapeId` — one pair, one shape per question: what the
  object is HIT as, what it is DRAWN as. Both need a `levelState.ShapeInstances` map updated in
  lockstep with the model field (`Colliders` / `Shapes`), and `EditObjectOperation` has no hook for a
  side-channel state write like that. Neither sets `ResyncsShaderVerdict`: `ShapeShaderResolver`
  reasons about alpha, and geometry contributes none.
- `OpLevelObjectPrefabId` — none of null→X / X→Y / X→null is a plain field swap: it calls
  `PrefabMaterializer.MaterializePlacement`/`DestroyPlacement` to build/tear down the placement's
  materialized subtree, so it can't be an `EditObjectOperation<PrefabId, PrefabObject>` (see its own
  file-header comment).
- `OpLevelObjectMove` — drag-gesture op: shifts the whole `Span` and `Layer` together in one undo
  step (three separate `EditObjectOperation`s would need three undo presses to revert one drag).
  The shifted span is stored as authored, unfitted — dragging a child past its parent's edge hides
  what no longer fits, so dragging back brings it back.
- `OpLevelObjectSlip` — the timeline Trim tool's "slip": every keyframe of one object moves inside
  its own **unchanged** span. Deliberately not a group of `KeyframeOperation` Moves, and that is
  correctness rather than economy — `InitMove` refuses a move onto an occupied frame
  (`MoveSkipped`, since `RuleCollectionUnique(Frame)` forbids two keys on one frame), and shifting a
  whole track by +3 means every key lands on one its neighbour has not vacated yet. Writing the
  frames directly (through the SDK's own `ObjectTracks`, so all eleven tracks are covered without an
  eleven-branch switch) is collision-free by construction: one shared delta is injective and
  order-preserving. The delta is clamped by the operation itself, not by the caller (unlike
  `OpLevelObjectMove`'s convention) — what limits a slip is the object's own keyframes, which the
  caller would have to walk identically to find out. It **refuses** a materialized prefab child: an
  override is recorded per field path, and one gesture here touches up to eleven of them.
- `OpLevelObjectSplit` / `OpLevelAudioTrackSplit` — the Blade tool. Cutting one clip cuts its whole
  subtree at the same GLOBAL frame, each object judged on its own **resolved** span
  (`Core`'s `ObjectSplitMath` holds the pure geometry: side classification, span halving with
  anchors following their own edge, keyframe partition where a key exactly ON the cut goes RIGHT at
  local frame 0, since a span is half-open). Three things about the order are load-bearing: every
  object is classified **before** anything is mutated (truncating the root changes every
  descendant's resolved span); the right half is minted through `ObjectSubtreeUtils
  .MaterializePreserving` rather than `Materialize`, which shifts a paste onto a target frame and
  hunts a free layer; and the copies are minted **once** and cached, exactly like
  `OpLevelPasteObjects`, so a redo after an undo re-inserts the same instances. The left half is
  restored by instance on Undo, not by field — a cut drops keyframes, and `ObjectTracks` can move or
  remove one but never put it back. Audio's own half is one extra field: `SplitOffsetTime` advances
  the clip's playhead by what the left half consumed, `|Speed|` either way for the same reason
  `OpLevelAudioTrackSpanFit.Fit` is direction-agnostic. Both refuse a materialized prefab child.
- `OpLevelObjectParent` — reparenting does **not** touch the child's own span: the span is authored
  data and a reparent is not an edit of it, so the new parent just decides which part of it plays
  (`Base/SpanStateResync` re-mirrors the child and its subtree into `LevelState`; nothing is cached
  for Undo, since restoring the model and resyncing again *is* the revert). Two older designs are
  gone: stretching the new parent to cover the child (which silently rewrote objects the author never
  selected), and then fitting the child into the parent (which destroyed the author's own numbers).
  It also **refuses** (no-op Redo + error log) a move that would push a chain past
  `LevelRules.MaxObjectDepth`: it's the one edit that can breach the depth the runtime can actually
  walk (`LevelPlayerSettings.MaxChildInherit`, a `stackalloc` in `BuildInstancesParentingJob`), and
  past it an object silently composes against a mid-chain ancestor. The check is `Core`'s
  `HierarchyMath.WouldExceedDepth` — shared with `PrefabMaterializer`, the only other edit that can
  deepen a chain — and counts the new parent's depth **plus the moved subtree's height**, since
  moving a deep subtree is what actually breaches it.
- `OpLevelObjectAlignment` — Text alignment's Horizontal+Vertical edited as one logical field.
- `OpLevelAudioTrackSpanFit` — stretches a track to exactly the part of its clip it can still play,
  cut at the level's end. Its `Init` takes the clip's length (an operation can't reach
  `AudioRegistry`); everything else — `OffsetTime`, `Speed`, framerate, `FrameDuration` — it reads
  itself, in the static `Fit` (`Tests/AudioTrackSpanFitTests`). The result is computed on the FIRST
  `Redo` and cached: re-deriving it every time would let an `OffsetTime` edit made between an Undo
  and a Redo change what the operation does.
- `OpLevelObjectRemoveModifications` / `OpLevelObjectClearModifications` — per-instance override
  removal, see "Per-instance prefab overrides" above.
- `Operations/Beat/*` + `Base/BeatSegmentOperation<TValue>` — the level's beat grid
  (`GameEvents.Beats`, SDK). The base is `AudioTrackFieldOperation`'s shape minus its `LevelState`
  half: beat segments are editor-only data and never reach `LevelState` at all, same as `Markers`
  (see `OpGameKeyMarker`), so there is no runtime mirror to keep in lockstep. **Every one of them
  addresses its segment by `Span.StartFrame`** — legal because segments may not overlap, and the
  same identity `KeyId` already uses for level-global keyframes, with the same consequence: an edit
  that moves a segment changes what it is called, so the caller re-selects at the new start
  (`BeatSelectionService.Rebind`). `Utils/BeatSegmentUtils` owns the list side (sorted insert,
  lookup by start, overlap test, and `TryBuildFreeSpan` — what a "create one here" gesture needs so
  a fresh segment can never land illegal). `OpLevelBeatAdd`/`OpLevelBeatSpan` refuse an overlap
  outright rather than authoring a level that fails `GraphRule.BeatSegmentsOverlap`; `OpLevelBeatAdd`
  mints its segment once and caches it (`CreateObjectOperation`'s "mint once, replay forever", which
  here also preserves a tapped Bpm/Offset a rebuild would re-derive from defaults);
  `OpLevelBeatSplit` is the Blade half, and its one piece of real logic is `SplitOffset` — the right
  half needs its own phase for the grid to keep landing on the same frames, since `Offset` is
  measured from a segment's own start (pinned by `Tests/BeatSegmentOperationTests`).
- `OpRunGenerator` — **one operation for every SDK Content/Modifier generator**, present and future
  (`BH.SDK.Generators`). A generator can create/edit/delete objects, add resources and rewrite
  level-global tracks in a single run, so there is no per-field operation to route it through. The
  generator runs exactly **once**, on the first `Redo`; every later `Redo`/`Undo` replays the
  `GeneratorChangeLog` its `GeneratorContext` journaled (re-running would mint fresh `ObjectId`s, so
  anything holding an id from before would point at nothing). `LevelState` is rebuilt wholesale
  around the change (`StateBuilder.RemoveLevel` before, `AddLevel` after — same shape as
  `OpLevelFixRules`, and for the same "no incremental path covers all of it" reason). Prefab Mode
  works for free off `TargetScope`/`TargetCounter`; a generator declaring
  `GeneratorRequirements.LevelScope` is refused there (the UI disables it first — see
  `Services.GameEditor`'s `GeneratorsView`).
- `Operations/Resources/*` — resource add/remove/update (textures/fonts/audio/shapes/effects/
  themes/prefabs) via `RegistryManager` (`Core.Services`) or the matching `Level*Service`
  (`Services.GameEditor`). The `Op*ShapeResource` trio is the one family that keeps **three** things
  in lockstep rather than one: the persisted list, the collision triangles
  (`LevelState.CompositeShapes`) and the render mesh registered with Entities Graphics. It is also
  the only family that is fully synchronous - a shape has no file behind it, so it registers its own
  runtime state instead of inheriting work a service already did asynchronously. **Redo/Undo are asymmetric by design**: Add's first Redo
  performs the actual (async-triggered-elsewhere, but already-completed-by-the-time-this-runs)
  registration; Undo only removes the persisted-list entry, it does **not** reload memory on a
  subsequent Redo — a redo-after-undo relies on the level's "Reimport" flow to actually get the
  resource back into `RegistryManager`. Read the comment block in `OpLevelAddTextureResource`
  before changing this family.

## Naming conventions

- `Operations/Objects/` is dominated by the 24-file `OpLevelObjectEffectXxx` family
  (Render/Loop/ParticleCount/Lifetime/Shape/Angle/Scale/Color/Gravity/Velocity/OrbitalVelocity/...).
  Despite the `OpLevelObject` prefix these subclass `EditEffectResourceOperation<TValue>` and edit a
  shared `EffectData` **resource** by `EffectId`, not one object by `ObjectId` — see the `Base/`
  entry. Only `OpLevelObjectEffectId` (which preset an `EffectObject` points at) is an actual
  per-object edit.
- Operation class names: `Op<Scope><Subject>[<Detail>]` — `OpLevel...` for level-model edits,
  `OpMeta...` for `LevelMeta`, `OpKey...` for structural keyframe ops, `OpKey...Value` for in-place
  keyframe value edits, `OpGameKey...`/`OpGameKey...Value` for level-global event-track keyframes
  (Camera/PostProcessing/Player/most `GameEvents` tracks, e.g. `OpGameKeyTheme`). Matches folder
  placement (`Operations/Objects/`, `Operations/Keyframes/`, `Operations/KeyframeValues/`,
  `Operations/Resources/`, `Operations/Audio/` — `LevelTrack`/`AudioId`-scoped field and keyframe
  edits, backed by `Base/AudioTrackFieldOperation`/`AudioKeyframeOperation`/
  `AudioKeyframeValueOperation`, the level-track counterparts of `UpdateValueOperation`/
  `KeyframeOperation`/`KeyframeValueOperation` — `Operations/LevelKeyframes/` +
  `Operations/LevelKeyframeValues/` — backed by `Base/LevelKeyframeOperation`
  (`ILevelKeyframeOperation` mirrors `IKeyframeOperation`'s non-generic surface), loose files
  directly under `Operations/` for level/meta-level ops with no more specific bucket).
- `OperationNameKey` — a localization-key-shaped string (`"op_level_object_name"`,
  `"op_game_create-rect-object"`) shown in editor UI/undo history; not a display string itself.
  Inconsistent `_`/`-` separators across existing files — match the nearest sibling file, don't
  invent a third convention.
- One keyframe field = one `OpKeyXxx`/`OpKeyXxxValue` pair (Position, Rotation, Scale, Size,
  AnchorMin, AnchorMax, Pivot, TextColor, TextFontSize, TextureColor, TextureUV) — adding a new
  animatable field means adding both, plus wiring `KeyOperationTypes` in `Services.GameEditor`.

## `Raw/` — the level file as an addressable tree

The domain half of the in-game editor's **Raw** tab (`Services.GameEditor`'s `RawEditService` +
`ViewsUnmanaged/Raw/`). Engine- and UI-agnostic on purpose: it does no scheduling, so the yielding
policy lives with the thing that owns a frame, and every decision in it is testable in EditMode.

- **Nodes are `[JsonProperty]` members and nothing else** (`RawTreeBuilder`, filtered on
  `CanRead && CanWrite` + the attribute). What Raw shows IS what the file holds — a field added to the
  SDK appears with no code written here, and a field that never reaches the disk never appears.
  Members are sorted by **C# name**, never left in `GetProperties()` order: reflection does not
  contract that order (`GeneratorFormBuilder` documents the same trap on `GetFields()`), and a tree
  whose rows move between sessions is unreadable.
- **A reference type unfolds, a value type does not** (`RawTreeBuilder.ResolveKind`). That is
  correctness, not taste: reflection writing into a nested STRUCT property writes into a boxed copy and
  the edit disappears silently. Every struct — `FrameSpan`, every id wrapper, every enum — is therefore
  a `Leaf` edited as a whole. `List<T>`/arrays and `Dictionary<K,V>` are their own kinds.
- **Expansion is chunked and lazy** (`ExpandChunk`, `RawRules.ChildrenChunk`). The tree that exists at
  any moment is the part the author opened; the whole level would be millions of nodes.
  `RawTreeBuilder.Invalidate` is what every structural edit goes through — a removed item shifts every
  index after it, so patching nodes one by one is how a raw editor grows a stale-cache bug.
- **`RawPathUtils` shares its grammar with `ModificationKey.Path`** (dots + `[key]`, `[JsonProperty]`
  names), so a path shown in Raw and a path stored as a prefab override describe the same slot. The two
  roots each carry their own first segment (`level`/`meta`) so a field of `Level` and one of `LevelMeta`
  can never collide.
- **`RawValueCodec` gives four shapes a real control and round-trips everything else through the SDK's
  own `JsonSerializer`** — the same converters, the same wire form the file holds. That is what keeps
  Raw from needing a "type → editor" table it would forever be behind on, and it is also how a
  polymorphic VARIANT is swapped: the custom converters write `[typeEnum, payload]`, so changing the
  variant is editing the number at the head of that array. No variant picker, no per-family switch.
- **`RawTypeCatalog` answers "what can go in this slot" by reflection**
  (`ReflectionUtils.GetImplementations`), never by a table: the SDK's discriminator is a virtual method
  on the instance (`GetModelType()`), so a hand-written list would drift from `ObjectConverter`'s switch
  the first time a subtype is added. Known limit, surfaced in the picker rather than hidden — a type
  reachable here is not automatically one the converter knows how to WRITE, and inserting one it does
  not know succeeds and then throws on save.
- **`RawVersionUtils` surfaces the `[ModelGeneration]` boundaries**, resolved from the value's RUNTIME
  type and cached per type. `[ModelGeneration]` marks an aggregate ROOT — a slice that gets its own
  `{"version", "value"}` envelope on disk and migrates as one unit — and the Raw tree is the only place
  in the editor where that shape is visible at all: eighteen types carry it, nested three deep
  (`Level` → `GameLevel` → `GameEvents`). Resolved from the runtime type because a slot declared as an
  interface (`IObjectScope`) or a base class can hold a versioned type, and reading the declaration
  would report the boundary as absent exactly where it matters; looked up with `inherit: false`,
  since a subtype that is not itself an aggregate root must not borrow its base's envelope.
- **`RawCollectionOps.SyncKeyProperty` is load-bearing.** The `DictionaryAsListConverter` family drops
  the key and recovers it from the value, so an entry inserted under a key the value does not itself
  carry saves fine and reloads somewhere else. It matches the id property by NAME first: `RectObject`
  carries two `ObjectId` properties and picking "the one of that type" would silently reparent
  everything inserted here.
- **Nothing in this folder validates anything, and that is the feature.** No `RuleContext`, no
  `IsValueAllowed`/`SetValueChecked`, no clamping, no `ValueClampReporter`. `RawWriter`'s only refusal
  is a parse failure, and it is not a judgement — there is physically no value to write. Raw is the one
  surface through which deliberately broken data goes into a level to find out whether the editor and
  the runtime survive it; a crash reached from here is a bug found. Don't "harden" it.

## `Composites/` and `Values/`

- **`Composites/`** — typed field-editing widgets for the SDK's polymorphic `IFloat`/`IVector2`/
  `IVector3`/`IString`/`IColor` "Value" interfaces (each has Value/RandomMinMax/... variants selected
  by a `DropdownField`). `IValueView<TValue>` is the contract (`Bind`/`Unbind`/`ValueChanged`
  `IObservable<TValue>`); concrete leaves are `FloatValueView`/`Vector2ValueView`/`Vector3ValueView`/
  `StringValueView`/`Color3ValueView`/`Color4ValueView`/`AlignmentValueView` (Pivot/AnchorMin/
  AnchorMax/CameraPivot — wraps `Vector2ValueView` + `AlignmentPresetsView`'s preset grid).
  **That grid is nine fixed cells plus a column built from data**: nine rectangular anchors is what
  a rectangle HAS, while the shape column is one button per built-in form whose centre of mass is
  not its box centre - six of them today (RightTriangle, Triangle, Pentagon, Heptagon, Nonagon,
  Hendecagon), where the old hand-written grid spelled out four. Callers pass it as
  `IReadOnlyList<ShapePivotPreset>` (`Composites/Values/ShapePivotPreset.cs`) — value, tooltip and
  an icon FACTORY, because the only thing that can draw a shape into a `VisualElement` lives a layer
  up in `Services.GameEditor` and this assembly must not reach it. **Only the Pivot field passes
  them**: an anchor positions an object inside its parent's rect and a camera has no shape, so
  "put this on the pentagon's centre of mass" is not an answer either of those questions has.
  `Vector2Fields` is a smaller reusable "X/Y pair" building block used both inside `Vector2ValueView`
  and directly by UV editing (concrete `Vector2Value`, no dropdown needed); `ColorWheelView` (HSV
  wheel + RGB/alpha sliders) is composed inside `Color3ValueView`/`Color4ValueView` but isn't itself
  an `IValueView<T>`. Deliberately **Operation-agnostic** — they only ever emit a brand-new `TValue`
  on change; the owning `Services.GameEditor` view decides how to turn that into an `Execute(...)`
  call. This is what lets one view be reused unmodified across every track sharing that value shape
  (e.g. Rotation and FontSize both `IFloat`).
  - Switching the dropdown variant carries the current scalar/point over as a seed instead of
    resetting to 0/default — preserves the author's place mid-edit. Copy this when adding a new
    variant to any of these.
  - `BaseCompositeField<TField>`/`FloatCompositeField`/`IField` were an older parallel abstraction
    of the same idea, stubbed (`OnTypeChanged` emitted nothing) and referenced by no view — deleted.
    `IValueView<T>` is the only family; don't reintroduce a second one.
- **`Composites/Fields/`** — how an authored value's SDK limits reach the control editing it. The
  `[RuleInRange]` sits on the MODEL, and a widget cannot read it (one `Vector2ValueView` edits both
  a `PosKey`, ±10000, and a `ScaKey`, ±100 — and the bound lives on the *keyframe wrapper*, not on
  the `Vector2Value` underneath), so the limits travel as a value instead:
  - `ValueRange` — min/max + optional step + optional display unit; `Clamp`/`Snap`/`Apply`/
    `Describe`. Pure arithmetic, no Unity types, so every decision is testable
    (`Tests/ValueRangeTests`). Build it from `BH.SDK.Rules.*` constants — **never write the numbers
    as literals**, or the limit the author sees drifts from the one validation enforces.
  - `ValueClampReporter` — the **single** place a clamp happens and the only place it is reported.
    `Sink` (default `BHLogger`, repointed at the editor's own `UserLogger` by
    `Services.GameEditor`'s `EditorEntryPoint`) and `Enabled` are the two switches. Snapping is
    deliberately never reported — a step is the field's resolution, not the author overstepping.
  - `BoundedFieldRow` / `BoundedIntFieldRow` — slider + number field for a narrow interval, number
    field alone past `EditorSettings.Inspector.MaxSliderSpan`. The number field is built here rather than via
    `Slider.showInputField` on purpose: the built-in one clamps *inside* the slider before any
    `ChangeEvent` escapes, so the typed value never reaches us and there would be nothing to report.
    `SetValueWithoutNotify` shows the model's value untouched, out of range included — an existing
    level's bad number is not an edit the author just made.
  - `ValueFieldClamp` — the same clamp funnel for the OTHER shape: a `Composites/Values/*ValueView`
    edits a polymorphic SDK value through a template's named `FloatField`s, so it cannot use
    `BoundedFieldRow` (which builds its own controls). Read the field, run it through
    `ValueClampReporter`, put the result back. Kept out of `ValueClampReporter` itself so that type
    stays free of `UnityEngine.UIElements` and therefore testable outside a live panel.
- **`Composites/Fields/MixedValue.cs` / `MixedValueUI.cs`, `Composites/Values/IMixedAware.cs`** —
  "the selected targets disagree about this field". `MixedValue` is pure comparison
  (`TryGetCommon`/`AllEqual`/`Mask`, covered by `Tests/MixedValueTests`); `MixedValueUI` is the one
  place that decides HOW a disagreement is shown, and the split between its two mechanisms is
  decided by what the control IS, not by preference: anything deriving from `BaseField<T>` uses
  UIElements' own `showMixedValue` (verified present in the RUNTIME UIElements module on
  6000.5.3f1), everything hand-drawn takes the project's `.mixed-value` class plus, where it shows
  text, the em dash. `IMixedAware.SetMixed(ValueMixedMask)` is the opt-in every `IValueView<T>`
  implements — deliberately NOT a member of `IValueView<T>` itself, copying `IThemeRefAware`'s
  shape next door for the same three reasons (a generic base reaches it via `is`, a view with no
  mixed state simply does not implement it, and `IValueView<T>` stays the minimal contract its own
  doc comment is proud of). It takes a MASK and not a bool because `Bind` still supplies the
  baseline for the components that DO agree.
- **`Composites/Values/IThemeRefAware.cs` / `IThemeRefPicker.cs`** — the ThemeRef color-index
  picker's `GameEditor`-side contract. `Color3ValueView`/`Color4ValueView` implement
  `IThemeRefAware.SetGlobalFrame(int)` so a generic track-view base (which doesn't know its concrete
  `TValueViewImpl`) can tell them which keyframe's *global* frame to resolve a theme color against,
  via an `is IThemeRefAware` type-test rather than widening `IValueView<T>.Bind` for every non-color
  view. `IThemeRefPicker` (`Open(globalFrame, currentIndex, onPicked)` /
  `ResolveColor(globalFrame, index)`) is declared here, in the engine/UI-agnostic assembly, purely so
  the real implementation (`ThemeRefSelectorView`, `Services.GameEditor` — needs `GameData`/
  `EditorSettings`/the open `Level`) can be constructor-injected into `Color3ValueView`/
  `Color4ValueView` instead of reached via a static/global lookup. Both frame args are always
  **global** — a per-object color track must convert its local keyframe frame via
  `obj.Span.ToGlobalFrame(localFrame)` first. (The older `Composites/Values/ThemeRefPickerBridge.cs` static
  bridge this replaced has been deleted — don't reintroduce one.)
- **`Values/OperationValueCached<T>`** — the tiny "was this Set yet" cache struct
  (`UpdateValueOperation`/`EditObjectOperation`/`CreateObjectOperation` all hold one or more of
  these). Not related to `Composites`/UI despite the folder split — this is pure operation-side
  bookkeeping.

## `Services/`

- **`OperationGraph` + `OperationNode` — the session's history is a TREE, and it replaced the two
  ring buffers.** Pushing an operation after an undo used to destroy the redo tail: it was released
  into `OperationPool`, whose release hook runs `Reset()`, so the abandoned branch was gone as data
  rather than merely unreachable. It is now kept, which is what makes the editor's **History** tab
  (`Services.GameEditor`'s `LevelHistoryView`) able to walk back into one. Five things decide the
  shape:
  - **The graph OWNS every operation.** Replaying a branch needs live instances, so there is one
    owner and therefore one capacity — `LevelEditorSettings.OperationGraphLength` (512), larger than
    the 128 the buffers shared because branches multiply nodes.
  - **`PreferredChild` reproduces the redo stack exactly**: it is the branch most recently left (by
    an Undo) or created (by an Add), and Redo follows it. Ctrl+Z/Ctrl+Y feel unchanged, and no
    shortcut can wander into a second branch by accident.
  - **A lane is assigned once and never reused or compacted.** `Add` onto a leaf continues that
    leaf's lane, `Add` onto a node that already has children takes `++_laneCounter`. Lane 0 is the
    first chain off the root, i.e. the main line, and a branch keeps its column for the session even
    after every node in it is evicted — which is the only reason the drawing is legible across two
    glances.
  - **Eviction takes a WHOLE abandoned branch first**, oldest fork first, and only when none is
    left does the root slide forward along the current path. Whole is the point: dropping the oldest
    loose LEAF instead — which this replaced — eats a kept branch from its tip backwards, leaving a
    stump that still replays and is still drawn but no longer reaches the state the author left it
    in, which is the one thing keeping branches was for. An "abandoned branch root" is a node OFF
    the live path whose PARENT is ON it, rather than one of several children — a sibling count stops
    matching as soon as the first of two branches off one fork has gone. An evicted node is
    `Reset()` as well as detached, since `Contains` answers by walking `Parent` and a node still
    pointing at its old parent goes on reading as part of the graph.
  - **A loss to the capacity is never silent.** `DroppedBranches` counts whole branches the budget
    took this session and `IsTruncated` says the root has moved, so the History tab's first row reads
    "Earlier history dropped" instead of claiming to be the level being opened. The budget is finite,
    so a long enough session WILL drop work that was asked to be kept; a branch that vanishes with
    nothing said reads as the feature having lost it rather than as a limit being reached.
  - **`IsDirty` is now exact**: it compares `Current` against `SavedNode` rather than comparing undo
    depths. The old `_dirtyUndoCountCached`/`_dirtyBranchChanged` pair existed because a stack depth
    cannot express "am I back where I saved" — two states share a depth, and a full ring buffer's
    depth stopped moving at all. An evicted checkpoint reads dirty forever, since the state it named
    can no longer be reached.
- `OperationBuffer` — the facade over that graph, keeping the surface every consumer already holds
  (`Add`/`TryUndo`/`TryRedo`/`Clear`/`CanUndo`/`CanRedo`/`IsDirty`/`ResetDirty`/`BufferUpdated`).
  `Graph` and `Current` are the new doors, for the history tab and the jump driver; `TryStepToward`
  is one step of a jump. `UndoBuffer`/`RedoBuffer` are now the root→`Current` path and the preferred
  chain rather than two arrays.
- `LevelEditor.IsLocked` — the editor's **read-only** gate, set by `Services.GameEditor`'s
  `EditorReadOnlyService` while a history jump replays. `Execute` refuses **and releases the refused
  operation into the pool** (every caller rents before calling, so an early return leaks it);
  `Undo`/`Redo` refuse and return null. `TryStepJump` is deliberately NOT gated — it is what holds
  the lock. Its `notify` parameter suppresses the `Subject`s alone, never `ResyncIfPrefabScoped`,
  which is part of applying rather than of reporting.
- `OperationPool` — reflects `ReflectionUtils.GetImplementations<LevelEditorOperation>()` once
  (static ctor) to build one `ObjectPool<T>` per concrete operation type; `Get<TOp>()`/`Get(Type)`
  both exist because some callers (timeline drag/drop) only have a `System.Type` at hand. Always
  pair `Get` with either an `Execute` (the GRAPH releases it — on `LevelEditor.Clear()`, or when it
  is evicted) or an explicit `Release` if you decide not to execute it after all. `LevelEditor.Clear`
  no longer walks the buffers itself: those two loops only ever reached the line the author was
  standing on, so every abandoned branch would have leaked once branches started being kept.
  `Release` recurses into an `ICompositeOperation`'s children **first** — see that interface's own
  entry in `Base/` for why the order is not negotiable.

## Testing

- `Tests/KeyframeOperationTests.cs` — EditMode tests for `KeyframeOperation<,,>`'s protected static
  sorted-list helpers (`FindIndexByFrame`/`FindInsertIndex`/`FindNearest`), exercised through a
  minimal `PosKey`/`Float2KeyState` stand-in subclass. `GameEditor.Tests.asmdef` now exists (a
  structured test assembly alongside `Shared.Tests`/`Core.Tests` — see root CLAUDE.md's Testing
  section).
- `Tests/AudioTrackSpanFitTests.cs` — `OpLevelAudioTrackSpanFit.Fit`'s clip-seconds→level-frames
  math (Speed both ways, `OffsetTime`, round-up, the level-end cut, the degenerate one-frame cases).
- `Tests/OpGroupTests.cs` — the composite's order guarantees (forward Redo, REVERSE Undo, nesting)
  and that `Reset` clears the group without touching the children themselves, through minimal
  journalling stand-in operations. Note the stand-in must stay constructible with no arguments:
  `OperationPool`'s static constructor `Activator.CreateInstance`s every non-abstract
  `LevelEditorOperation` in the AppDomain, this fixture's included.
- `Tests/OperationPoolCompositeTests.cs` — that `Release` returns a group's children before
  resetting it, and recurses through nesting; the collaborators are constructed with null innards,
  since the pool only null-checks them.
- `Tests/MixedValueTests.cs` — `TryGetCommon`/`AllEqual`/`Mask`, including the case the mask exists
  for: a shared X beside a differing Y.
- `Tests/OperationGraphTests.cs` — the tree. The promise the ring buffers could not make is the one
  worth reading: an Add after an Undo KEEPS the abandoned branch and its operation. The rest pins
  what must NOT have changed (the undo/redo pointer, redo taking the branch most recently left),
  plus lane stability, `CountStepsTo`/`TryStepToward` in both directions, both eviction steps, and
  `IsDirty` across a branch switch that lands back at the save point's own depth.
- `Tests/OpLevelPasteObjectsTests.cs` — the paste's model half, driven against a `Prefab` as
  `TargetScope` so the `LevelState` writes are skipped and no native collections are needed:
  fresh ids, internal parent remap, root-only frame alignment, an Undo that removes exactly what it
  added, and the one that the cache exists for — redo-after-undo reusing the same `ObjectId`s.
- `Tests/CreateObjectOperationTests.cs` — `CreateObjectOperation`'s `FindFirstFreeLayer`, through a
  minimal `TestOp`/`TestScope` pair: an occupied layer under the same parent pushes the new object
  apart, two different parents can reuse the same *local* layer without colliding, and two different
  parents **can still** collide despite different local layers when their effective layers coincide.
- `Tests/RawPathUtilsTests.cs` / `RawTreeBuilderTests.cs` / `RawCollectionOpsTests.cs` — the Raw tree
  driven against the real `Level`/`RectObject`/`ThemeData` rather than a stand-in, on purpose: the
  builder's whole claim is "what Raw shows is what the file holds", and a hand-written fixture would let
  that claim stay true about the fixture while quietly ceasing to be true about the format. Pins the
  member filter and its ordering, chunked expansion, the value-type-is-a-leaf rule, `Invalidate`, and
  the two collection decisions that look like details and are not (a dictionary entry must carry its own
  key; `ParentObjectId` must not be the property that receives it).
- `Tests/RawValueCodecTests.cs` / `RawWriterTests.cs` — the text half. Round trips run against real
  model types (an id wrapper, a `FrameSpan`, a polymorphic `IFloat`, a keyframe class) rather than
  stand-ins, since "every value in the format is reachable as text" is a claim about the FORMAT.
  **`GameEditor.Tests.asmdef` carries `Newtonsoft.Json.dll` in `precompiledReferences` for these two**
  — it sets `overrideReferences: true`, so without that line the fixtures cannot even name the
  `JsonSerializer` parameter the codec takes.
  Three of these are contracts rather than behaviour checks, and are the reason the files exist:
  a value outside its property's own `[RuleInRange]` is written **unchanged**, a failed parse leaves
  the model **untouched**, and editing the enum at the head of the `[typeEnum, payload]` wire form
  **swaps the concrete variant** (which is why no polymorphic value needs a picker of its own). If
  someone later "hardens" the write path with a clamp, the first of those is what says no.
- `Tests/RawVersionUtilsTests.cs` — the label's format, that an ordinary model has none, that it is
  **not inherited** from a base, and that the three nested envelopes under `Level` all report one.
- Still uncovered and worth doing next: `ModificationRecorder`'s `TryFind`/`Record`/`Revert` triad
  (pure logic over a `Dictionary`, no Unity dependency, and the scope-relative-id trap above is
  exactly the kind of thing a test pins down).
- Coverage priority per root CLAUDE.md: the sorted-list/native-collection helpers in `Base/` and any
  new plain math/data logic are the highest-value target here (no Unity dependency, pure logic) —
  concrete `OpXxx` leaves are mostly thin glue and lower priority unless they carry nontrivial logic
  of their own (`OpLevelObjectParent`'s ancestor-stretching, `KeyframeOperation`'s Move-skip check).
