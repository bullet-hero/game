# AGENTS.md - Assets/Code/Shared/Extensions

Read `Assets/Code/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Extensions/`

Static extension methods, grouped by target type. All are `[MethodImpl(AggressiveInlining)]` where
trivial.

- **`MathExtensions.cs`** - the biggest file in this folder by far: a full N×M conversion matrix
  (`ToInt2/3/4`, `ToUInt2/3/4`, `ToFloat2/3/4`, `ToVector2/3/4`, `ToVector2Int/3Int`, ...) across
  every vector-ish type the project touches (`int2/3/4`, `uint2/3/4`, `float2/3/4`, `Vector2/3/4`,
  `Vector2Int/3Int`, `long2/3/4`, `ulong2/3/4`, `double2/3/4`, `Color`). If a conversion you need
  isn't here, it's almost certainly missing by omission, not by design - add it following the
  existing per-type `#region` pattern rather than doing an inline cast at the call site.
- **`ColorExtensions.cs`** - `ToHex()` for `float4`/`Color` (omits alpha channel from the hex string
  when alpha is opaque).
- **`NativeCollectionsExtensions.cs`** - `NativeArray<T>.Fill(value)`, and `GetUnsafeRef`/
  `GetUnsafeReadOnlyRef` to get a `ref T`/`ref readonly T` directly out of a `NativeReference<T>`
  instead of round-tripping through `.Value`.
- **`UIElementsExtensions.cs`** - `IDisposable`-returning `SubscribeCallback`/`SubscribeValueChanged`
  wrappers around UI Toolkit's `RegisterCallback`/`Scroller.valueChanged` (UniRx `Disposable.Create`
  for the unsubscribe) - the standard way `Services.*` views wire up UI Toolkit events so they can be
  disposed alongside everything else, instead of raw `+=`/`-=` pairs. Also `Scroller.GetProgress()`
  (normalizes `value` into the scroller's `[lowValue, highValue]` range).
- **`UnityValuesExtensions.cs`** - small `Rect` helpers: `Random(xt, yt)` (point in rect at the given
  interpolants - it takes them rather than drawing them; the parameterless `UnityEngine.Random`
  overload was removed, see `Utils/HashRandom`),
  `Unlerp()` (world point → normalized `[0,1]` within the rect).
