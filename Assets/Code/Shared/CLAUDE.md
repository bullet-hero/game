# CLAUDE.md - Assets/Code/Shared

This file is scoped to the `Shared` asmdef - the bottom layer of the dependency stack (rootNamespace
`BH`, everything lives directly under `BH.Shared` or a sub-namespace). It has **no dependents below
it** - engine-light, cross-cutting utilities only: math/collections/spatial primitives, logging, a
generic FSM, and Unity-adjacent extension methods. `Core`, `GamePlayer`, `GameEditor`, and every
`Services.*` assembly depend on this one, directly or transitively.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, etc.) - this file only adds folder-local context.

**This layer's documentation is per-subfolder.** Each file below loads only when you touch a file in
that folder.

## Folder index

| Folder | File | Size |
|---|---|---|
| `AsmRefs/` | `AsmRefs/CLAUDE.md` | 216 tok |
| `Async/` | `Async/CLAUDE.md` | 177 tok |
| `Collections/` | `Collections/CLAUDE.md` | 1829 tok |
| `Editor/` | `Editor/CLAUDE.md` | 244 tok |
| `Extensions/` | `Extensions/CLAUDE.md` | 512 tok |
| `Localization/` | `Localization/CLAUDE.md` | 369 tok |
| `Logging/` | `Logging/CLAUDE.md` | 372 tok |
| `Primitives/` | `Primitives/CLAUDE.md` | 460 tok |
| `Profiling/` | none - `Profile`/`ProfileScope`, the one catalog of the project's own profiler markers, compiled in under `UNITY_EDITOR` or `BH_PROFILING` | - |
| `Progress/` | `Progress/CLAUDE.md` | 348 tok |
| `Rendering/` | `Rendering/CLAUDE.md` | 933 tok |
| `Spatial/` | `Spatial/CLAUDE.md` | 318 tok |
| `States/` | `States/CLAUDE.md` | 383 tok |
| `Tests/` | `Tests/CLAUDE.md` | 215 tok |
| `UI/` | none - the colour wheel (`ColorWheelView`), shared by the editor's value views and the settings screen | - |
| `Utils/` | `Utils/CLAUDE.md` | 1381 tok |

## What lives at the namespace root (no subfolder)

Small, frequently-`using`'d types that don't warrant their own folder - all under `BH.Shared`
directly, except `alignment`, `defaults`, `color`/`color2` and `constants`, which are `BH.SDK` now
(`Assets/Plugins/BH.SDK/UnityExtensions/`) under the same names (files are lowercase to mirror
`Unity.Mathematics` naming, e.g. `float2`/`int2`):

- **`BHMath.cs`** - `static partial class BHMath`, the project's math helper library on top of
  `Unity.Mathematics.math` (rotation - five of whose primitives now delegate to `BH.SDK.Math2D`, see
  `Transforms/` - lerp/clamp variants, angle math in both radians and degrees,
  `Approximately` overloads with/without epsilon). `long2`/`long3`/`long4`/`ulong2`/`ulong3`/`ulong4`
  each add a `BHMath` partial with constructors/hash/shuffle - same generated shape as Unity's own
  `int2`/`uint2`/etc, just extended to 64-bit (Unity.Mathematics doesn't ship long/ulong vector
  types). Don't hand-edit the swizzle/operator boilerplate in these files if regenerating.
- **`alignment.cs`** - named `float2` presets for anchor/pivot points, in two groups. The nine
  rectangular ones (`center_middle`, `left_bottom`, ...) span `(0,0)` to `(1,1)` and are what a rect
  HAS. The rest - `rightTriangle`, `equilateral3/5/7/9/11` - are the pivot that rotates a built-in
  shape about its **centre of mass**, and only the six forms whose centre of mass is not their box
  centre have one; every even-sided polygon and the circle balance on `center_middle` exactly.
  **Their meaning reversed** when the shape library was regenerated: the geometry used to be centred
  on each polygon's circumcentre and these moved it onto its bounding box, and now the geometry is
  AABB-centred and these move the pivot the other way. It is one offset seen from either end, so the
  numbers barely changed - they are exact now (`ShapeCatalogService.GetCentroidPivot`), where the
  previous hand-computed set drifted in the fifth decimal. A test pins them against the generated
  geometry rather than against each other.
- **`defaults.cs`** - the canonical fallback values (`position`, `size`, `rotation`, `color`, `uv`,
  ...) for when a per-object keyframe collection is empty. **This is still the name to read**, and
  what root CLAUDE.md's "empty keyframe collections are valid data" note points at - any code reading
  a zero-length keyframe slice directly must fall back to the matching `defaults.xxx` field. Seven
  of its eight TRANSFORM fields delegate to `BH.SDK.TransformDefaults`, which is where the structs
  that need them live; see `Transforms/` below.
- **`color.cs`** / **`color2.cs`** - `float4`/`(float4,float4)` named-color presets (CSS-style color
  table plus a few project-specific ones like `softRed`/`softBlue`/`yellowNice`). Purely constant
  lookup tables, safe to skim past.
- **`constants.cs`** - currently just `jobInnerBatchCount` (mirrors `CollectionHelper.CacheLineSize`)
  for sizing `IJobParallelFor` batches consistently across `GamePlayer` jobs.
- **`FastNoise.cs`** - vendored third-party noise library (MIT, Jordan Peck) ported to
  `Unity.Mathematics`. Treat as a black box; don't restructure, only consume `GetNoise`/fractal
  variants. **No longer on the playback path**: level randomness moved to `Utils/HashRandom` (see
  below), so this is now only used by the ad-hoc scripts under `Assets/Code/Test/`.
- **`FpsCounter.cs`** - plain interval-averaged FPS counter (`Update()` each frame, reads `FPS`).
- **`InstanceIdManager.cs`** - `IDisposable` allocator for reusable positive `int` instance ids
  (`NativeBitArray` + free-list `NativeQueue<int>`), grow-only `Resize`. `0` is always invalid/unset.
  Used wherever GamePlayer/GameEditor need a stable small-int id instead of an `ObjectId`/GUID.

## `Transforms/` - GONE, and where it went

`Transform2D` and `RectTransform2D` are `BH.SDK.Transforms` now
(`Assets/Plugins/BH.SDK/UnityExtensions/Transforms/`). Nothing about either struct changed -
same fields, same `Apply` composition, same `ApplyTo` overloads - only which assembly owns them, so
every call site took one `using` and nothing else. `Shared` references `BH.SDK.UnityExtensions`
for them.

Two things DELEGATE, so there is still one source of truth for each:

- **`defaults`' transform fields** (`position`, `layer`, `rotation`, `scale`, `anchor_min`,
  `anchor_max`, `pivot`) read `BH.SDK.TransformDefaults`. `size` is the eighth and does NOT - it is
  zero, where `TransformDefaults.Size` is `(1, 1)` (root CLAUDE.md, "Empty per-object keyframe
  collections"). `defaults` itself, with `alignment` and `color`, is `BH.SDK` too
  (`UnityExtensions/`), a separate type from `TransformDefaults`.
- **`BHMath`'s five rotation primitives** (`RotateVector`, `RotateVectorFast`, `GetVector`, `GetVectorFast`,
  `RotateZ`) call `BH.SDK.Math2D`. They keep their extension-method form here; the SDK's are plain
  statics, because a second `RotateVector(this float2, …)` would be ambiguous in every file that has
  both namespaces in scope - which is most of the project.
