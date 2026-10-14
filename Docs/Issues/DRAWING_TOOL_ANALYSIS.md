# A drawing tool in the level editor - feasibility analysis

> **Status:** feasibility, answered yes; NOT built. No code exists. What is missing is named at the
> top.
>
> **Since 2026-10-12** `ResourceRules.MaxCompositeShapes` is 1024, not the 256 this analysis was
> written against: nothing in code caps the count, the cost is memory and load time. The numbers
> below are kept as they were measured; scale the shape budget and the worst-case draw commands by 4.

Question asked: can the editor get a freehand **drawing** tool of the kind GD's mod editors have -
draw with a pen, get real geometry - given that a `CompositeShape` here is capped at 128 triangles
and cannot be as large as one of those meshes, so a drawing has to be **chunked** across several
shapes, and given that this project is measured to be fragment-bound on mobile.

Answer in one line: **yes, and chunking is the cheap half - the render path was already rebuilt for
exactly this kind of content, the transform algebra reproduces a chunked drawing exactly, and
collision gets FASTER rather than slower. What is actually missing is a triangulator, a per-drawing
operation, and an honest answer to per-vertex colour, which this format does not have.**

The rest of this file is the numbers, the exact mapping, and the three tiers the work splits into.

---

## 1. What the format already gives

Everything a drawing needs as *data* exists and shipped:

| Piece | Where | Limit |
|---|---|---|
| Arbitrary triangle geometry, indexed | `BH.SDK.Models.Data.CompositeShape` | ≤ **128** triangles (`ValueRules.MaxShapeTriangles`), ≤ **384** vertices, every point clamped to `[-0.5, 0.5]` |
| Per-level shape table | `LevelResources.CompositeShapes` | ≤ **256** entries (`ResourceRules.MaxCompositeShapes`) |
| A mesh built from one at load | `Core`'s `ShapeMeshRegistry.RegisterUserDefined` | one `Mesh` + one `EntitiesGraphicsSystem.RegisterMesh` per id |
| An object drawing one | `ShapeObject.ShapeId` / `.ColliderId`, independent | ≤ **262 144** objects per level (`LevelRules.MaxObjects`) |
| A point-and-edge authoring model with derived triangles | `Services.Shared`'s `ShapeMeshGraph` + `Services.GameEditor`'s `ShapeEditorView` | local undo, 64 steps |
| Procedural geometry that is *not* a preset | SDK's `ShapeSynthUtils` | sanitized to the caps by construction |
| A real 2D boolean/decomposition engine, **at runtime** | `Unity.U2D.Physics.PhysicsComposer` via `Core`'s `CompositeShapeUtils` | `com.unity.modules.physicscore2d`, no platform restriction |

So the ceiling on *unique authored geometry in one level* is **256 × 128 = 32 768 triangles**. That
is the single binding number in this whole analysis, and it is not the triangle cap the question
worried about.

For scale: a traced logo or a hand-drawn glyph is 200-800 triangles (2-7 chunks). A detailed
illustration at 8k triangles is 64 chunks - a quarter of the level's entire shape budget, from one
drawing.

## 2. Chunking is exact, not an approximation

The worry in the question is that splitting a drawing across objects distorts it. It does not, and
the reason is `RectTransform2D.Apply`:

```
rotation += parent.rotation;
scale    *= parent.scale;
size     += parent.size * (anchorMax - anchorMin);
position  = rot(parent, position * parent.scale) + anchorLocal + parentCentre;
```

The mapping, per chunk:

1. Partition the drawing's triangles → chunk of ≤ 128.
2. Chunk bounding box → the object's `position` (box centre) and `size` (box extents).
3. Chunk triangles normalized into `[-0.5, 0.5]` against that same box → the `CompositeShape`.
4. Every chunk `anchorMin == anchorMax == 0.5`, `rotation = 0`, parented to **one** empty
   `RectObject` that is the drawing.

Because the shape is normalized against the *chunk's own* box and the object's rect restores exactly
that box, the composition is the identity - per-chunk aspect ratios differ and none of it distorts.
Moving, rotating or uniformly scaling the parent is then an exact similarity transform of the whole
drawing: child positions rotate and scale with it, child rotations add, child sizes scale.

Two edges of that, both worth stating rather than discovering later:

- **A non-uniform parent scale composed with a parent rotation is not a matrix here.** Child scale is
  applied in the child's own frame, so `parent.scale = (2, 1)` on a rotated drawing shears wrong.
  Non-uniform scale at rotation 0 is exact; rotation with uniform scale is exact. This is the model's
  existing behaviour for every object, not something chunking introduces - but a drawing is the first
  content where a user will reach for both at once.
- **Anchors must be a point, not a range.** `anchorMin != anchorMax` adds the parent's size into the
  child's, which stretches chunks against each other the moment the parent is resized.

**Texture continuity survives chunking, for free.** UV comes from `positionOS.xy + 0.5` and every
object carries its own `_BaseMap_ST` (`ShapeObject.UVs` → `URPMaterialPropertyBaseMapUV`). A chunk's
tiling/offset set to its sub-rect of the whole drawing reassembles one image across every chunk,
because the chunk's local space maps linearly onto its box. So an image-filled drawing is ordinary
authored data.

## 3. What chunking costs

Six axes, in the order they matter on the platform this project actually worries about.

**Draw commands - the one real cost, and it is bounded at 256.** Entities Graphics batches by
mesh: instances sharing a `ShapeId` merge into one draw command, and a chunk's geometry is unique by
definition, so **every chunk is its own draw command**. The `MaxCompositeShapes` cap is therefore
also a hard cap on how many extra draw commands all the drawings in a level can add - 256, worst
case, for a level that spends its entire shape budget on drawings. That is the number to measure
first (§7); it is the only place a drawing tool can hurt a phone.

Two consequences for the design: chunks should be packed **to the triangle cap**, not to a
convenient spatial grid - a partition that averages 40 triangles a chunk costs three times the draw
commands for the same picture; and the tool should report the budget it consumed, since 256 is
shared with every other level-authored shape.

**Fragment shading - a non-issue, and this is the interesting result.** The measured profile that
motivated the whole shape rework is the 1000-shape stress scene: 95-97% of GPU time in fragment
shading at 60-70× overdraw on an Adreno 618. A drawing has the opposite character - a static,
essentially non-overlapping tiling of a region, overdraw ≈ 1-2×. And an untextured drawing whose
colours are all alpha = 1 resolves `ShaderType.Auto` → **Opaque** (`ShapeInstancesGroup
.ResolveOpaque`; the "no image" texture entry counts as opaque), so it takes the early-Z path and
does not carry `DepthSorted_Tag`. A full-screen drawing costs roughly one screen of fragments.

This is also the answer to "why not just rasterize the drawing to a PNG and draw one quad" - one
object, one draw call, and it lands on the exact path the shape rework was measured out of: a
transparent full-screen quad, 29.4% average coverage, `clip()`, no early-Z. For anything with holes
in it, the mesh path wins on the metric that dominates here even at 256 draw commands. Rasterizing
stays the right answer for a dense, rectangular, fully-covered picture - which is what
`gen_texture_objects` and an ordinary textured `ShapeObject` already are.

**Vertices - negligible.** Vertex weight is measured at 191 ALU per vertex, which is why welding is
done at bake time. Worst case here is 256 chunks × ~80-200 welded vertices ≈ 20-50k vertices per
frame, i.e. 1.2-3 M vertices/s at 60 fps. Nothing on any target platform notices that.

**Collision - chunking makes it faster, not slower.** `CollisionCircleShapeJob` rejects on
`ColliderId.IsEnabled()` first (a decorative drawing costs one branch per object per frame), then on
an **AABB overlap**, and only then loops triangles. One giant collider would run its whole triangle
loop whenever the avatar touched its bounding box; chunk AABBs are tight, so at most one or two
chunks ever reach the triangle loop. A drawing used as a hazard is genuinely cheaper chunked.

**Per-frame simulation - the honest structural cost.** There is no static-object concept in this
engine: every object goes through `BuildInstancesJob`/parenting/`RenderShapeInstancesChunkJob` every
frame whether or not anything about it changed. 256 chunks is ~5% of the ~5k live-object budget the
project targets on mobile. Acceptable, but it is the cost that does not go away with cleverness, and
it is the argument for keeping chunk counts low rather than merely bounded.

**Load - trivial.** 256 `Mesh` allocations plus `RegisterMesh`, once per level load.

## 4. What is actually missing

Four things, and only the first is real engineering.

**There is no triangulator anywhere in the project.** `ShapeMeshGraph` derives triangles by finding
**3-cycles** among authored edges - draw a 40-point closed outline and it fills with nothing.
`ShapeGeometryUtils` sanitizes, welds, winds and caps, but never triangulates. `ShapeSynthUtils`
builds fans from trigonometry. So "outline → triangles" has to be written. Two homes, and they are
not equivalent:

- **`Core`, on `PhysicsComposer`** - already proven, already used by `ShapePresetGenerator` and the
  parity tests, handles self-intersecting freehand strokes for free through boolean OR, and
  `CreatePolygonGeometry` hands back convex pieces that `CompositeShapeUtils.ConvertToShapeStates`
  already fans into triangles. Cost: it is a `UnityEngine` dependency, so the SDK cannot have it, and
  a drawing then cannot be reproduced by tooling or a server.
- **The SDK, as a pure ear-clipping/monotone triangulator** - portable, testable in `BH.SDK.Tests`,
  usable by the future server DLL, and consistent with how every other geometry decision here was
  made. `PhysicsComposer` then keeps the role `ShapeCatalogPhysicsParityTests` already gives it: the
  independent second opinion the pure implementation is checked against.

The second is the better answer for the same reason the shape catalog is generated rather than
authored - but the first is what makes a prototype possible in an afternoon.

**Stroke tessellation is a second, separate piece.** A pen stroke is a polyline plus a width:
offset the path by half the width, join and cap, get an outline polygon, triangulate it. Cost is
roughly **2 triangles per stroke point**, so a stroke sampled at pointer resolution blows the 128
cap in a fraction of a second of drawing. Simplification (Ramer-Douglas-Peucker, ε exposed as a
"smoothing" slider) is not a polish item - it is what makes the tool usable at all. Target on the
order of one point per 4-8 screen pixels.

**Colour is per OBJECT, not per vertex.** A `ShapeObject` carries four corner colours interpolated
across the rect (`Colors`, `IColor4X4Key`) - there is no per-vertex colour channel anywhere in the
render path. So a multicoloured drawing partitions **by colour first, and only then by triangle
budget**, and every distinct colour costs at least one chunk. This is the biggest authoring
constraint in the whole feature and the one a user will hit immediately; it should be visible in the
tool (a palette, not a colour picker per stroke) rather than discovered as a chunk-count explosion.

**A drawing must be ONE operation.** `OperationGraph` holds 512 nodes; a stroke-per-operation model
burns through the history in a couple of minutes of drawing, and every step of it would have to
create shapes *and* objects atomically or an undo leaves orphans. `ShapeEditorView`'s existing
discipline is the right one - edit in a local working model, commit once. `LevelShapesService` adds
one shape at a time and needs a bulk sibling.

## 5. Two open questions worth one check each

- **Reuse.** A drawing's natural unit of reuse is a **Prefab**, not a shape - but
  `PrefabLibraryService` stores a bare `Prefab` (its objects) with no resources beside it, so a
  library prefab whose objects reference level-authored `CompositeShape`s imports with dangling shape
  ids. Either the library learns to carry the resources a template references, or drawings are not
  shareable across levels at all. Worth settling before the tool exists, because it changes what a
  drawing *is*.
- **Discoverability.** 256 shapes called "Drawing 12" flood `Level Settings > Shapes` and the shape
  picker, which was already the one collection large enough to need a facet bar. Chunks are
  implementation detail and should probably not be individually listed at all.

## 6. Three tiers

**Tier 1 - draw inside the existing shape editor.** Add a pen/lasso mode to `ShapeEditorView`:
sample pointer positions → simplify → outline → triangulate → points and edges into `ShapeMeshGraph`.
No new data, no chunking, no new operation, the 128 cap is the natural limit of one shape, and the
existing local undo already covers it. This is most of the *feel* of the GD tool for a fraction of
the work, and everything it needs beyond a triangulator already exists.

**Tier 2 - draw in the viewport, chunked.** A real editor tool: strokes in world space, palette-based
colour, RDP simplification, colour-then-budget partition, one `OpLevelDrawing` creating N shapes +
N objects + the parent atomically, budget reported against the 256 cap. This is the feature as asked
for. Everything in §2 and §3 is what it rests on; everything in §4 is what has to be built first.

**Tier 3 - a generator.** Rejected: a generator takes a scalar form, and a drawing is inherently a
gesture. The *post-processing* of a drawing is a fine generator though - "merge these chunks",
"re-chunk at a different budget", "flatten to a texture" are all `mod_*`-shaped.

Recommended path: **Tier 1 first, on the SDK triangulator**, then measure §7 before committing to
Tier 2.

## 7. Measure this before building Tier 2

The whole analysis rests on one unmeasured number: **what 256 unique meshes actually cost as draw
commands on the weakest target**. Everything else here is either a cap the format already enforces or
a figure this repo already measured.

The test is cheap and needs no tool: generate 256 distinct `CompositeShape`s (`ShapeSynthUtils
.Polygon` at 256 different side counts and scales is enough - they only have to be *distinct*), place
one object each, and profile against the same scene drawing 256 objects that all share one shape. The
delta is the per-draw-command cost, and it is the only thing that can turn this feature down.

Two secondary numbers worth taking in the same session: the same scene with `ShaderType` forced
Transparent (to confirm the opaque path is worth partitioning by colour for), and the frame cost of
256 chunk objects with `ColliderId` set (to confirm the AABB rejection holds up at that count).
