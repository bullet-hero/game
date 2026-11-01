# AGENTS.md - `Assets/Code/Core`

Read the root `AGENTS.md` first - project-wide rules and the invariants (frames, randomness, empty
keyframe collections, parent-relative `Layer`). `Core` (asmdef) is the engine-agnostic domain layer:
level runtime state, resource loading, math/data helpers. It depends only on `Shared` and the
`BH.SDK` submodule; `GamePlayer`, `GameEditor` and every `Services.*` depend on it, never the reverse.

**This layer's documentation is per-subfolder** - read each relevant file before editing its folder.

## Folder index

| Folder | What it owns | Its own file |
|---|---|---|
| `(root)` | `LevelState`, `LevelStateBuilder`, `GameResources` (fallback quad mesh, the **two** shape materials `ShapeMaterialOpaque`/`ShapeMaterialTransparent`, VFX/audio/text prefabs, `ShapePresets`; no texture presets, no atlas), `ResourceSettings` (every `NativeCollection` capacity) | this file |
| `Services/` | DI singletons: IO, resource lifecycle, prefab resolution | `Services/AGENTS.md` |
| `Services/Pools/` | `BaseIdPool<TId>` (`Get`/`Return`/`CreateNew`), the editor's inframe id pools | `Services/AGENTS.md` |
| `Services/Loaders/` | the **two** `IResourceLoader`s (`FileResourceLoader` = local, `WebResourceLoader`) | `Services/AGENTS.md` |
| `Services/Registries/` | id ↔ live engine-object lookup tables | `Services/AGENTS.md` |
| `Editor/` | layer tooling in its **own assembly** (`Core.Editor.asmdef`): the shape generator | `Editor/AGENTS.md` |
| `Models/` | runtime data model; root files (`EffectPropertyType`, `ThemeMatrix`, `AudioLoadMode`, …) | `Models/AGENTS.md` |
| `Models/Controls/` | platform half of controls: `PlatformKind`, `InputPlatformRules` | `Models/AGENTS.md` |
| `Models/Groups/` | the `LevelState` sub-structs, one per data domain | `Models/AGENTS.md` |
| `Models/Instances/` | per-object runtime-only structs (`RectInstance`, …) | `Models/AGENTS.md` |
| `Models/KeyStates/` | the `*KeyState` structs: keyframe + still-tagged value | `Models/AGENTS.md` |
| `Models/States/` | non-keyframed value structs (`FloatState`/`IntState`/`Vector2-4State`, …) | `Models/AGENTS.md` |
| `Models/States/Effects/` | the 7 `EffectXxxState` structs (`EffectConfigState`, `EffectCoreState`, …) | `Models/AGENTS.md` |
| `Models/States/Audio/` | one struct per `AudioMixerGroup` effect (`AudioLowpassState`, …) | `Models/AGENTS.md` |
| `Models/States/PostProcessing/` | one `<Effect>State` per URP volume effect | `Models/AGENTS.md` |
| `Models/Interfaces/` | the `unmanaged`-constraint interfaces (`IFloatState`, …) | `Models/AGENTS.md` |
| `Models/Primitives/` | `ResourceId` (runtime-only, `0` = null), `FrameIndex` | `Models/AGENTS.md` |
| `Models/Components/` | `IComponentData` ECS components for `Entities.Graphics` | `Models/AGENTS.md` |
| `Models/Scriptables/` | author-configured `ScriptableObject` presets consumed by `GameResources` | `Models/AGENTS.md` |
| `Utils/` | static math/helpers, incl. `EffectGameStatic`/`AudioGameStatic` index tables | `Utils/AGENTS.md` |
| `Extensions/` | SDK ↔ runtime converters and the key-addressed resolver | `Extensions/AGENTS.md` |
| `Tests/` | `Core.Tests.asmdef`, EditMode/NUnit (`FileLoaderServiceEnvelopeTests`, …) | `Tests/AGENTS.md` |

## Mental model: two parallel data shapes

`Core` converts the SDK model (`BH.SDK.Models.*`, managed, serialized) into runtime state
(`Core.Models.*`, flat `unmanaged` structs in `NativeCollections` inside `LevelState`). A random
value keeps its tag as a `*KeyState` and is resolved per frame by key, never frozen at load.
`LevelStateBuilder.cs` (read it first) is the SDK → `Groups.*` map; `LevelState.cs`'s
constructor/`Dispose` pairing is every group's template. The build is STEPPED (`BeginAddLevel`/
`StepAddLevel`, `AddLevel` = one step with `NoBudget`), one implementation for player and editor,
and a cancelled build is FINISHED before it is undone. Full text: `RUNTIME_MODEL.md`.

## Shapes: geometry and the two render paths

Each line is a trap; full text in `Docs/Architecture/SHAPE_GEOMETRY.md`.

- The 497 built-in shapes are GENERATED (SDK `ShapeCatalogService` + `Editor/Shapes/
  ShapePresetGenerator`); the parity oracle (`CurveStride`, 15% window) is coarse by measurement.
- Geometry is centred on its BOUNDING BOX, every point in `[-0.5, 0.5]`; centre of mass is a pivot
  preset (`alignment.equilateral3/5/7/9/11`, `alignment.rightTriangle`), not an offset.
- Geometry keyed by SHAPE (`ShapeId2MeshId`), appearance by TEXTURE; an unresolvable `ShapeId`
  draws NOTHING, never a quad. No game-defined textures; the id RANGE stays a format contract.
- `ShapeMeshUtils` flips winding to clockwise (`BuildFrontFacingIndices`) and adds UV/normal/tangent
  for consumers that cull; collision keeps the authored indices.
- `ShaderType` is authored, the verdict is derived: **`Auto` never changes how a level looks**
  (`ShapeShaderResolver`, unproven = transparent); stored in `ShapeInstancesGroup.Shaders`,
  `ResolveShader` updates only an existing entry; `AddInframe` takes the verdict as an argument.
- `RectObject.Active` gates rendering *and* collision. Never loop `[0, shapeCount)` over shapes -
  `Docs/Architecture/SHAPE_RENDERING.md`, "The opaque/transparent split".

## Conventions and traps

Full text of each in `Docs/Architecture/RUNTIME_MODEL.md`.

- **Groups own `NativeCollections`, always `Allocator.Persistent`, always disposed in `Dispose()`.**
- **`*KeyState` vs `*State`**: keyframed list per object vs one value per id; prefer a `State`.
- **`StateValuesExtensions.Get*(in RandomKey)` is the ONLY resolver**; equality goes through
  `StateValuesEquatable` (`EqualsColor4X4` compares corners element-by-element).
- **No `[StructLayout]`, no `ByteSize`** on state structs (a stale one broke every job, `BC0101`);
  `ThemeMatrix` is the one explicit-layout exemption.
- **A static field a job reads must be `readonly`** (`BC1040`, `BC1360`); `EffectGameStatic` is
  main-thread only (`BC1091`), job-reachable defaults go in `EffectDefaults`.
- **Effect/Audio `*State`s mirror `EffectGameStatic.UserProperties`/`AudioGameStatic.Properties`**;
  move the `Index_*` constant and the pushing job in lockstep. **`EffectShapeState` slots are
  GENERIC and shared** - reuse a free one before adding an `Index_*`, or `RandomTracks.Effect`
  reshuffles old levels.
- **Registries vs. Groups**: a Registry holds live engine objects; a Group holds the level's own
  data - *whose data it is* decides, not "managed". `ResourceId` (runtime) is not `TypedResourceId`
  (persisted) - never serialize it.

## Docs

- `Docs/Architecture/RUNTIME_MODEL.md` - `LevelState`, groups, state structs, the build, Burst traps.
- `Docs/Architecture/SHAPE_GEOMETRY.md` - shape geometry, the render mesh, the opaque verdict.
- `Docs/Architecture/RANDOMNESS.md` - how a random value resolves; `SHAPE_GENERATION.md` - the
  generator and its parity oracle.
- `Docs/Architecture/RESOURCES.md` before `Services/RegistryManager.cs` (the incremental API the
  editor's `LevelResourcesService` depends on); `Docs/Editor/PREFAB_MODE.md` ("`PrefabMaterializer`")
  before `Services/PrefabMaterializer.cs`.
