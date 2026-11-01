# AGENTS.md - `Assets/Code/Shared`

This file is scoped to the `Shared` asmdef - the bottom layer of the dependency stack (rootNamespace
`BH`, everything lives directly under `BH.Shared` or a sub-namespace). It has **no dependents below
it** - engine-light, cross-cutting utilities only: math/collections/spatial primitives, logging, a
generic FSM, and Unity-adjacent extension methods. `Core`, `GamePlayer`, `GameEditor`, and every
`Services.*` assembly depend on this one, directly or transitively.

Read root `AGENTS.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, etc.) - this file only adds folder-local context.

**This layer's documentation is per-subfolder.** Read the relevant file below before editing a file in that folder.

## Folder index

| Folder | File |
|---|---|
| `AsmRefs/` | `AsmRefs/AGENTS.md` |
| `Async/` | `Async/AGENTS.md` |
| `Collections/` | `Collections/AGENTS.md` |
| `Editor/` | `Editor/AGENTS.md` |
| `Extensions/` | `Extensions/AGENTS.md` |
| `Localization/` | `Localization/AGENTS.md` |
| `Logging/` | `Logging/AGENTS.md` |
| `Primitives/` | `Primitives/AGENTS.md` |
| `Profiling/` | none - `Profile`/`ProfileScope`, the one catalog of the project's own profiler markers, compiled in under `UNITY_EDITOR` or `BH_PROFILING` |
| `Progress/` | `Progress/AGENTS.md` |
| `Rendering/` | `Rendering/AGENTS.md` |
| `Spatial/` | `Spatial/AGENTS.md` |
| `States/` | `States/AGENTS.md` |
| `Tests/` | `Tests/AGENTS.md` |
| `UI/` | none - the colour wheel (`ColorWheelView`), shared by the editor's value views and the settings screen |
| `Utils/` | `Utils/AGENTS.md` |

## The namespace root (no subfolder)

Each type in full: `Docs/Architecture/SHARED_LAYER.md`. `alignment`, `defaults`, `color`/`color2`
and `constants` are `BH.SDK` (`Assets/Plugins/BH.SDK/UnityExtensions/`) under the same lowercase
names; the rest is `BH.Shared` directly.

- **`BHMath`** - math on top of `Unity.Mathematics.math`, plus `long2`..`ulong4` partials (64-bit
  vectors Unity does not ship). Don't hand-edit the generated swizzle/operator boilerplate.
- **`alignment`** - nine rectangular anchor/pivot presets, and six centre-of-mass pivots
  (`rightTriangle`, `equilateral3/5/7/9/11`) for the AABB-centred built-in shapes, exact from
  `ShapeCatalogService.GetCentroidPivot` and pinned by a test against the generated geometry.
- **`defaults`** - **the name to read** for an empty keyframe slice (`defaults.xxx`,
  `Docs/Architecture/KEYFRAME_FALLBACKS.md`).
- **`constants.jobInnerBatchCount`** - `IJobParallelFor` batch size across `GamePlayer` jobs.
- **`FastNoise`** - vendored (MIT), a black box, **not on the playback path** - level randomness is
  `Utils/HashRandom`.
- **`InstanceIdManager`** - reusable positive `int` ids, grow-only; `0` is always invalid/unset.
- `color`/`color2` (constant colour tables) and `FpsCounter` are safe to skim past.

## `Transforms/` is gone

`Transform2D`/`RectTransform2D` are `BH.SDK.Transforms`; two things here DELEGATE to the SDK so each
fact has one source (`Docs/Architecture/SHARED_LAYER.md`):

- `defaults`' seven transform fields read `BH.SDK.TransformDefaults` - **`size` does NOT**: it is
  zero, where `TransformDefaults.Size` is `(1, 1)`.
- `BHMath`'s five rotation primitives call `BH.SDK.Math2D` but stay extension methods here; the SDK's
  are plain statics, since a second `RotateVector(this float2, …)` would be ambiguous project-wide.

## Docs

- `Docs/Architecture/SHARED_LAYER.md` - what each root type and each `Utils/` helper is, and why.
- `Docs/Architecture/NATIVE_COLLECTIONS.md` - the collections: per-type tour, measurements, reasons.
