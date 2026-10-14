# CLAUDE.md - Assets/Code/Services/Shared/ShapeMesh

Read `Assets/Code/Services/Shared/CLAUDE.md` first. This file is folder-local.

The mesh vertex editor, shared by two screens: the level editor's `ShapeEditorView` (a level's composite
shapes) and the Avatar Hub's mesh editor (a skin's own meshes). `ShapeMeshCanvas` edits, `ShapePreviewCanvas`
only draws, `ShapeMeshStyle` is how both look - `EditorSettings.ShapeEditor` holds the level editor's copy,
so its field names are serialized data.

`ShapeMeshGraph` is the vertex editor's whole working model, deliberately outside the
  canvas that draws it: points, the edges between them, and the triangles those edges close (every
  3-cycle, rebuilt whole on each edge edit). The author edits points and edges; **triangles are
  derived, never edited**, which is what makes a corner shared by three triangles one thing to drag
  instead of three that come apart. Edges are editor-only - the format stores triangles - so an edge
  closing no loop is dropped on Save and reported rather than swallowed. `Build` runs the SDK's
  `ShapeGeometryUtils.Sanitize`, the same call `RuleShapeGeometry.Fix` makes, so a shape the editor
  accepts is by construction one the format accepts. It lives here rather than inside
  `ShapeMeshCanvas` for the reason `GeneratorFormBuilder` documents: UI Toolkit dispatches
  `ChangeEvent` only for a control on a live panel, so logic inside a `VisualElement` is untestable
  in EditMode by construction (`Services.Shared.Tests`' `ShapeMeshGraphTests`).
