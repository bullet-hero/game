# AGENTS.md - Assets/Code/Shared/Spatial

Read `Assets/Code/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Spatial/`

Uniform-grid spatial hashing, in 32-bit (`uint`-cell) and 64-bit (`ulong`-cell) flavors, and 2/3/4-D
voxel space wrappers over them.

- **`SpatialUtils.WorldToCell32/64`** - world-space float(s) → unsigned integer cell coordinate(s),
  `Assert`s the result doesn't overflow the target type's range (catches "world bounds too large for
  cell size" misconfiguration early instead of silently wrapping).
- **`SpatialHash32`/`SpatialHash64`** - thin `IEquatable` wrapper around a single `uint`/`ulong`
  hash value (usable directly as a `NativeHashMap`/`NativeParallelMultiHashMap` key).
- **`VoxelSpace2_32`/`VoxelSpace3_32`/`VoxelSpace4_32`** (and the `_64` variants) - precompute
  `InvCellSize`/`Min`/`Space` (cell counts per axis) from a `(cellSize, min, max)` AABB, then
  `IndexCellHash(cell)`/`IndexPointHash(worldPos)` produce a `SpatialHash32/64` via a row-major
  `y*Space.x+x`-style flattening (extended to 3/4 dimensions accordingly). All dimension/bit-width
  combinations follow the exact same shape - read one (`VoxelSpace2_32`) to understand all six.
