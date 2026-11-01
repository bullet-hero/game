# Shape generation: the Unity half

`BH.SDK`'s `ShapeCatalogService` decides which built-in shapes exist and builds their geometry (see
`Assets/Plugins/BH.SDK/Docs/SHAPES.md`); `Core/Editor/Shapes` is the Unity side that turns that
catalogue into assets and code. The layer-level picture is in `Assets/Code/Core/AGENTS.md`.

- **One pass produces everything.** `ShapePresetGenerator` walks the catalogue once and writes each entry
  and its baked mesh side by side into one `ShapePresetLibraryScriptable`, so the collider and the render
  mesh read the same numbers by construction, not by convention. Before this, a collider was assembled by
  hand through `Unity.U2D.Physics.PhysicsComposer` and a separate baker built a mesh from whatever the
  asset held, with nothing checking either was the intended shape. `PhysicsComposer` survives as a second
  opinion in `ShapeCatalogPhysicsParityTests`: the bake is expected to be right on its own, and a
  disagreement is a test failure, not a bake step.
- **The back-facing count must be zero.** `ShapeGeometryUtils.Sanitize` normalizes winding on the way out
  of the catalogue; a non-zero `ShapeMeshUtils.CountBackFacing` means geometry reached the generator by
  another route, and the symptom (holes where triangles were culled) reads as broken geometry rather than
  as a winding problem.
- **`Audit`** checks the library against the catalogue: same shapes, ids and names, nothing missing or
  extra. It decodes each id and asks whether it agrees with the entry it sits on - the old window's
  "id equals slot plus one" rule could not survive a generated catalogue.
- **The `ShapeId` constants are emitted, not pasted** (`ShapeIdCodeEmitter`). Hand-copying two lines per
  shape was a procedure for one shape a month, not for a generated catalogue, and a constant that
  disagrees with the geometry it names is the failure the packed-id design exists to prevent. The author
  reviews the emitted file as a diff and commits it (root rules 2 and 4); nothing here touches git.
- **The settings asset is Editor-only and the output path is a setting.** Nothing at runtime may reach a
  generator's settings (the shapes are output; a runtime reference to the producer is a reference to a
  code emitter). The path is a setting because the file lands in the SDK submodule: writing into another
  repository from a hardcoded string should be visible in an asset the author can change while reviewing
  the diff. Generate and Audit are buttons on that asset's inspector - no window, no menu item, since both
  would have to find their target by searching the project.
- `BuiltinLevelsSettingsScriptable` has the same shape for built-in levels: a LIST OF DECISIONS, not a
  mirror of the disk. A folder under `Assets/StreamingAssets/levels/` that no entry claims is left alone,
  and an entry with Include off keeps its folder but leaves `index.json`, so a level can be held back from
  a build without deleting the work. Sync and Restore are buttons on the asset for the same reason
  (`Docs/Issues/BUILTIN_LEVELS_HISTORY.md` owns the baker).
- **The parity oracle is coarse, by measurement** (`ShapeCatalogPhysicsParityTests`, tolerance 15%). The
  composer inscribes a fixed ~11-triangle polygon in a circle, covering 96.0% of the true disc at every
  radius (`ShapeComposerReference` explains why the stride that makes it constant is 0.5); the catalogue's
  Circle is a 32-gon at 99.4%. They disagree by about 4% wherever a circular boundary is involved, and more
  on an INVERTED shape (the box is exact, the disc taken out of it is not, so the deficit lands in the
  smaller surviving area). Over all 28 comparisons the largest gap is 10.1% (the inverted quarter circle)
  and the median is under 4%. Real errors (a ring built inside out, a sector cut on the wrong side of an
  axis, an inverted shape that is not the complement, a ribbon folded across a pinch point) are 30% or
  worse. Tightening the tolerance without re-measuring makes the test fail on arithmetic nobody changed.
  It is a TEST, not a bake step: the generator has to be right alone, and a disagreement is something to
  look at, not something to silently correct.
