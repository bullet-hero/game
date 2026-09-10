# CLAUDE.md — Assets/Code/GameEditor/Operations

Read `Assets/Code/GameEditor/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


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
