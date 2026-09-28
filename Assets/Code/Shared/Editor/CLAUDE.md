# CLAUDE.md - Assets/Code/Shared/Editor

Read `Assets/Code/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Editor/`

`#if UNITY_EDITOR`-gated `PropertyDrawer`s for this assembly's own `Primitives/` types - same kind of
thing as root CLAUDE.md's `Services/UnityEditor` distinction (genuine Unity Editor tooling, not the
in-game level editor), just scoped to `Shared`.

- **`BitMask64Drawer`** - custom 62-cell bit-grid inspector; deliberately routes all writes through
  `BitMask64.Get`/`Set`/the `Value` setter (never raw bit twiddling), so the drawer can't produce a
  state `IsValid` would reject.
- **`FixedBitArrayDrawerBase`** + four sealed subclasses (`FixedBitArray8/16/32/64Drawer`) - same
  "read one, understand all" duplication pattern as `VoxelSpace2/3/4_32/64`.
- **`SerializableGuidDrawer`** - right-click context menu (Copy/Paste/New Guid/Empty Guid) over a
  text field.
