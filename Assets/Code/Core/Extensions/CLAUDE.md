# CLAUDE.md - Assets/Code/Core/Extensions

Read `Assets/Code/Core/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Extensions/

static extension methods operating across the two data shapes (see "Mental
  model" above): `LevelValuesExtensions`/`LevelStateValuesExtensions` (SDK value → `*State`,
  tag-preserving conversion only), `StateValuesExtensions` (the key-addressed resolver, see
  "Determinism"),
  `StateValuesEquatable` (generic `Equals`/`GetHashCode` per `*State`), `EffectStateValuesExtensions`/
  `PostProcessingStateValuesExtensions` (the reverse `*State` → SDK round-trip, used by the in-game
  editor's Effect/PostProcessing inspectors).
