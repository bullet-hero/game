# AGENTS.md - `Assets/Code/GameEditor/Operations`

Read `Assets/Code/GameEditor/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local; the full text is
`Docs/Architecture/LEVEL_OPERATIONS.md`, "Prefab operations".

The subfolders follow the naming convention in the layer file (`Objects/`, `Keyframes/`,
`KeyframeValues/`, `LevelKeyframes/`, `LevelKeyframeValues/`, `Resources/`, `Audio/`, `Beat/`).

## Flattening a placement - `Objects/OpLevelObjectPrefabFlatten.cs`

- **The materializer is never called** - each `PrefabObject` becomes a plain `RectObject` under the same
  `ObjectId` (a remove/add in `LevelState`, which differs only by `ObjectType`); `DestroyPlacement` would
  delete the copies.
- **A nested placement is flattened with its whole CHAIN** - otherwise its copy loses the one reason
  `PrefabMaterializer.FindPlacements` skips it (its id as a VALUE in the outer `ObjectIds`) and the next
  inner resync overwrites unrelated host ids (`Core.Tests`' `PrefabFlattenResyncTests`). The chain is
  collected on the FIRST `Redo` and cached.
- A placement that is another placement's materialized copy is **refused**. The pure half is the SDK's
  `PrefabFlattenUtils`, shared with `mod_prefab_flatten`.

## Packing a selection - `Objects/OpLevelObjectPrefabPack.cs`

- **ONE operation, not a group of three**: a created object hunts a free layer and lives for
  `SecondsExists`, a packed placement must sit on layer zero and span exactly what it swallowed.
- The pure half is `Core`'s `PrefabPackUtils`; **a pack KEEPS a placement's materialized copies** (a
  copy drops them) and remaps their `ObjectIds` VALUES, not keys.
- An object some OTHER placement owns is dropped, at the UI (`PrefabPackService`) and again here for a
  child no surface can see. No confirmation, unlike flatten.
