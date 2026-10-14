# CLAUDE.md - Assets/Code/Services/GameEditor/ViewsUnmanaged/Resources

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder index and the assembly-wide conventions. This file is folder-local.


## ViewsUnmanaged/Resources/

the "Level Settings" resource-management tabs. Beyond the
  originally-documented textures/fonts/audios/colliders, this now also covers **Effects, Prefabs,
  and Themes** as first-class resource categories, each with the same
  library-browser-+-in-level-list pattern, and Effects/Themes/Colliders additionally get a dedicated
  editor-with-canvas: `LevelEffectsView`/`EffectEditorView`/`EffectLibraryBrowserView`,
  `LevelThemesView`/`ThemeEditorView`/`ThemeLibraryBrowserView`, `LevelPrefabsView`/
  `PrefabLibraryBrowserView` (no editor view - a Prefab's content is edited through Prefab Mode
  itself, not a resource-tab editor; each row's "Edit" opens it there and closes this screen, since
  the tabs Prefab Mode uses live in `EditorView` underneath it), `ShapeEditorView`/`ShapeLibraryBrowserView`.
  Plus the canvases: `EasePreviewCanvas`, and (in `Services.Shared/ShapeMesh/`) `ShapePreviewCanvas`/`ShapeMeshCanvas`,
  and two newer ones, `CurveEditCanvas`/`GradientEditCanvas` (backing `Inspector/Contextual/
  CurveEditorView`/`GradientEditorView`) - all draw directly via `Painter2D`/`generateVisualContent`.

  **The three editors and the four pickers live ABOVE every screen**, in `UXML/Editor/ResourceEditors.uxml`
  (shape, theme, effect - with LevelSettingsScreen's style sheets, each window its own `nav-layer`)
  and `UXML/Editor/EditorPickers.uxml` (theme ref, curve, gradient, search picker - with EditorScreen's
  sheets), instanced last in `EditorRoot.uxml` with `picking-mode="Ignore"` on the host. They used to sit
  inside `LevelSettingsScreen.uxml` / `EditorScreen.uxml`, and a modal declared inside a sibling screen
  opens UNDER any screen drawn after it: the Library tab (on `editor-settings-screen`) could not open an
  editor at all, and a picker opened from the effect editor landed under Level Settings. Element names
  did not change, so every `RegisterViewUnmanaged` finds them as before.

  **Each editor has a DETACHED mode** (`OpenDetached(model, readOnly, save)`): Save hands the finished
  model to the caller instead of running a level operation, and read only greys Save. It is how the
  Library edits entries of the personal library and of collections; the level path is untouched.

- **The four `*LibraryBrowserView`s are one class, `LibraryBrowserView<TId, TModel>`**, each subclass
  naming only its library and how a row is drawn. It lists every source a library has (the personal
  library and every collection) behind SOURCE CHIPS - `LevelBrowserView`'s shape - and a row names
  the collection it came from. Delete and pick both take the busy slot; a pick goes through
  `CollectionImportService`, so the closure comes with it and a conflict is asked about.
