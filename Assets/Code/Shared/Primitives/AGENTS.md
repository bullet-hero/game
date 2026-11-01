# AGENTS.md - Assets/Code/Shared/Primitives

Read `Assets/Code/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Primitives/`

Small value types, namespaced `BH.Shared.Primitives` - except the `long`/`ulong` vectors, which are
`BH.Shared` (namespace-root, like `BHMath`) despite physically living in this subfolder.

- **`BitMask64`** - a 64-bit `IEnumerable<bool>` where the top 2 bits (`AllowMultipleIndex`=62,
  `AllowEmptyIndex`=63) are selection-policy *flags*, not data - the low 62 bits are the actual
  bitset. Setting a bit auto-corrects to satisfy `allowMultiple`/`allowEmpty`. `GetDisableMask`/
  `GetEnableMask` compute prev→next diffs and deliberately bypass that auto-correction (a diff isn't
  itself a valid "selection state", so forcing it through the same invariants would corrupt it).
- **`FixedBitArray8/16/32/64`** - plain fixed-width bitsets (`byte`/`ushort`/`uint`/`ulong`-backed),
  no selection-policy flags (unlike `BitMask64`) - just `Get`/`Set`/`And`/`Or`/`Xor`/`Not` and an
  `EnumerateTrue`/`EnumerateFalse` iterator pair. Pick the smallest one that fits your bit count.
- **`SegmentHandle`** - bare `(Offset, Length)` struct, the currency `NativeBlockAllocator` deals in;
  dereference via the *owning* allocator's `GetSlice`/`Get`/`Set`, never store a pointer yourself.
- **`long2/long3/long4`/`ulong2/ulong3/ulong4`** - see `BHMath.cs`'s entry above; the actual struct
  definitions live here, the `BHMath` partials (constructors/hash/shuffle) live at the namespace root.
- **`SerializableGuid`** - `[Serializable] class : ISerializationCallbackReceiver` wrapping
  `System.Guid` for editor-safe string serialization, with implicit `Guid`↔`SerializableGuid`
  conversion and `GetEmpty()`/`GetNewGuid()`/`NewGuid()` helpers.
