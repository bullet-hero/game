# CLAUDE.md - Assets/Code/Core

This file is scoped to `Core` (asmdef), the engine-agnostic domain layer: level runtime state,
resource loading, and math/data helpers shared by `GamePlayer` and every `Services.*` assembly.
Depends only on `Shared` (no dependents below it in the layer stack besides `Shared` itself, and
the `BH.SDK` submodule for save-format models). `GamePlayer`, `GameEditor`, and all
`Services.*` assemblies depend on `Core` - nothing in `Core` may depend upward on them.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, etc.) - this file only adds folder-local context.

**This layer's documentation is per-subfolder.** The index below names every folder and the file that
describes it; each loads only when you touch a file in that folder.

## Folder index

| Folder | What is in it | Its own file |
|---|---|---|
| `(root)` | `GameResources` (ScriptableObject: fallback quad mesh, the **two** shape materials… | - |
| `Services/` | DI singletons doing IO, resource lifecycle, and prefab resolution (see "Central services"… | `Services/CLAUDE.md` |
| `Services/Pools/` | `BaseIdPool<TId>` (abstract `Get`/`Return`/`CreateNew`) backing the in-game editor's… | `Services/CLAUDE.md` |
| `Services/Loaders/` | `IResourceLoader` implementations, **two** of them (`FileResourceLoader` = local… | `Services/CLAUDE.md` |
| `Services/Registries/` | in-memory id ↔ engine-object lookup tables (see "Registries" below). | `Services/CLAUDE.md` |
| `Editor/` | the layer's own Unity Editor tooling, in its **own assembly** (`Core.Editor.asmdef`,… | `Editor/CLAUDE.md` |
| `Models/` | the runtime data model (see below). Root-level files (no subfolder): `EffectPropertyType`,… | `Models/CLAUDE.md` |
| `Models/Controls/` | the platform half of the control system: `PlatformKind`, `InputPlatformRules`,… | `Models/CLAUDE.md` |
| `Models/Groups/` | the `LevelState` sub-structs, one per data domain (see "Groups" below). Most are… | `Models/CLAUDE.md` |
| `Models/Instances/` | small per-object runtime-only structs cached alongside keyframe data (`RectInstance`'s… | `Models/CLAUDE.md` |
| `Models/KeyStates/` | the `*KeyState` structs: SDK keyframe + resolved-but-still-tagged value, laid out by the… | `Models/CLAUDE.md` |
| `Models/States/` | non-keyframed value structs: `FloatState`/`IntState`/`Vector2-4State` (single-frame version… | `Models/CLAUDE.md` |
| `Models/States/Effects/` | the 7 `EffectXxxState` structs (`EffectConfigState`, `EffectCoreState`,… | `Models/CLAUDE.md` |
| `Models/States/Audio/` | one struct per FMOD-less Unity `AudioMixerGroup` effect type (`AudioLowpassState`,… | `Models/CLAUDE.md` |
| `Models/States/PostProcessing/` | one `<Effect>State` per URP volume effect (Bloom, ChromaticAberration, Vignette,… | `Models/CLAUDE.md` |
| `Models/Interfaces/` | the `unmanaged`-constraint interfaces every `*KeyState`/`*State` implements (`IFloatState`,… | `Models/CLAUDE.md` |
| `Models/Primitives/` | `ResourceId` (runtime-only load-session id, `0` = null/undefined, not persisted - distinct… | `Models/CLAUDE.md` |
| `Models/Components/` | `IComponentData` ECS value components for `Entities.Graphics`… | `Models/CLAUDE.md` |
| `Models/Scriptables/` | author-configured `ScriptableObject` presets consumed by `GameResources`:… | `Models/CLAUDE.md` |
| `Utils/` | static math/helper classes: `EffectGameStatic`/`AudioGameStatic` (shader-property/… | `Utils/CLAUDE.md` |
| `Extensions/` | static extension methods operating across the two data shapes (see "Mental model" above):… | `Extensions/CLAUDE.md` |
| `Tests/` | `Core.Tests.asmdef`, EditMode/NUnit (`FileLoaderServiceEnvelopeTests`,… | `Tests/CLAUDE.md` |

## Mental model: two parallel data shapes

Almost everything in `Core` exists to convert between two shapes of the same data:

1. **SDK model** (`BH.SDK.Models.*`, from the `BH.SDK` submodule) - the serialized,
   managed-class, human-editable level format (`Level`, `RectObject`/`ShapeObject`/`EffectObject`/
   `TextObject`, `LevelTrack`, keyframe/value types like `FloatKey`, `Vector2Value`, `FloatMinMax`).
   Values can be constants, `RandomMinMax[Step]`, or `RandomCircle` (see `IFloat`/`IInt`/`IVector2`
   etc. in the SDK). `LevelStateValuesExtensions` converts them into runtime structs and **preserves
   the tag** - it does not resolve anything; the parallel `UnityEngine.Random`-based resolvers that
   used to live there are gone (see "Determinism" below).
2. **Runtime state** (`Core.Models.*`) - flat, `unmanaged`, DOTS/Burst-friendly structs held in
   `NativeCollections` inside `LevelState`. Values keep their "random" tag alive as a `*KeyState`
   (`FloatKeyState`, `Float2KeyState`, ...) so `GamePlayer`'s per-frame jobs resolve them by key
   (`StateValuesExtensions.GetFloat/GetFloat2/...(in RandomKey)`) instead of freezing one roll at
   load - this is why `Core`'s conversion constructors (`FloatKeyState(FloatKey, framerate)`,
   `Float2KeyState(...)`, ...) exist per-field, not as one generic mapper.

`LevelStateBuilder` (`Assets/Code/Core/LevelStateBuilder.cs`) is the single place that walks a
freshly-loaded SDK `Level` and populates a `LevelState` with all of the above - read it first when
touching level load/save or the runtime data model, it's the map of which SDK type feeds which
`Core.Models.Groups.*` field.

**The build is STEPPED, and `AddLevel` is one call of the stepped form with the budget switched
off.** `BeginAddLevel` does the prologue (settings, the four event groups, the level's own themes,
shapes and effects) and hands back a `LevelBuildJob`; `StepAddLevel(job, ref state, budgetMs)` adds
objects until the budget runs out and returns false on the call that also rebuilds the interval
tree and adds the audio and composite shapes. With `NoBudget` the sweep runs to the end on the first
step, so `AddLevel` executes exactly the statements it always did - which is what makes having a
stepped form safe: there is only ONE implementation, and the editor's rebuild path and a player's
load both run it. `Services.Root`'s `PlayerService.BuildLevelAsync` is the frame-by-frame driver,
and it lives there rather than here because `ref LevelState` cannot cross an `await`. `Building` is
therefore cancellable and reports a fraction; **a cancelled build is FINISHED before it is undone**,
since half a level in `LevelState` is not a state `RemoveLevel` can walk.

## Shapes: geometry and the two render paths

**The rename is project-wide and breaking by decision.** What used to be a `TextureObject` - a quad
with a shape painted into its texture - is a `ShapeObject` with real geometry; no migration, no
compatibility shim. The `ObjectType` value and every persisted key stayed put, so only names moved.
Identifiers that genuinely mean a `Texture2D`/atlas/image (`TextureResourceId`, `TextureRegistry`,
`AddTexture`, …) deliberately **keep** the Texture name.

The motive is measured, not aesthetic: on an Adreno 618 the 1000-shape stress scene spends 95-97% of
GPU time shading fragments at ~60-70x overdraw, and a shape covered only **29.4%** of its quad - the
rest was transparent padding thrown away by `clip()`, which also disables early-Z. Real geometry
removes the padding *and* the `clip()`, which is what makes an opaque path possible at all.

The 497 built-in shapes are GENERATED from four axes: a form (Square, Circle, `RightTriangle`,
Triangle, then regular polygons 5-12 and 16), a sector, a thickness rung and an invert flag.
Geometry is centred on its BOUNDING BOX; a shape's centre of mass is offered as a pivot preset
instead - `alignment.equilateral3/5/7/9/11` and `alignment.rightTriangle`, on the Pivot field alone.

`ShapeObject.ShaderType` (`Auto`/`Opaque`/`Transparent`, SDK) picks the path. `Auto` resolves once at
load under a hard contract - **it never changes how a level looks**, so anything unprovable resolves
to transparent. Geometry is not an input: the resolver reasons about alpha only.

**`RectObject.Active` replaced `Visible`**, and it gates rendering *and* collision, inherited down the
hierarchy. The old flag gated rendering only, so an object hidden in the editor went on killing the
player.

Opaque and transparent shapes are separate entity archetypes sharing one partitioned index space,
which is why **nothing may loop `[0, shapeCount)` over shapes any more** - see `GamePlayer`'s
CLAUDE.md, "The opaque/transparent split".

A `ShapeObject` is no longer a textured quad. Each of the 497 built-in shapes carries **real
geometry**, and the render path it takes is a per-object decision made once, at load.

- **The shapes are GENERATED, and the generator is not here.**
  `BH.SDK.Services.Shapes.ShapeCatalogService` decides which shapes exist (form × sector × thickness
  × invert, minus seven degenerate combinations) and builds each one's geometry in pure C# - no
  Unity, no boolean solver, testable on its own. `Core/Editor/Shapes/ShapePresetGenerator` is the
  Unity half: it walks that catalogue once and writes the entry and its baked mesh side by side into
  `ShapePresetLibraryScriptable`, then emits the `ShapeId` constants. Nothing in `Core` builds shape
  geometry at edit time any more; `CompositeShapeUtils` and `ShapeComposerReference` survive only as
  what `Core.Tests`' `ShapeCatalogPhysicsParityTests` rebuilds the same shapes through for a second
  opinion - and that oracle is **coarse, by measurement rather than by assumption**. Its circle is an
  inscribed polygon covering 96.0% of the true disc, which is constant across radii only at
  `CurveStride = 0.5`; at the 0.06 the shapes were once hand-authored with, the same circle lands
  anywhere between 99% and 63% depending on radius alone, and below about 0.02 the composer returns
  no polygons at all. So the stride is not the chord length its name suggests, smaller is not finer,
  and the parity test's 15% window is what that coarseness costs - see its header before tightening
  it. A real structural error (a ring built inside out, a sector cut on the wrong side of an axis,
  an inverted shape that is not the complement of what it inverts) is 30% or worse.
- **One entry, two consumers.** `ShapePresetEntry` stores the shape **indexed** (`Vertices` +
  `Indices`). Rendering wants that form directly; collision wants contiguous triples, so
  `CompositeShapeGroup` expands it through `ShapeMeshUtils.ExpandTriangles` at load and the vendored
  collision package sees exactly the layout it always did.
- **Geometry is centred on its BOUNDING BOX, and every point is inside `[-0.5, 0.5]`.** This is the
  one thing that reversed. The old library centred each polygon on its CIRCUMCENTRE, which for an
  odd side count is not the centre of its bounding box - so 31 of 78 presets reached out to 0.577,
  the editor's collider overlay carried a 1.25 margin to compensate, and the object's rect was not
  what it drew. Fitting a form by its bounds instead costs nothing (each one still measures exactly
  1 across its longer axis) and makes the rect honest, which is what `PickObjectsJob`, every
  gizmo and every overlay already assumed. `VisualPivot` is gone: the offset it carried is now the
  pivot that rotates a shape about its CENTRE OF MASS - same numbers, opposite role - and lives in
  `BH.SDK.alignment` as `equilateral3/5/7/9/11` and `rightTriangle`, offered on the Pivot field
  by `Services.GameEditor`'s `ShapePivotPresetFactory`. Only six forms need one; every even-sided
  polygon and the circle balance on their box centre exactly.
- **A form's offset is shared by every shape built from it.** A slice, a ring or an inversion of a
  hexagon lives in the hexagon's frame, not its own - which is what makes switching an object from
  `Hexagon` to `Hexagon_S4` truncate the shape where it stands instead of moving and rescaling it,
  and what keeps a ring concentric with the disc it belongs to.
- **Geometry is keyed by SHAPE, appearance by TEXTURE.** `ShapeInstancesGroup.ShapeId2MeshId` holds
  the mesh per `ShapeId` (built-ins from the generated library, level shapes built at load by
  `ShapeMeshRegistry.RegisterUserDefined`); the `ResourceId2*` maps stay keyed by texture. The mesh
  used to be implied by the texture, which is what made "a triangle painted with my own PNG"
  inexpressible. An unresolvable `ShapeId` draws NOTHING rather than falling back to a quad - a
  substitute square would hide the bug behind plausible output. `ShapeMeshUtils` is the whole conversion surface and is pure/testable:
  `BuildIndexed` (soup → indexed, used by the baker), `ExpandTriangles` (indexed → soup),
  `CreateMesh`, `CountBackFacing` (how many triangles disagree with the authored winding - the
  source does not agree with itself, see `BuildIndexed`), `GetNormalization`, `SignedDoubleArea`.
- **The texture preset tier is gone, and with it every game-defined texture.** The built-in shapes
  used to exist twice - once as geometry, once as cells of a 2048 atlas - so the second copy was
  deleted: `GameResources` no longer carries `_texturePresetsCount`/`_texturePresetsAtlas`/
  `_splitCount`/`CalculateAtlasUV`/`GetTextureResourceId`, `TextureResourceId` no longer declares its
  78 named ids (`Square`, `Circle_T32`, …), `RegistryManager.RegisterGameDefined` registers only
  `TextureResourceId.Null`, and no bake reads the atlas back off the GPU to measure per-cell
  opacity any more. **The atlas and its `.psd` sources are untouched on disk** - and nothing
  references them at last: `AlignmentPresetsView.uxml` held the final four references, as the icons
  of its shape-pivot buttons, until that column started drawing real shapes instead.
  Consequences worth knowing: every texture in `TextureRegistry` is now either a level's own or the
  `Null` entry; `ResourceId2TextureOpaque` answers from `IsFormatOpaque` alone, so a shape is opaque
  only with no texture or an alpha-less one; a level authored against an old build keeps its
  game-defined `TextureResourceId` in the file, resolves to nothing and draws its shape untextured;
  and `TextureSelectorView`'s Game-defined group hides itself while empty. The int RANGE stays a
  format contract (`IsGameDefined`, `MinGameDefinedValue`) - a future build may ship images again.
- **The render mesh carries three channels and a winding the authored data does not**, all of them
  for consumers other than this game's own shader:
  - **UV** is the shader's own formula materialized, `positionOS.xy + 0.5` - and now that every
    built-in shape is inside `[-0.5, 0.5]`, it lands inside `[0, 1]` for all of them, which the 31
    circumcentre-fitted presets did not. `Unlit2D_*.shader` never reads it
    (it computes the same value in the vertex stage, so ECS rendering is unchanged); a mesh without
    it draws a particle sampling a single texel.
  - **Triangles are flipped to clockwise** (`BuildFrontFacingIndices`, by measured sign per
    triangle, not blindly). Authored geometry is counter-clockwise and Unity's front face is
    clockwise, so every one of these meshes was back-face-first - invisible to this game only
    because **both shape materials set `_Cull Off`** (the shader's own default of `Back` is
    overridden in `ReleaseOpaque.mat`/`ReleaseTransparent.mat`). A plain `MeshRenderer` and a VFX
    mesh output both cull back faces and drew nothing at all. The flip lives here rather than in
    `BuildIndexed` because collision reads those same indices, and they are what a level file and
    every shape preset already store.
  - **Normal `-Z` and tangent `(1,0,0,-1)`** - the face the flipped winding presents, matching
    Unity's own Quad. Nothing in this game reads either, which is why only `Core.Tests`'
    `ShapeMeshChannelTests` can notice them going missing.

  See `GamePlayer`'s "Particle geometry" for the consumer that forced all four.
- **`ShaderType` (SDK) is authored, the verdict is derived.** `Auto`/`Opaque`/`Transparent` on the
  object; `ShapeShaderResolver.ResolveOpaque` turns it into one `bool`. Its contract is one
  sentence - **`Auto` never changes how a level looks** - so it goes opaque only when every alpha
  it can *prove* resolves to 1: literal alpha, both ends of a `RandomMinMax`, a `ThemeRef` slot
  checked against **every reachable theme** (a `ThemeKeyframe` can switch mid-level and the pool is
  fixed for the object's lifetime), an **empty** colour track (empty = defaults = alpha 1, not
  "unknown"), and a fully opaque texture. Any non-empty **UV** track forces transparent, because
  `_BaseMap_ST` is overridden per instance and can sample a neighbouring cell's padding.
- **The verdict is stored, not recomputed.** `ShapeInstancesGroup.Shaders`
  (`ObjectId → bool`) holds it; `ResolveShader` is what an editor operation calls after touching
  colour/UV/texture/`ShaderType`, and it deliberately **updates only an existing entry** (a Prefab
  *template* object has no `LevelState` entry - only a placement's materialized copy does).
  Inframe objects have no `ShapeObject` to resolve from, so `AddInframe` takes the verdict as an
  argument (and the `ColliderId` beside it), defaulting to transparent - gizmos, selection outlines and marching ants all live on
  alpha. A caller passing `opaque: true` (the menu background) asserts what the resolver would
  otherwise have to prove: every alpha it draws with is 1. Nothing re-checks it.
- **Per-texture lookups all key off `TextureResourceId`**: `ResourceId2MaterialId` /
  `ResourceId2MaterialIdOpaque` (one batch material per render path, picked per object by
  `BuildInstancesJob.GetMaterialId`),
  `ResourceId2DefaultUV`, `ResourceId2TextureOpaque`. The last one answers "yes" for a user image
  only when its format carries no alpha channel at all - content is still never scanned (that would
  be a CPU read of every user texture at load), so anything with an alpha channel is conservatively
  transparent and loses nothing but early-Z. **What changed is how often that verdict is "yes"**:
  `TextureDecoder` reads the FILE HEADER (33 bytes, no decode) and repacks an image whose container
  cannot be transparent into an alpha-less format, so an ordinary opaque PNG - which `LoadImage`
  always hands back as ARGB32 - now reaches this map as opaque instead of paying for blending
  forever. Keeping opacity here rather than in `GameResources` is what makes the verdict computable
  from `LevelState` alone, which is all a `LevelEditorOperation` ever sees.

`GamePlayer` owns what happens with the verdict (two entity pools, the partitioned index space, the
depth tie-break) - see its CLAUDE.md.

## Conventions specific to this folder

- **Groups own `NativeCollections`, always `Allocator.Persistent`, always disposed in `Dispose()`** -
  see "Groups pattern" above. Never allocate a group's collections with `Allocator.Temp`/`TempJob`;
  they outlive single frames/jobs.
- **`*KeyState` vs `*State`**: a `KeyState` carries `frame`/`time`/`ease` (`IKeyframeState`) and lives
  in a `NativeListedHashMap` (one *list* per object, for animated fields); a plain `State` has no
  frame/time and lives in a `NativeHashMap` (one *value* per object/id, for non-animated config like
  `EffectCoreState` or `ScreenLimitState`). Don't reach for a `KeyState` where a `State` will do.
- **`StateValuesExtensions.Get*(in RandomKey)` is the ONLY resolver.** There is no second way to
  turn a tagged value into a number - see "Determinism" below for the key and where it comes from.
  `StateValuesEquatable` provides matching `EqualsXxx`/`GetHashCodeXxx<T>` - use these instead of
  hand-rolling equality for any `*State` used as a dictionary key or dirty-check.
  `EqualsColor4X4`/`GetHashCodeColor4X4` compare all four corners element-by-element - an 8-corner
  gradient rect that's visually identical but stored with two different valid `ColorType`
  encodings per corner (e.g. `Value` vs. a degenerate `RandomMinMax` with equal min/max) is
  correctly treated as unequal.
- **`*KeyState`/`*State` structs carry no `[StructLayout]` and no `ByteSize`** - the compiler lays
  them out. It used to be the norm here (`Size = ByteSize` plus a hand-maintained byte-accounting
  comment on every field), and the reason it isn't any more is that the constant is a second source
  of truth nothing checks: `ThemeKeyState` kept `ByteSize = 16` after `ThemeId` became a `Guid`,
  which C# ignores silently (an explicit size *below* the natural one is dropped) and Burst does not -
  it computed 25, the CLR reported 28, and every job in the project failed to compile with
  `BC0101`. Don't reintroduce either half; they are one thing, not two.
- **One struct is exempt, and only because something maps it at hardcoded offsets.** `ThemeMatrix`
  is `LayoutKind.Explicit` with real `[FieldOffset]`s, so its own size is load-bearing. An explicit
  layout anywhere is a claim that some *other* type depends on these exact bytes; if that isn't
  true, it doesn't belong. That is what emptied this list: `CurveState`/`GradientState` were removed
  outright rather than shrunk (the only thing depending on their bytes was `EffectProperties`, and a
  curve had no business being in a per-frame buffer), and `CurveKeyState`/`GradientColorKeyState`/
  `GradientAlphaKeyState` went with them - their whole reason for a hand-packed layout was being
  slotted four at a time at fixed offsets inside those two containers.
- **`ResourceId` (runtime, `Core.Models.Primitives`) is not the SDK's `TypedResourceId`
  (persisted).** `ResourceId` is a load-session-scoped cheap lookup key minted by `ResourceRegistry`,
  reset every app run; never serialize it or compare it across sessions. The `TextureResourceId`/
  `FontResourceId`/`AudioResourceId` (SDK, persisted) are what levels actually reference -
  `RegistryManager`'s `_textureId2Id`/`_fontId2Id`/`_audioId2Id` maps are the bridge between the two.
- **Effect/Audio `*State` structs mirror an external index table 1:1** - `EffectGameStatic.UserProperties`
  (VFX Graph exposed properties) and `AudioGameStatic.Properties` (`AudioMixerGroup` exposed
  parameters) are the ground truth for field order/naming in `Models/States/Effects/*` and
  `Models/States/Audio/*` respectively; if you add/reorder a field in one, the matching `Index_*`
  constant and `GamePlayer` job that pushes it to the mixer/VFX graph must move in lockstep.
- **`EffectShapeState` is a bag of GENERIC slots, deliberately shared between shape variants** -
  `value1`/`value2`/`arc`/`height`/`vector1`/`vector2` are relabelled per `EffectShapeType` (Circle's
  Radius, Cone's Top Radius and Torus's Radius Minor are one slot), and `height` carries a Cone's
  `Height` and a Circle's `Aspect` alike. So a new shape field costs **no** new `Index_*` while a
  free slot exists - which matters, because `RandomTracks.Effect` is computed from
  `EffectGameStatic.Index_*` and inserting one reshuffles the random draws of effect fields in every
  level authored before the change. What a shared slot does demand: its variants' SDK defaults must
  agree (the override mask compares one float against one default), the exposed VFX property gets a
  shape-neutral name (`ShapeArc`, `ShapeHeight`), and every branch of `EffectMath.GetEffectShape`
  writes it - a branch that forgets inherits whatever the previous shape left there.
- **Registries vs. Groups**: a Registry maps an id to a *live engine object/handle* (`Texture`,
  `AudioClip`, `BatchMaterialID`) loaded from outside the level model and rebuilt on load; a Group
  holds the level's own data. Don't put engine object references inside a Group's
  `NativeCollections` (those must stay `unmanaged`/Burst-compatible) - route through the appropriate
  Registry instead. **"Managed" is not the dividing line**: a group whose data no job reads may be
  managed (`TextsGroup`, `CurvesGroup`, which do hold `AnimationCurve`/`Gradient`). The line is
  *whose data it is* - if it belongs to the level, it belongs in `LevelState`.

## Files that punch above their size (read before extending)

- `LevelStateBuilder.cs` - the SDK `Level` → `LevelState` conversion map; read this first for "which
  SDK type feeds which `Core.Models.Groups.*` field", and to add support for a new object/data type.
- `LevelState.cs` - the root runtime struct; short, but its constructor/`Dispose` pairing is the
  template every Group and every future group addition must match exactly.
- `Extensions/StateValuesExtensions.cs` - the key-addressed resolver for every tagged value
  type (`Value`/`RandomMinMax[Step]`/`RandomCircle`); the one file that defines what "resolving a
  keyframe" actually means at runtime.
- `Extensions/StateValuesEquatable.cs` - generic `Equals`/`GetHashCode` for every tagged `*State`
  type; needed anywhere a `*State` is dirty-checked or used as a key (undo/redo diffing, inspector
  change detection).
- `Utils/ShapeShaderResolver.cs` - 100 lines deciding one `bool`, and every one of its branches is
  the "Auto never changes how a level looks" contract, stated under "`ShaderType` (SDK) is authored"
  above; read that before adding a case, since the default for anything it hasn't been taught is
  deliberately transparent.
- `Utils/ShapeMeshUtils.cs` - the only converter between the authored indexed geometry, the render
  mesh, and the collision soup; the winding flip in here is what keeps every shape visible to a
  consumer that culls back faces (a plain `MeshRenderer`, a VFX mesh output).
- `Services/RegistryManager.cs` - resource lifecycle for every registry plus the incremental
  single-resource add/remove API the in-game editor's `LevelResourcesService` depends on; read
  `Docs/Architecture/RESOURCES.md` before touching level-open/close resource flow.
- `Services/PrefabMaterializer.cs` - the edit-time prefab placement/sync engine (materialize, destroy,
  recursive resync, cycle check); read `Docs/Editor/PREFAB_MODE.md` ("`PrefabMaterializer`") before extending.
- `Utils/EffectGameStatic.cs` / `Utils/AudioGameStatic.cs` - the shader-property-ID / mixer-parameter
  index tables that `Models/States/Effects/*` and `Models/States/Audio/*` must stay in lockstep with.
  **`EffectGameStatic` is main-thread only, and `Utils/EffectDefaults.cs` exists because of it**:
  reading one static field runs the whole declaring type's static constructor, and Burst executes
  that constructor at compile time - so the `Shader.PropertyToID` table failed EVERY job in
  `GamePlayer` with `BC1091`, naming a member the job never touched (`EffectMath` reads the value
  defaults from inside `BuildInstancesJob`). The `Index_*` constants stay put: a `const` is a
  literal and triggers no constructor. Nothing job-reachable may be added to `EffectGameStatic`,
  and nothing needing an engine handle may be added to `EffectDefaults`.
- **A static field a job reads must be `readonly`** - Burst refuses a mutable one outright
  (`BC1040`), and a `cctor` holding both kinds reports as mixing managed and unmanaged code
  (`BC1360`) while naming a line that looks innocent. `EffectState.Default` read three
  `*State.Default`s that had lost the keyword (`EffectConfigState`, `EffectCoreState`,
  `EffectForcesState`); every `Default` here is a constant in practice, so the keyword costs
  nothing and is what keeps it usable from a job.
- `Extensions/EffectStateValuesExtensions.cs` / `Extensions/PostProcessingStateValuesExtensions.cs` -
  the reverse (`*State` → SDK) converters the in-game editor's Effect/PostProcessing inspectors read
  from; mirror-image of `LevelStateValuesExtensions`, same "keep every field in lockstep" caveat.

## Folders with no file of their own

These have no subfolder `CLAUDE.md`, so their description stays here in full.

- **(root)** - `GameResources` (ScriptableObject: fallback quad mesh, the **two** shape materials
  (`ShapeMaterialOpaque`/`ShapeMaterialTransparent`), VFX/audio/text prefabs, `ShapePresets` (the
  generated `ShapePresetLibraryScriptable`, geometry and baked meshes in ONE asset), per-category
  preset arrays - **no texture presets and no atlas any more**, see "The texture preset tier is
  gone" below),
  `ResourceSettings` (ScriptableObject: every
  `NativeCollection` capacity used to construct `LevelState`/registries/pools - read this before
  changing any group's initial capacity), `LevelState` (the root runtime struct, see below),
  `LevelStateBuilder` (SDK `Level` → `LevelState` conversion, see above).
