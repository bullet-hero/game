# Level operations: the traps behind the base classes

The shape of the operation layer (the bases, `TargetScope`, `ModificationRecorder`, `Describe`) is in
`Assets/Code/GameEditor/Base/CLAUDE.md`, and the history tree is in `OPERATION_GRAPH.md`. This file holds
what those do not: the mechanics that fail silently when changed, stated as facts about the code now.

## Keyframe operations

- **`KeyframeOperation.InsertState` never writes the shifted result back with `SetSlice`/`SetRange`.**
  `NativeListedHashMap` has no "insert at index": the operation appends (the sublist grows by one) and
  then shifts the elements in between with per-element `SetElement` writes. `NativeFlattenedList.SetRange`
  has APPEND semantics - it resizes the sublist to its current length plus the written span's length - so
  a same-length `SetSlice` after the `Add` doubles the sublist's `Length` and leaves the new tail as
  uninitialised data. It surfaced as a garbage `type` field and an `ArgumentOutOfRangeException` in
  `StateValuesExtensions.GetFloat2` once a later Remove exposed the bogus trailing entries.
  `AudioKeyframeOperation` has the same method for the same reason.
- **A Move onto a frame held by a DIFFERENT keyframe is a no-op** (`MoveSkipped`; Undo mirrors it). Two
  keys on one `Frame` would break `FindIndexByFrame`'s binary search and leave two native entries no read
  path can tell apart.
- **Level-global tracks keep their runtime mirror in a `NativeSortedList<int, TKeyState>` keyed DIRECTLY by
  frame** (the Camera, Player, PostProcessing and Themes groups of `LevelState`), where object and audio
  tracks use an owner-keyed `NativeListedHashMap`. So `LevelKeyframeOperation` needs no `InsertState`
  shift - a sorted list keeps itself ordered - and `LevelKeyframeValueOperation` writes positionally with
  `SetValueAtIndex(index, value)` instead of `SetElement(id, index, value)`. The track list is
  `LevelKeyOperationTypes` in `Services.GameEditor`; `GameEvents.Markers` is the one exception, handled by
  `OpGameKeyMarker`/`OpGameKeyMarkerValue` because markers are editor-only and never reach `LevelState`.
- **`TKeyframe` of the level-global bases is constrained to `IFrame`, not `IKeyframe`**: `Checkpoint` and
  `BoolKey` (Visibles/Controls/Collisions) have no Ease. `BuildNewKeyframe` has a working default there
  (the public parameterless constructor plus `Copy()`), so a leaf overrides it only for a level-wide
  default: `OpGameKeyTheme` answers `ThemeId.Null`, `OpGameKeyBackground` black.

## Audio tracks

- **`OpLevelCreateAudioTrack.FindFreeAudioLayer` is `FindFirstFreeLayer` with a ceiling.** Pass 1 is the
  same rule (the first lane no track occupies at all, frames ignored). `AudioLayer` is a hard
  `[MinAudioLayer, MaxAudioLayer]` (the player's concurrent-track limit, not a preference), so the search
  cannot climb: it wraps and, once every lane is taken, settles on the lane with the FEWEST OVERLAPPING
  FRAMES - overlap is what the author hears, and a lane holding six tracks elsewhere on the timeline is
  free where the new one lands. Ties break on track count, then on the lane the scan reached first from
  the requested one, so the result never depends on `Dictionary` order. A paste keeps its authored lane and
  moves off it only when that lane is occupied where the copy lands.
- **`OpLevelAudioTrackSplit.SplitOffsetTime` is direction-agnostic on `Speed`**, like
  `OpLevelAudioTrackSpanFit.Fit`: `OffsetTime` is measured from whichever clip end the track starts at, and
  the distance travelled from it grows at `|Speed|` either way.

## Beat operations

`OpLevelBeatSpan` does not compensate the phase when the start moves: `Offset` is measured from the
segment's own start, so moving the segment carries its grid along, which is what "move this section of the
song" means. Trimming the start edge does slide the grid against the audio, and the author fixes that with
a slip. `OpLevelBeatSplit` gives the right half its own `Offset`, since the grid has to keep falling on the
same frames; the failure is invisible (beats stay evenly spaced, off the music), which is why `SplitOffset`
is a static with a test.

## Prefab operations

- **`OpLevelObjectPrefabPack` is one operation, not an `OpGroup` of three, and not
  `IObjectTargetedOperation`.** The obvious composition - `OpLevelAddPrefabResource`, N x
  `OpLevelDeleteObject`, `OpLevelCreatePrefabObject` - fails on the last step: a created object hunts a free
  layer and lives for `SecondsExists`, whereas a packed placement must land on layer zero and span exactly
  what it swallowed, or the content it now owns shifts in draw order and in time. Deleting the originals
  cannot be composed either: a placement among them destroys its own copies, so a second delete addressed
  at one of those copies finds nothing. Like `OpGroup` and `OpLevelPasteObjects` it has no one target, so
  the per-object case of `ResyncIfPrefabScoped` does not apply.
- **Packing a single plain Rect is the one shaped case**: that node BECOMES the template's root under its own
  name and keys, rather than sitting one level inside an empty placement. `PrefabPackUtils` decides (two
  refusals); the operation only spends the layer and span it hands back. The same behaviour was tried
  against a model with no `Prefab.Root` and pulled out: everything the Rect carried had to move onto an
  anonymous placement and the node stopped existing in the hierarchy
  (`Docs/Issues/PREFAB_ROOT_HISTORY.md`).
- **A pack reserves the placement plus every copy it will materialize** from the id budget before it
  writes, so it never leaves a placement showing nothing; the template's own objects cost nothing (a fresh
  `Prefab` is its own id counter, starting at one). A BULK create whose size is only known after the run
  (`OpRunGenerator`) reserves `ObjectIdBudget.BulkRunReserve` instead.
- **`OpLevelCreatePrefabObject` may arrive already seeded with a `PrefabId`** because placing a prefab is two
  writes (the placement and its materialized copies) and they cannot be two operations in one group:
  `OpLevelObjectPrefabId` is addressed by `ObjectId`, which is minted inside this operation's own Redo.
- **Scissors on prefab content.** A placement is cuttable (its in-point, `PlacementOffset`, makes two halves
  one template read from two points, so no template edit and no per-child override). A materialized child is
  not: it is rebuilt on the next Resync and an override is keyed by a template-inner id a brand-new second
  half can never have. `OpLevelObjectSplit.CanCut` is public static because the timelines ask it before
  offering the gesture; a refusal inside Redo would leave a no-op step on the undo stack. Copies are never
  classified: shrinking or lifting one would leave its placement's `ObjectIds` naming a gone object for a
  subtree the next resync rewrites.
- **`OpLevelObjectPrefabFlatten` unpacks one level by default**: each nested copy stays a real placement of its
  own template (provided its id table can be moved into the host's ids; otherwise it is flattened with its
  chain). Flattening every nested template as well is opt-in, because it leaves nothing in the level linked
  to the inner templates. The materializer is never called - destroying a placement deletes its copies,
  the opposite of this.
- **`OpLevelObjectSlip` refuses a materialized prefab child**: overrides are recorded per field and a slip
  touches up to eleven tracks at once. A placement's own slip is `OpLevelObjectPlacementOffset`, because its
  tracks are template copies that `ApplyRoot` overwrites.

## Resource operations

- **Every texture-image field except the UV rect is an input to LOADING.** `OpLevelTextureResourceKind`,
  `Alpha`, `Compression`, `Sampling` and `Wrap` write the model and nothing in `LevelState` mirrors them;
  the reimport is the caller's job (`LevelResourcesService`), because loading is async and an operation is
  synchronous. An undo restores the field and leaves the texture in memory as the redone value loaded it,
  until the next reimport. `TextureDecoder` is the single writer of anything on the `Texture2D`: poking
  `filterMode` or `wrapModeU` from an operation would make a second writer that a reload silently reverts.
  Compression is the field whose reload cannot be skipped at all (the format is decided at pixel upload).
  An Opaque claim also reaches the render path (`ShapeInstancesGroup.IsFormatOpaque` flips Auto shader
  verdicts); the reimport ends in `ShapeVerdictResync.ResyncAll`.
- **`OpLevelTextureResourceWrap` writes both axes as one step**: they are one authored answer about what
  surrounds the picture, and two operations could replay in an order that never existed. A caller changing
  one axis passes the other's current value.
- **`OpLevelTextureResourceUV` is the one that applies itself completely**: a UV rect is the default mapping
  the registry hands to objects with an empty UVs track (`FrameMath.GetGlobalUV`'s fallback), so the registry
  is its only writer, there is no file read or material churn, and Undo is genuinely symmetric. It takes the
  `RegistryManager` because both halves must travel together.
- **`OpLevelAddTextureResource`/`OpLevelRemoveTextureResource` are asymmetric by design.** The runtime
  registration (`RegistryManager.AddUserTexture`) happens BEFORE the operation exists
  (`LevelResourcesService.AddTexture`). The first Redo only records the persisted list and mirrors
  `levelState.ShapeInstances` (without it, assigning the texture to an object throws a `NativeHashMap`
  key-not-present on the next frame). A Redo after an Undo does NOT reload it into memory; Reimport
  recovers. The same holds for remove: Undo does not reload, so the texture's opacity entry stays gone and
  the objects on it render transparent until Reimport. Both end in `ShapeVerdictResync.ResyncAll` so Redo and
  Undo stay symmetric.
- **The `Op*ShapeResource` trio is synchronous and keeps three things in lockstep** (the persisted list, the
  collision triangles in `LevelState.CompositeShapes`, the render mesh registered with Entities Graphics).
  An update rebuilds both runtime consumers rather than patching them: Entities Graphics has no "edit a
  registered mesh" and a `NativeListedHashMap` entry changes length (the remove+re-add `OpLevelObjectSpan`
  does on `Frame2Id`).
- **A resource's licensing record dies with it and returns with its Undo** (`ResourceMetaSync`). Deleting a
  resource deletes its `LevelMeta.ResourcesMeta` record: keeping it showed a credit for something the level no
  longer holds, on a screen that cannot tell (`LevelLicensesView` opens from the level card, where
  `metadata.json` is the only file in hand; cross-checking against the resources would mean opening
  `level.json`, which the meta/level split exists to prevent). The remove operation caches the record
  together with its INDEX - authors, url and licence are typed by hand and the hash was taken at import, so
  nothing can rebuild it - and Undo reinserts at that index, CLAMPED, since the list may have changed in
  between (a grouped delete, later edits). List order is load-bearing: `ResourceCreditUtils` credits the
  first featured record. `PublishRule.ResourceMetaOrphaned` stays for levels that arrive already holding
  records for resources they lack (imported, hand-edited, or written by an older build).

## Testing operations

- **A `Prefab` as `TargetScope` runs the model half with no native collections.** Four operation families
  gate their `LevelState` writes on the pinned scope being `level.Game`, so a fixture that pins a template
  (put into `level.Resources.Prefabs`, so one `Level.Equals` still covers it) needs no `LevelState`, registry
  or loaded project. Most fixtures here use it; a plain `TestScope` stands in for the level where the point
  is the absence of a parent object.
- **A test operation must stay constructible with no arguments**: `OperationPool`'s static constructor
  instantiates every `LevelEditorOperation` in the AppDomain, test stand-ins included, and a throwing
  constructor takes the in-game editor down in the Editor.
- **`OperationRoundTripTests` sweeps the invariant every Undo rests on**: Redo then Undo leaves the level
  `Equals`-identical (a generated deep `Equals` over the whole graph), and Redo, Undo, Redo equals one Redo.
  It drives the operation FAMILIES it can seed (the family is the direct child of `LevelEditorOperation` in
  the chain; operations with no intermediate base are one bespoke bucket) and
  `EveryOperationFamily_IsDrivenOrExcused` names every family it cannot, with the reason, so a new
  operation in a driven family is covered the day it is written and a new family fails the sweep until
  someone decides. Instances come through the real `OperationPool` (collaborators arrive in `Construct`,
  not via `Activator`). Seeding notes: the fixture object's span must not start on frame 1 (a field bounded by
  the distance to it, `PlacementOffset`, has no room and the sweep reports a working operation);
  candidate values must DIFFER from the held one; a throw is reported against its own operation instead of
  aborting the sweep.
- **The value-keyframe family is paired with its structural twin BY NAME**, never by generic arguments:
  AnchorMin and AnchorMax close over the same three types, so a type-based lookup seeded one track while the
  operation edited the other (an index-out-of-range from deep inside the base). The replacement keyframe is
  the seeded one copied with `Ease` moved: a default-constructed keyframe equals what the twin already seeded
  (Redo would overwrite a key with its own equal), and `IColor4X4Key`/`IFontSizeKey` are interfaces that
  cannot be constructed at all.
- **Creation is judged by a different contract.** Redo mints an id off `TargetCounter` and Undo deliberately
  does not wind the counter back (the next create would take the id the undone one still holds in its cache,
  and the redo that cache exists for would re-add a collision), so a created-then-undone level is not
  `Equals`-identical. The contract is: Undo removes exactly what Redo added, and a second Redo re-adds the
  same object under the same id without minting.
