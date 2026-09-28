# CLAUDE.md - Assets/Code/GameEditor/Operations

Read `Assets/Code/GameEditor/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Flattening a placement - `Operations/Objects/OpLevelObjectPrefabFlatten.cs`

The inverse of placing, and Unity's own "Unpack Prefab": the link to the template goes, every object
the placement materialized stays exactly where it is as an ordinary object. **The materializer is
never called** - that is the whole difference from `OpLevelObjectPrefabId`, whose `DestroyPlacement`
deletes those copies. The operation replaces each `PrefabObject` with a plain `RectObject` under the
same `ObjectId`, so children keep pointing at it, and caches the originals for `Undo`. In `LevelState`
the two differ only by their `ObjectType` tag, so the entry leaves and comes back - the same
remove/add `OpLevelChangeObjectType` does, and the reason that operation still refuses a placement
outright.

**It takes the placement's whole CHAIN, and that is correctness rather than convenience.** A template
holding a nested placement materializes flat: the nested placement is copied as an ordinary entry
that is still `PrefabObject`-typed, and its own `ObjectIds` names ids in the TEMPLATE's scope.
`PrefabMaterializer.FindPlacements` skips such a copy for exactly one reason - its id appears as a
value in the outer placement's `ObjectIds`. Flatten the outer one without it and that reason is gone:
the copy reads as a genuine placement, and the next resync of the inner template writes refreshed
objects over host ids belonging to something else. `Core.Tests`' `PrefabFlattenResyncTests` is that
scenario end to end. The chain is collected on the FIRST `Redo` and cached, since it is read off the
very tables the operation clears.

A placement that is itself another placement's materialized copy is **refused** (one log line, an
empty step): its owner's next resync would put it back, so the owner is what has to be flattened -
and the chain takes this one along. The SDK owns the pure half (`BH.SDK.Utils.PrefabFlattenUtils`)
so the operation and the `mod_prefab_flatten` generator cannot drift; `Services.GameEditor`'s
`PrefabFlattenService` owns the three UI surfaces and the confirmation they share.


## Packing a selection - `Operations/Objects/OpLevelObjectPrefabPack.cs`

The exact inverse: a selection of ordinary objects leaves the scope, becomes a template in
`Level.Resources.Prefabs`, and a placement materializes it back in their stead - one undo step, and
the level looks and plays identically afterwards. The pure half is `Core`'s `PrefabPackUtils`
(`Collect` + `Pack`), which owns every rule that keeps that true and states each one against the
`PrefabMaterializer` rule it mirrors.

**It is ONE operation rather than a group of three, and that is a constraint rather than a
preference.** The obvious composition - `OpLevelAddPrefabResource`, N × `OpLevelDeleteObject`,
`OpLevelCreatePrefabObject` - fails on both ends. A created object hunts a free layer
(`FindFirstFreeLayer`) and lives for `CreateObjectOperation.SecondsExists`, whereas a packed
placement must sit on layer zero and span exactly what it swallowed, or everything it now owns
shifts in draw order and in time. And deleting the originals cannot be composed either: a placement
among them destroys its own materialized copies, so a second delete addressed at one of those copies
finds nothing left.

**A pack KEEPS a placement's materialized copies where a copy drops them**, which is the one place
`PrefabPackUtils.Collect` and `ObjectSubtreeUtils.Collect` disagree. A paste re-materializes what it
copied; a template stores its nested placements already materialized, and `FindPlacements` knows a
copy by its id appearing as a value in the owner's `ObjectIds` - so a template packed without them
would hold a nested placement owning nothing, and the next resync would mint a second set beside it.
The copies come along and their `ObjectIds` VALUES are remapped; the keys, which name ids in the
nested template's own scope, are not.

An object some OTHER placement owns is dropped rather than packed - its owner's next resync writes
it straight back, so packing it would leave the level with both. `Services.GameEditor`'s
`PrefabPackService` refuses it at the four UI surfaces; the operation drops it again when it is
reached as a child of a packable root, which no surface can see. There is **no confirmation**,
unlike flatten: a flatten is invisible, a pack says what it did in the hierarchy.
