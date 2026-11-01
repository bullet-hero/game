# AGENTS.md - Assets/Code/Core/Editor

Read `Assets/Code/Core/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Editor/

the layer's own Unity Editor tooling, in its **own assembly** (`Core.Editor.asmdef`,
  `includePlatforms: Editor`): `Shapes/ShapePresetGenerator` (walks
  `BH.SDK.Services.Shapes.ShapeCatalogService.EnumerateCatalog()` once and writes every built-in
  shape AND its render mesh into `ShapePresetLibraryScriptable`), `Shapes/ShapeIdCodeEmitter` (the
  `ShapeId.g.cs` text) and `Shapes/ShapeGeneratorSettingsScriptable` + its inspector (the asset that
  holds the output path and the Generate/Audit buttons - Editor-only, and the output path is a
  setting because the file it writes lands inside the SDK submodule). It is the only Editor-only
  code that lives inside a runtime layer's folder - everything else Editor-shaped sits in
  `Services/Editor`.

Why the generator and its settings asset are shaped this way: `Docs/Architecture/SHAPE_GENERATION.md`.
