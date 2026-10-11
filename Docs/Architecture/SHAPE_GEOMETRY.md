# Shapes: geometry and the render-path verdict (the `Core` half)

Split out of `Assets/Code/Core/CLAUDE.md`, which keeps the summary and links here.

A `ShapeObject` is not a textured quad. Each of the 497 built-in shapes carries **real geometry**,
and the render path it takes is a per-object decision made once, at load. How the catalogue is
generated is `Assets/Plugins/BH.SDK/Docs/SHAPES.md` (the SDK half) and `SHAPE_GENERATION.md` (the
Unity half). What `GamePlayer` does with the opaque verdict (two entity pools, the partitioned index
space, the depth tie-break) is `SHAPE_RENDERING.md`, "The opaque/transparent split".

## Why geometry, and the rename

**The rename is project-wide and breaking by decision.** What used to be a `TextureObject` - a quad
with a shape painted into its texture - is a `ShapeObject` with real geometry; no migration, no
compatibility shim. The `ObjectType` value and every persisted key stayed put, so only names moved.
Identifiers that genuinely mean a `Texture2D`/atlas/image (`TextureResourceId`, `TextureRegistry`,
`AddTexture`, …) deliberately **keep** the Texture name.

The motive is measured, not aesthetic: on an Adreno 618 the 1000-shape stress scene spends 95-97% of
GPU time shading fragments at ~60-70x overdraw, and a shape covered only **29.4%** of its quad - the
rest was transparent padding thrown away by `clip()`, which also disables early-Z. Real geometry
removes the padding *and* the `clip()`, which is what makes an opaque path possible at all.

**`RectObject.Active` replaced `Visible`**, and it gates rendering *and* collision, inherited down the
hierarchy. The old flag gated rendering only, so an object hidden in the editor went on killing the
player.

Opaque and transparent shapes are separate entity archetypes sharing one partitioned index space,
which is why **nothing may loop `[0, shapeCount)` over shapes** - see `SHAPE_RENDERING.md`, "The
opaque/transparent split".

## The shapes are GENERATED, and the generator is not in `Core`

The 497 built-in shapes are generated from four axes: a form (Square, Circle, `RightTriangle`,
Triangle, then regular polygons 5-12 and 16), a sector, a thickness rung and an invert flag.

`BH.SDK.Services.Shapes.ShapeCatalogService` decides which shapes exist (form × sector × thickness ×
invert, minus seven degenerate combinations) and builds each one's geometry in pure C# - no Unity,
no boolean solver, testable on its own. `Core/Editor/Shapes/ShapePresetGenerator` is the Unity half:
it walks that catalogue once and writes the entry and its baked mesh side by side into
`ShapePresetLibraryScriptable`, then emits the `ShapeId` constants. Nothing in `Core` builds shape
geometry at edit time; `CompositeShapeUtils` and `ShapeComposerReference` survive only as what
`Core.Tests`' `ShapeCatalogPhysicsParityTests` rebuilds the same shapes through for a second
opinion.

**That oracle is coarse, by measurement rather than by assumption.** Its circle is an inscribed
polygon covering 96.0% of the true disc, which is constant across radii only at `CurveStride = 0.5`;
at the 0.06 the shapes were once hand-authored with, the same circle lands anywhere between 99% and
63% depending on radius alone, and below about 0.02 the composer returns no polygons at all. So the
stride is not the chord length its name suggests, smaller is not finer, and the parity test's 15%
window is what that coarseness costs - see its header before tightening it. A real structural error
(a ring built inside out, a sector cut on the wrong side of an axis, an inverted shape that is not
the complement of what it inverts) is 30% or worse. The per-comparison measurements are in
`SHAPE_GENERATION.md`.

## Geometry

- **One entry, two consumers.** `ShapePresetEntry` stores the shape **indexed** (`Vertices` +
  `Indices`). Rendering wants that form directly; collision wants contiguous triples, so
  `CompositeShapeGroup` expands it through `ShapeMeshUtils.ExpandTriangles` at load and the vendored
  collision package sees exactly the layout it always did.
- **Geometry is centred on its BOUNDING BOX, and every point is inside `[-0.5, 0.5]`.** This is the
  one thing that reversed. The old library centred each polygon on its CIRCUMCENTRE, which for an
  odd side count is not the centre of its bounding box - so 31 of 78 presets reached out to 0.577,
  the editor's collider overlay carried a 1.25 margin to compensate, and the object's rect was not
  what it drew. Fitting a form by its bounds instead costs nothing (each one still measures exactly
  1 across its longer axis) and makes the rect honest, which is what `PickObjectsJob`, every gizmo
  and every overlay already assumed.
- **A shape's centre of mass is a pivot preset, not an offset.** `VisualPivot` is gone: the offset
  it carried is now the pivot that rotates a shape about its CENTRE OF MASS - same numbers, opposite
  role - and lives in `BH.SDK.alignment` as `equilateral3/5/7/9/11` and `rightTriangle`
  (`alignment.equilateral3/5/7/9/11`, `alignment.rightTriangle`), offered on the Pivot field alone by
  `Services.GameEditor`'s `ShapePivotPresetFactory`. Only six forms need one; every even-sided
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
  substitute square would hide the bug behind plausible output.
- **`ShapeMeshUtils` (`Utils/ShapeMeshUtils.cs`) is the whole conversion surface** between the
  authored indexed geometry, the render mesh and the collision soup, and is pure/testable:
  `BuildIndexed` (soup → indexed, used by the baker), `ExpandTriangles` (indexed → soup),
  `CreateMesh`, `CountBackFacing` (how many triangles disagree with the authored winding - the
  source does not agree with itself, see `BuildIndexed`), `GetNormalization`, `SignedDoubleArea`.

## The texture preset tier is gone, and with it every game-defined texture

The built-in shapes used to exist twice - once as geometry, once as cells of a 2048 atlas - so the
second copy was deleted: `GameResources` carries no `_texturePresetsCount`/`_texturePresetsAtlas`/
`_splitCount`/`CalculateAtlasUV`/`GetTextureResourceId`, `TextureResourceId` declares none of its
former 78 named ids (`Square`, `Circle_T32`, …), `RegistryManager.RegisterGameDefined` registers
only `TextureResourceId.Null`, and no bake reads the atlas back off the GPU to measure per-cell
opacity. **The atlas and its `.psd` sources are untouched on disk** - and nothing references them:
`AlignmentPresetsView.uxml` held the final four references, as the icons of its shape-pivot
buttons, until that column started drawing real shapes instead.

Consequences worth knowing:

- every texture in `TextureRegistry` is either a level's own or the `Null` entry;
- `ResourceId2TextureOpaque` answers from `IsFormatOpaque` alone, so a shape is opaque only with no
  texture or an alpha-less one;
- a level authored against an old build keeps its game-defined `TextureResourceId` in the file,
  resolves to nothing and draws its shape untextured;
- `TextureSelectorView`'s Game-defined group hides itself while empty;
- the int RANGE stays a format contract (`IsGameDefined`, `MinGameDefinedValue`) - a future build
  may ship images again.

## The render mesh carries three channels and a winding the authored data does not

All of them are for consumers other than this game's own shader; `GamePlayer`'s particle geometry
(`ParticleMesh`, `Docs/Architecture/EFFECTS_PLAYBACK.md`) is the consumer that forced all four.

- **UV** is the shader's own formula materialized, `positionOS.xy + 0.5` - and since every built-in
  shape is inside `[-0.5, 0.5]`, it lands inside `[0, 1]` for all of them, which the 31
  circumcentre-fitted presets did not. `Unlit2D_*.shader` never reads it (it computes the same value
  in the vertex stage, so ECS rendering is unchanged); a mesh without it draws a particle sampling a
  single texel.
- **Triangles are flipped to clockwise** (`BuildFrontFacingIndices`, by measured sign per triangle,
  not blindly). Authored geometry is counter-clockwise and Unity's front face is clockwise, so every
  one of these meshes was back-face-first - invisible to this game only because **both shape
  materials set `_Cull Off`** (the shader's own default of `Back` is overridden in
  `ReleaseOpaque.mat`/`ReleaseTransparent.mat`). A plain `MeshRenderer` and a VFX mesh output both
  cull back faces and drew nothing at all. The flip lives in `ShapeMeshUtils` rather than in
  `BuildIndexed` because collision reads those same indices, and they are what a level file and
  every shape preset already store.
- **Normal `-Z` and tangent `(1,0,0,-1)`** - the face the flipped winding presents, matching Unity's
  own Quad. Nothing in this game reads either, which is why only `Core.Tests`'
  `ShapeMeshChannelTests` can notice them going missing.

## The render path: `ShaderType` is authored, the verdict is derived

`ShapeObject.ShaderType` (`Auto`/`Opaque`/`Transparent`, SDK) picks the path.
`ShapeShaderResolver.ResolveOpaque` turns it into one `bool`, once at load. Its contract is one
sentence - **`Auto` never changes how a level looks** - so anything unprovable resolves to
transparent, and geometry is not an input: the resolver reasons about alpha only. It goes opaque
only when every alpha it can *prove* resolves to 1:

- literal alpha, and both ends of a `RandomMinMax`;
- a `ThemeRef` slot checked against **every reachable theme** (a `ThemeKeyframe` can switch
  mid-level and the pool is fixed for the object's lifetime);
- an **empty** colour track (empty = defaults = alpha 1, not "unknown");
- a fully opaque texture.

Any non-empty **UV** track forces transparent, because `_BaseMap_ST` is overridden per instance and
can sample a neighbouring cell's padding. `Utils/ShapeShaderResolver.cs` is about 100 lines deciding
that one `bool`, and every branch is this contract; the default for anything it has not been taught
is deliberately transparent.

- **The verdict is stored, not recomputed.** `ShapeInstancesGroup.Shaders` (`ObjectId → bool`) holds
  it; `ResolveShader` is what an editor operation calls after touching colour/UV/texture/
  `ShaderType`, and it deliberately **updates only an existing entry** (a Prefab *template* object
  has no `LevelState` entry - only a placement's materialized copy does).
- **Inframe objects have no `ShapeObject` to resolve from**, so `AddInframe` takes the verdict as an
  argument (and the `ColliderId` beside it), defaulting to transparent - gizmos, selection outlines
  and marching ants all live on alpha. A caller passing `opaque: true` (the menu background) asserts
  what the resolver would otherwise have to prove: every alpha it draws with is 1. Nothing
  re-checks it.
- **Per-texture lookups all key off `TextureResourceId`**: `ResourceId2MaterialId` /
  `ResourceId2MaterialIdOpaque` (one batch material per render path, picked per object by
  `BuildInstancesJob.GetMaterialId`), `ResourceId2DefaultUV`, `ResourceId2TextureOpaque`. The last
  one answers "yes" for a user image only when its format carries no alpha channel at all - content
  is never scanned (that would be a CPU read of every user texture at load), so anything with an
  alpha channel is conservatively transparent and loses nothing but early-Z. How often that verdict
  is "yes" is decided upstream: `TextureDecoder` reads the FILE HEADER (33 bytes, no decode) and
  repacks an image whose container cannot be transparent into an alpha-less format, so an ordinary
  opaque PNG - which `LoadImage` always hands back as ARGB32 - reaches this map as opaque instead of
  paying for blending forever (`TEXTURE_LOADING.md`). Keeping opacity in `LevelState` rather than in
  `GameResources` is what makes the verdict computable from `LevelState` alone, which is all a
  `LevelEditorOperation` ever sees.
