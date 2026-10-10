# CLAUDE.md - Assets/Code/GameEditor/Base

Read `Assets/Code/GameEditor/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Prefab Mode / `TargetScope`

Every `LevelEditorOperation` also carries `TargetScope` (`IObjectScope`) and `TargetCounter`
(`IObjectIdCounter`), pinning which object dictionary/id-counter it reads/writes: `level.Game` by
default, or a `Prefab`'s own template while editing it in **Prefab Mode** (entered via
`Services.GameEditor`'s `PrefabModeService`). `Services.GameEditor`'s `EditorExtensions.Execute` sets
`TargetScope` once, right before an operation's first `Redo`, and it's replayed against that pinned
scope for the operation's whole undo/redo lifetime - every operation base below (`EditObjectOperation`,
`CreateObjectOperation`, `KeyframeOperation`, `KeyframeValueOperation`, and the `Audio*Operation`/
`LevelKeyframeOperation` families) reads `TargetScope ?? level.Game` instead of `level.Game` directly.
`LevelEditorOperation` is injected with a `PrefabMaterializer` (alongside `StateBuilder`) via
`Construct` for this reason; `OperationPool`'s constructor takes the `PrefabMaterializer` it threads
through, same as `StateBuilder`.

Two consequences worth knowing before touching any operation base:
- An edit whose `TargetScope` is a `Prefab` (made *inside* Prefab Mode, editing the template itself)
  has no corresponding `LevelState` entry to write - only a placement's *materialized* copy does - so
  `ActiveState` writes are skipped whenever `(TargetScope ?? level.Game) != level.Game`.
- `LevelEditor.Execute`/`Redo`/`Undo` all call a private `ResyncIfPrefabScoped` before firing
  `UndoApplied`/`RedoApplied`/`AnyApplied`: if the edit landed inside a Prefab template,
  `PrefabMaterializer.Resync` fans it out to every placement referencing that template; if the edit
  targeted a placement's own fields directly (e.g. dragging it), it resyncs that placement's own
  materialized children instead. This is core undo/redo plumbing now, not an edge case.

## Per-instance prefab overrides (`Modifications`) - `Base/ModificationRecorder.cs`

A direct edit landing on a **materialized prefab child** (outside Prefab Mode) must not just mutate
that copy - the next `PrefabMaterializer.Resync` would throw the copy away and rebuild it from the
template. Instead the edit is *also* recorded as a `Modification` on the owning `PrefabObject`
placement, which `PrefabMaterializer.ApplyModifications` re-applies after every
materialize/resync. See the SDK's CLAUDE.md ("Prefab system") for the data shape
(`ModificationKey` = template-inner `ObjectId` + a stable `ModificationFields` id + an element index).

`ModificationRecorder` (a plain `public static` class, deliberately not a member of
`LevelEditorOperation` - so `Services.GameEditor`'s UI can call it too, and so it can reach
`PrefabMaterializer.TryFindOwningPlacement` without the CS0176 shadowing workaround an inherited
property would need) has three entry points: `TryFind` (read-only status query),
`Record` (write the override, hand back the previous value), `Revert` (restore it on Undo).

**The owner lookup is a scan of the whole scope, and the UI must not pay it per question.**
`TryFind` has an overload taking a `Core` `PlacementOwnerIndex` (copy id -> owning placement, built
in one pass). The UI asks per selected object, per override field and per key lane on every edit,
so `OverrideToggle` and `PrefabTintRules` pass `LevelEditor.GetPlacementOwners(scope)` - one index
per scope, rebuilt at most once per applied operation (its key is an epoch every
Execute/Undo/Redo/`TryStepJump`/`Clear` advances before any Subject fires, plus the scope instance
and its object count). **Operations never pass an index**: a Redo mutates `Objects`/`ObjectIds`
while it runs, so `Record` always scans.

**There are TWO ways an edit becomes an override now, and the order between them is not
interchangeable.** (1) The edited object is a materialized CHILD of some placement - its owner is the
placement that minted it, keyed by its template-inner id. Checked FIRST, because a materialized copy
of a NESTED placement satisfies both cases at once and the outer one is right. (2) The edited object
IS a placement and the field is one the TEMPLATE owns - keyed `(ObjectId.PrefabRoot, field)` on that
placement itself. **Case 2 is what keeps a placement movable at all**: since a template owns its root
(`Prefab.Root`), `PrefabRootUtils.ApplyRoot` rewrites a placement's `Name` and positional tracks from
the template on every resync, and `LevelEditor` resyncs a placement whose own fields an operation
touched - so without the override a drag is undone before the author lets go. It is narrowed to those
fields (`ModificationFields.IsPrefabRootField`, enforced a second time by
`RuleModificationKeyValid`): `Span`, `Active`, `Layer` and `ParentObjectId` stay the placement's own
authored fields, so `OpLevelObjectMove` records nothing. An EMPTY placement has no template and
therefore no root to diverge from. `Docs/Issues/PREFAB_ROOT_HISTORY.md` is the record.

**Opting an operation in = override `ModificationField` to a `ModificationFields.Xxx` constant.**
`ModificationFields.None` (the default) means that field never participates. It was a `Names.Xxx`
JSON key until three operations were found opted in under a spelling their own model never declared
- recorded, saved, shown as present, never applied - which a number makes unrepresentable
(`Docs/Issues/MODIFICATION_FIELD_IDS_HISTORY.md`). Three bases implement the plumbing:

- `EditObjectOperation<,>` - records the scalar `Value` itself, per field.
- `KeyframeOperation<,,>` / `KeyframeValueOperation<,,>` - record the **whole current keyframe
  list** (`GetKeyframes(obj).CopyList()`), i.e. a *track-level* override, not a per-keyframe one.
  The KEY can address one keyframe (`ModificationKey.Index`, and `ModificationTable.Apply` writes
  it), but no operation records one that way yet: a structural edit changes which elements exist at
  all, so the track whole is the only thing it can honestly capture. The index is what the address
  was widened for and the editor is where it would be spent.

Three rules that are easy to get wrong:
- **Always pass the operation's own pinned scope**, `TargetScope ?? level.Game`. `ObjectId`
  numbering is scope-relative (every `IObjectScope` mints from 1), so searching the wrong scope isn't
  a harmless miss - it can false-positive against an unrelated object sharing that numeric id.
- **Don't add a "skip if in Prefab Mode" guard.** `TryFindOwningPlacement` already returns false for
  a scope's own natively-authored content, which is exactly the case that must record nothing; a
  blanket guard would additionally break the legitimate case of editing a *nested* placement's
  already-flattened children while inside that template's Prefab Mode.
- Recording is re-derived on **every** `Redo`, not just the first - matching
  `OperationValueCached`'s "capture what was there right before this specific application"
  semantics.

Removal has its own two operations, both targeting the **placement** (not the overridden child) so
`ResyncIfPrefabScoped`'s `IObjectTargetedOperation` case fires and the field visibly snaps back to
the template's value: `OpLevelObjectRemoveModifications` (a subset of keys - the Inspector's
per-entry `x` button, or one `OverrideToggle` bound to several paths at once, e.g. Text Alignment's
Horizontal+Vertical reverting as one undo step) and `OpLevelObjectClearModifications` (all of them).

## What an operation SAYS it did (`Describe` / `Base/OperationDetails.cs`)

`OperationNameKey` names the KIND of edit and is translated, one key per operation type. `Describe`
names WHICH one and is deliberately **not** translated: it is an object id, a track, a frame and a
value, which read the same in every language and cannot be written as 216 more sentences without
inventing a grammar per operation. The history row reads `Move keyframe` in the author's language and
`#12 "spike" · Positions · f150 -> f160` beside it in nobody's, and the undo/redo console line is the
same two halves joined.

Three rules, all of them load-bearing:

- **It is called ONCE, right after the FIRST `Redo`** (`LevelEditor.Execute`), and the answer is
  copied onto `OperationNode.Details` - exactly as `NameKey` already is, and for the same reason: an
  operation is pooled and `Reset` the moment it is evicted, so a row reading it on demand would be
  labelled by an instance rented out to something else. After `Redo` rather than before, because half
  of what is worth saying does not exist yet - a creation has no object and no id until it has run.
  A later Undo or Redo of that node reuses what was written then; asking again would read the state
  the step just reverted.
- **It may not throw.** `LevelEditor.SafeDescribe` catches, warns and answers null: a cosmetic defect
  in a history row is not a reason for an edit that already applied to fail on its way out, and
  guarding at every call site instead would be 216 guards.
- **Null means "the name says it all"**, which is the default. Implement it on a BASE rather than on
  a leaf wherever the detail is the same shape for the whole family - `EditObjectOperation`,
  `CreateObjectOperation`, `KeyframeOperation`, `KeyframeValueOperation`, `UpdateValueOperation`, the
  `Audio*`/`LevelKeyframe*` pairs and `OpGroup` all carry one, so a new leaf inherits a useful line
  with no code. `OpGroup` reports its FIRST child plus `+N`: forty details on one row is neither
  readable nor bounded.

`OperationDetails` is the formatter - `Object` (`#12 "name"`, degrading to the bare id once the
object is gone, which is the ordinary case for a delete), `Field`, `Frame`, `FrameMove`, `Span`,
`Value` and `Join`. A track is named by REFLECTION over `ModificationFields` rather than by a written
table, so a field added there is named here by itself; every helper tolerates missing data.

## `Base/` - operation base classes (read before adding a new `OpXxx`)

Pick the narrowest base that fits; only fall back to a bare `LevelEditorOperation` subclass when
none of these match (see "Direct `LevelEditorOperation`" below). The mechanics that fail silently when
changed (keyframe state shifts, level-global mirrors, prefab pack/split, resource undo, how operations are
tested) are in `Docs/Architecture/LEVEL_OPERATIONS.md`.

- **`LevelEditorOperation`** - the abstract root. `Redo`/`Undo` take `(Level, LevelMeta, ref
  LevelState)`; `Reset()` is the pool-release hook (must null/zero every field so a pooled instance
  never leaks state into its next `Init`); `StateBuilder` is injected by `OperationPool` at
  creation, not by the caller.
- **`UpdateValueOperation<TValue>`** - single scalar/value edit across up to 3 independently
  toggleable targets (override `ActiveLevel`/`ActiveMeta`/`ActiveLevelState` + the matching
  `GetValue`/`SetValue` overload pair per target). Used for level-wide settings and meta fields
  (`OpLevelSettingsFramerate`, `OpLevelSettingsSeed`, `OpMetaLevelName`, `OpMetaLevelDescription`).
  `OpLevelSettingsSeed` is the one where the two targets deliberately hold **different** numbers: the
  model keeps what the author typed (0 included, meaning "reroll every run"), while `LevelState`
  keeps what playback actually runs on, resolved through `SettingsGroup` and never zero. Unused target overloads
  default to `throw new NotImplementedOperation()` - only override the pair(s) you actually enabled.
- **`IObjectTargetedOperation`** (`ObjectId TargetObjectId`) - not a base class, a marker interface
  implemented by `EditObjectOperation<,>` and every direct `LevelEditorOperation` subclass editing
  one existing object by id. It exists so `LevelEditor.ResyncIfPrefabScoped` can detect "this edit
  changed a `PrefabObject` placement's own fields directly" (dragging it in the level timeline,
  removing its overrides, ...) and resync that placement's materialized children - without a per-
  operation case in that switch. **Implement it on any new single-object-targeted operation.**
- **`ICompositeOperation`** (`IReadOnlyList<LevelEditorOperation> Children`) - not a base class, a
  marker interface, in exactly `IObjectTargetedOperation`'s role: it is what lets `LevelEditor`
  and `OperationPool` see through a composite without a per-type case. Implemented only by
  `OpGroup` (see "Direct `LevelEditorOperation`" below). Two consequences worth knowing:
  `LevelEditor.ResyncIfPrefabScoped` recurses through it for the `IObjectTargetedOperation` case
  (a group's CHILDREN carry that identity, the group deliberately does not) but NOT for the
  `TargetScope is Prefab` case (the scope is pinned identically on group and children, so recursing
  would resync one template once per child); and `OperationPool.Release` returns children BEFORE
  the group, because the pool's own release hook runs `Reset()`, which empties the child list.
- **`EditObjectOperation<TValue, TObject>`** - same idea as `UpdateValueOperation` but scoped to one
  `RectObject` by `ObjectId` (`ActiveLevel`/`ActiveState` only - no meta target). This is the
  workhorse for simple single-field object edits (`Operations/Objects/*` - Name, Active, Layer,
  ColliderId's siblings, the FrameSpan lifetime, TextureId, `ShaderType`). `ActiveState` writes are skipped whenever
  the edit's `TargetScope` isn't `level.Game` - see "Prefab Mode / `TargetScope`" above; `Resync`
  propagates the change to placements instead. Both `UpdateValueOperation` and `EditObjectOperation`
  cache the *previous* value in an `OperationValueCached<TValue>` on Redo so Undo can restore it
  without re-deriving it.
- **`CreateObjectOperation<TObject>`** (`TObject : RectObject, new()`) - object creation. `Redo`
  builds a brand-new object with a fresh `ObjectId` only on the *first* call (cached afterward via
  `OperationValueCached<TObject>`, so redo-after-undo re-adds the exact same instance/id rather than
  minting a new one); `Undo` removes it. Leaves implement only `NewObjectNamePrefix` and
  `UpdateCreatedObject` (type-specific field seeding). **That hook is where the per-type SIZE seed
  lives**: an empty `Sizes` track reads as zero now (root `CLAUDE.md`), so a Shape and a Text are each
  given an explicit first keyframe at creation - `UserSettings.GameEditor.Creation`, through
  `Base/SizeSeed` - while a bare rect, an effect and a prefab placement are deliberately left without
  one and stay extentless group nodes. `OpKeySize` asks `SizeSeed` the same question when the author
  adds a size keyframe to a track that has none, so the two cannot drift. Every operation can reach
  those settings: `Settings` (a `GameEditorSettings`, held by reference so `Pull` reaches it) is
  injected by `OperationPool` in `Construct`, beside `StateBuilder`.
  **A Text seeds a FONT size as well**, an `AutoFontSizeKey` over the whole band - a rect says where
  glyphs lay out, not how big they are, and an empty track falls back to `TextRules.FontSize_Fallback`
  whatever the block measures. Auto rather than plain so the text keeps fitting when the rect is
  resized; `OpKeyTextFontSize` still adds a PLAIN key on an empty track - on a non-empty one it
  copies the nearest key WHOLE, kind included, so a key added inside an auto-sized stretch stays auto.
  **A NEW OBJECT WITH A PARENT SPANS IT, ANCHORED AT BOTH ENDS**, and the playhead does not come
  into it: "create this under what I have selected" is one decision, and an object starting wherever
  the clock was parked lands in the middle of its parent and has to be dragged out to both edges
  every time. Inside a TEMPLATE that is always the case, even with the reference left unset - the
  root is what everything hangs off, so `ResolveNewSpan` resolves an unset parent to
  `ObjectId.PrefabRoot` before asking. Without a parent OBJECT nothing changed: a root object in a
  level is bounded by nothing, so it keeps `SecondsExists` from the frame handed in - which is also
  what keeps the layer search honest, since `LayerMath` answers "what is occupied over THESE frames"
  and a whole-level window would make every new object climb one layer higher than the last.
  `FindFirstFreeLayer(scope, startLayer, parentId, window)` picks the new object's `Layer`: it searches
  upward for the smallest **local** layer whose **effective** (parent-chain-summed, via `Core`'s
  `LayerMath`) layer isn't already taken anywhere in the scope. Two objects under different parents
  can share a local layer without colliding, and can collide despite differing local layers -
  so never collision-check `obj.Layer` directly. `startLayer` is `ValueRules.DefaultLayer` for a
  plain create, or the lane the author right-clicked for timeline create-in-place.
- **`KeyframeOperation<TObject, TKeyframe, TKeyState>`** - structural Add/Remove/Move of a single
  keyframe on one track of one object (`Operations/Keyframes/*`, `IKeyframeOperation` non-generic
  surface for callers that only have a `System.Type`, e.g. `LocalTimelineView` /
  `KeyOperationTypes`). All the hard parts - sorted-list binary search (`FindIndexByFrame`,
  `FindInsertIndex`, `FindNearest`), keeping the SDK's `List<TKeyframe>` and the native
  `NativeListedHashMap<ObjectId, TKeyState>` group in lockstep, the Move-onto-occupied-frame no-op
  (`MoveSkipped`) - live here once; leaves implement only 4 abstract accessors
  (`GetKeyframes`/`GetGroup`/`ToState`/`BuildNewKeyframe`). **Never write
  `InsertState`'s shifted result back with `group.SetSlice`/`SetRange`**: `SetRange` APPENDS its span,
  doubling the sublist's length and leaving a garbage tail (`Docs/Architecture/LEVEL_OPERATIONS.md`).
- **`KeyframeValueOperation<TObject, TKeyframe, TKeyState>`** - in-place edit of an *existing*
  keyframe's payload/ease (Frame never changes - that's `KeyframeOperation`'s Move). Deliberately a
  separate hierarchy from `KeyframeOperation` even though it duplicates the tiny sorted-search
  helper, to keep "structural" and "value edit" concerns from tangling. `Operations/KeyframeValues/*`
  (`IKeyframeValueOperation` mirrors `IKeyframeOperation`'s non-generic-surface role, consumed by
  `InspectorKeyXxxView` track views).
- **`EditEffectResourceOperation<TValue>`** - `EditObjectOperation`'s counterpart for a field that
  lives on a shared `EffectData`/`EffectState` **resource** (keyed by `EffectId`,
  `LevelState.EffectInstances.States`) rather than on one object. An `EffectObject` only *references*
  a reusable `EffectData` preset - it doesn't own its own `Core`/`Forces`/`Shape`/`Angle`/`Scale`/
  `Color`/`Config` - so editing one of these is a resource edit that intentionally updates **every**
  `EffectObject` pointing at that `EffectId`. This is what the ~25 `Operations/Objects/
  OpLevelObjectEffectXxx` leaves subclass despite their `OpLevelObject...` name; don't model a new
  effect-field edit as an `EditObjectOperation<..., EffectObject>`.
- **`ModificationRecorder`** - the per-instance prefab override recorder; see its own section below.
- **`ShapeVerdictResync`** - the opaque/transparent counterpart of `SpanStateResync`: recomputes
  `LevelState.ShapeInstances.Shaders` after an edit that could flip a `ShapeObject`'s `Auto` verdict
  (colour alpha, UV track, texture, `ShaderType` itself). Nothing is cached for Undo - restoring the
  model and resyncing again *is* the revert. Opt in per operation with `ResyncsShaderVerdict`
  (`EditObjectOperation`/`KeyframeOperation`/`KeyframeValueOperation` all honour it), the same
  opt-in shape as `ModificationField`. `ResyncAll(level.Game, ...)` is the level-wide form the
  texture/theme resource operations use, since those change the inputs of *every* object's verdict
  at once. **Scope-gated exactly like every other `LevelState` write** (`TargetScope == level.Game`),
  and here that is not merely a wasted lookup: `ObjectId` numbering is scope-relative, so a
  template-inner id can collide with an unrelated level object's, and resyncing against the template
  would overwrite *that* object's verdict with a reading taken from a different object. A template
  edit reaches the canvas through `PrefabMaterializer.Resync` instead.
- **`ResourceMetaSync`** - keeps `LevelMeta.ResourcesMeta` in step with the level's own resource
  dictionaries when a resource is imported. A record is created **at import**, not left for the
  author to add later, because that is the only moment the content hash can be taken at all: the
  bytes are in hand exactly once, and nothing downstream can recover them from a resource that has
  since moved, been re-encoded, or vanished behind a dead URL. The record it creates is deliberately
  EMPTY apart from its identity and hash (license `NoSpecified`, no authors, no url) - an honest
  description of what is known one click after a file picker, which a publish profile then refuses
  until the author fills it in.
- **`LicenseInfoSettings`** (folder root) + **`Composites/Values/LicenseValueView`** - the
  authoring side of attribution. **Where a licence can be READ is not something the format knows**:
  `TypicalLicenseType` is an identity the level file stores, while the address of the text behind it
  is presentation - it changes when a steward moves their site and belongs to no level - so it
  lives beside the editor rather than in the SDK, the same split `EditorSettings` already makes
  against `LevelRules`. Those addresses used to be the enum's own `///` comments, which is exactly
  the problem this replaces: a url in a doc comment is readable by a developer holding the source
  and by nobody else, so an author picking "CC BY-NC-SA 4.0" had no way to find out what they were
  agreeing to. `LicenseValueView` is an ordinary `IValueView<ILicense>` (NoSpecified / Typical /
  Custom) that queries pre-existing named elements off whatever root it is handed, so the level's
  own licence block and the per-resource one are one piece of code against two pieces of markup.
  `Docs/LICENSING-STRATEGY.md` is the wider record.
- **`LevelSnapshotOperation`** - the whole-aggregate swap: `Init(before, after, beforeMeta, afterMeta)`
  and a `Redo`/`Undo` pair that runs `StateBuilder.RemoveLevel` → `LevelSnapshotUtils.Apply` (level and
  meta together) → `StateBuilder.AddLevel`. Two leaves, `OpLevelFixRules` and `OpLevelRawEdit`, and
  both exist for the same reason: their session writes by reflection to arbitrary properties, so there
  is no per-field operation to decompose into and no incremental `LevelState` path that covers "an
  object appeared, a resource left, a polymorphic value changed shape" at once. `RemoveLevel` MUST run
  against the OLD model (it reads the level's own `Resources` to decide what leaves `LevelState`).
  Shared known limit: `RegistryManager` is not rebuilt, so a batch that re-files a resource under a
  different id leaves its id map stale - both callers compare the resource id sets across the commit
  and tell the author to reload.
- **`NotImplementedOperation`** - thrown by the unused `GetValue`/`SetValue` overload pair on
  `UpdateValueOperation`/`EditObjectOperation` when a target you didn't opt into gets called; not a
  general-purpose exception type.

### Direct `LevelEditorOperation` subclasses

Reach past the bases above when an edit touches more than one field/target atomically, or needs
custom state bookkeeping the bases don't model:
- `OpGroup` - several operations applied, undone and redone as ONE step; the only
  `ICompositeOperation`. **Undo runs the children in reverse**, and that is correctness rather than
  symmetry: a group deleting a parent and its child restores nothing if the child is re-added
  before the parent exists, and reparents do not commute either. It owns no scope of its own -
  `Services.GameEditor`'s `EditorExtensions.PinScope` pins `TargetScope`/`TargetCounter` recursively
  onto every child once, before the first `Redo`, because a child left unpinned falls back to
  `level.Game` and, `ObjectId` numbering being scope-relative, would edit an unrelated object inside
  Prefab Mode. `OperationNameKey` forwards whatever key its caller passed, so a forty-clip drag
  still reads as `op_level_object_move` in the log. Built through
  `Services.GameEditor`'s `GroupBuilder`, which never wraps 0 or 1 operations - zero executes
  nothing, one executes itself unwrapped, keeping every ordinary single-selection field edit on
  exactly the path it has always been on.
- `OpLevelDeleteObject`, `OpLevelChangeObjectType` - whole-object remove/replace via
  `StateBuilder.AddObject`/`RemoveObject`.
- `OpLevelPasteObjects` / `Operations/Audio/OpLevelPasteAudioTrack` - the clipboard's insert half.
  Deliberately not `CreateObjectOperation`/`OpLevelCreateAudioTrack` subclasses: those BUILD their
  object and have no way to take one that already exists, and a pasted subtree's internal parent
  links only become valid once every id in it has been minted, which is one step by construction.
  Both follow `CreateObjectOperation`'s "mint once, replay forever" cache (`OperationValueCached`),
  so a redo-after-undo re-inserts the same instances rather than a second copy. The object one
  delegates the copy/remap/shift arithmetic to `Core`'s `ObjectSubtreeUtils` (`Collect` on the copy
  side, `Materialize` here) and re-runs `PrefabMaterializer.MaterializePlacement` for any copied
  `PrefabObject`, whose `ObjectIds` arrive deliberately empty. Neither implements
  `IObjectTargetedOperation` - a paste has no one target, same as `OpGroup`.
- `OpLevelObjectColliderId` / `OpLevelObjectShapeId` - one pair, one shape per question: what the
  object is HIT as, what it is DRAWN as. Both need a `levelState.ShapeInstances` map updated in
  lockstep with the model field (`Colliders` / `Shapes`), and `EditObjectOperation` has no hook for a
  side-channel state write like that. Neither sets `ResyncsShaderVerdict`: `ShapeShaderResolver`
  reasons about alpha, and geometry contributes none.
- `OpLevelObjectPrefabId` - none of null→X / X→Y / X→null is a plain field swap: it calls
  `PrefabMaterializer.MaterializePlacement`/`DestroyPlacement` to build/tear down the placement's
  materialized subtree, so it can't be an `EditObjectOperation<PrefabId, PrefabObject>`. It is also the ONE place
  a prefab edge is added, so it refuses a cycle (`WouldCreateCycle`: a template placing itself
  materializes nothing) as a no-op Redo, consistent under Undo.
- `OpLevelObjectMove` - drag-gesture op: shifts the whole `Span` and `Layer` together in one undo
  step (three separate `EditObjectOperation`s would need three undo presses to revert one drag).
  The shifted span is stored as authored, unfitted - dragging a child past its parent's edge hides
  what no longer fits, so dragging back brings it back.
- `OpLevelObjectSlip` - the timeline Edges tool's "slip": every keyframe of one object moves inside
  its own **unchanged** span. Deliberately not a group of `KeyframeOperation` Moves, and that is
  correctness rather than economy - `InitMove` refuses a move onto an occupied frame
  (`MoveSkipped`, since `RuleCollectionUnique(Frame)` forbids two keys on one frame), and shifting a
  whole track by +3 means every key lands on one its neighbour has not vacated yet. Writing the
  frames directly (through the SDK's own `ObjectTracks`, so all eleven tracks are covered without an
  eleven-branch switch) is collision-free by construction: one shared delta is injective and
  order-preserving. The delta is clamped by the operation itself, not by the caller (unlike
  `OpLevelObjectMove`'s convention) - what limits a slip is the object's own keyframes, which the
  caller would have to walk identically to find out. It **refuses** a materialized prefab child: an
  override is recorded per field, and one gesture here touches up to eleven of them.
- `OpLevelObjectSplit` / `OpLevelAudioTrackSplit` - the Scissors tool. Cutting one clip cuts its whole
  subtree at the same GLOBAL frame, each object judged on its own **resolved** span
  (`Core`'s `ObjectSplitMath` holds the pure geometry: side classification, span halving with
  anchors following their own edge, keyframe partition where a key exactly ON the cut goes RIGHT, as
  the right half's own FIRST local frame, since a span is half-open). Three things about the order are load-bearing: every
  object is classified **before** anything is mutated (truncating the root changes every
  descendant's resolved span); the right half is minted through `ObjectSubtreeUtils
  .MaterializePreserving` rather than `Materialize`, which shifts a paste onto a target frame and
  hunts a free layer; and the copies are minted **once** and cached, exactly like
  `OpLevelPasteObjects`, so a redo after an undo re-inserts the same instances. The left half is
  restored by instance on Undo, not by field - a cut drops keyframes, and `ObjectTracks` can move or
  remove one but never put it back. Audio's own half is one extra field: `SplitOffsetTime` advances
  the clip's playhead by what the left half consumed, `|Speed|` either way for the same reason
  `OpLevelAudioTrackSpanFit.Fit` is direction-agnostic. Both refuse a materialized prefab child.
- `OpLevelObjectParent` - reparenting does **not** touch the child's own span: the span is authored
  data and a reparent is not an edit of it, so the new parent just decides which part of it plays
  (`Base/SpanStateResync` re-mirrors the child and its subtree into `LevelState`; nothing is cached
  for Undo, since restoring the model and resyncing again *is* the revert). Two older designs are
  gone: stretching the new parent to cover the child (which silently rewrote objects the author never
  selected), and then fitting the child into the parent (which destroyed the author's own numbers).
  It also **refuses** (no-op Redo + error log) a move that would push a chain past
  `LevelRules.MaxObjectDepth`: it's the one edit that can breach the depth the runtime can actually
  walk (`LevelPlayerSettings.MaxChildInherit`, a `stackalloc` in `BuildInstancesParentingJob`), and
  past it an object silently composes against a mid-chain ancestor. The check is `Core`'s
  `HierarchyMath.WouldExceedDepth` - shared with `PrefabMaterializer`, the only other edit that can
  deepen a chain - and counts the new parent's depth **plus the moved subtree's height**, since
  moving a deep subtree is what actually breaches it.
- `OpLevelObjectAlignment` - Text alignment's Horizontal+Vertical edited as one logical field.
- `OpLevelAudioTrackSpanFit` - stretches a track to exactly the part of its clip it can still play,
  cut at the level's end. Its `Init` takes the clip's length (an operation can't reach
  `AudioRegistry`); everything else - `OffsetTime`, `Speed`, framerate, `FrameDuration` - it reads
  itself, in the static `Fit` (`Tests/AudioTrackSpanFitTests`). The result is computed on the FIRST
  `Redo` and cached: re-deriving it every time would let an `OffsetTime` edit made between an Undo
  and a Redo change what the operation does.
- `OpLevelObjectRemoveModifications` / `OpLevelObjectClearModifications` - per-instance override
  removal, see "Per-instance prefab overrides" above.
- `Operations/Beat/*` + `Base/BeatSegmentOperation<TValue>` - the level's beat grid
  (`GameEvents.Beats`, SDK). The base is `AudioTrackFieldOperation`'s shape minus its `LevelState`
  half: beat segments are editor-only data and never reach `LevelState` at all, same as `Markers`
  (see `OpGameKeyMarker`), so there is no runtime mirror to keep in lockstep. **Every one of them
  addresses its segment by `Span.StartFrame`** - legal because segments may not overlap, and the
  same identity `KeyId` already uses for level-global keyframes, with the same consequence: an edit
  that moves a segment changes what it is called, so the caller re-selects at the new start
  (`BeatSelectionService.Rebind`). `Utils/BeatSegmentUtils` owns the list side (sorted insert,
  lookup by start, overlap test, and `TryBuildFreeSpan` - what a "create one here" gesture needs so
  a fresh segment can never land illegal). `OpLevelBeatAdd`/`OpLevelBeatSpan` refuse an overlap
  outright rather than authoring a level that fails `GraphRule.BeatSegmentsOverlap`; `OpLevelBeatAdd`
  mints its segment once and caches it (`CreateObjectOperation`'s "mint once, replay forever", which
  here also preserves a tapped Bpm/Offset a rebuild would re-derive from defaults);
  `OpLevelBeatSplit` is the Scissors half, and its one piece of real logic is `SplitOffset` - the right
  half needs its own phase for the grid to keep landing on the same frames, since `Offset` is
  measured from a segment's own start (pinned by `Tests/BeatSegmentOperationTests`).
- `OpRunGenerator` - **one operation for every SDK Content/Modifier generator**, present and future
  (`BH.SDK.Generators`). A generator can create/edit/delete objects, add resources and rewrite
  level-global tracks in a single run, so there is no per-field operation to route it through. The
  generator runs exactly **once**, on the first `Redo`; every later `Redo`/`Undo` replays the
  `GeneratorChangeLog` its `GeneratorContext` journaled (re-running would mint fresh `ObjectId`s, so
  anything holding an id from before would point at nothing). `LevelState` is rebuilt wholesale
  around the change (`StateBuilder.RemoveLevel` before, `AddLevel` after - same shape as
  `OpLevelFixRules`, and for the same "no incremental path covers all of it" reason). Prefab Mode
  works for free off `TargetScope`/`TargetCounter`; a generator declaring
  `GeneratorRequirements.LevelScope` is refused there (the UI disables it first - see
  `Services.GameEditor`'s `GeneratorsView`).
- `Operations/Resources/*` - resource add/remove/update (textures/fonts/audio/shapes/effects/
  themes/prefabs) via `RegistryManager` (`Core.Services`) or the matching `Level*Service`
  (`Services.GameEditor`). The `Op*ShapeResource` trio is the one family that keeps **three** things
  in lockstep rather than one: the persisted list, the collision triangles
  (`LevelState.CompositeShapes`) and the render mesh registered with Entities Graphics. It is also
  the only family that is fully synchronous - a shape has no file behind it, so it registers its own
  runtime state instead of inheriting work a service already did asynchronously. **Redo/Undo are asymmetric by design**: Add's first Redo
  performs the actual (async-triggered-elsewhere, but already-completed-by-the-time-this-runs)
  registration; Undo only removes the persisted-list entry, it does **not** reload memory on a
  subsequent Redo - a redo-after-undo relies on the level's "Reimport" flow to actually get the
  resource back into `RegistryManager`. The asymmetry (and why the texture-image fields leave the
  reimport to the caller) is in `Docs/Architecture/LEVEL_OPERATIONS.md`; read it before changing this family.
