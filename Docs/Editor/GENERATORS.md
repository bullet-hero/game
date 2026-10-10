# Level generators in the editor

**What an author sees is public: `DocsPublic/en/docs/2_editor/7_reference/8_generators.md` and `9_modifiers.md`** - that page is the source for behaviour, labels and defaults, and a change is not finished until it says so. This file keeps the internals.

No UI is written per generator. Read this before adding one.

## Generators (no UI is written per generator - read this before adding one)

The SDK's generator system (`BH.SDK.Generators`, see its own `Generators/README.md`) is authoring
automation: a generator produces level content from a few parameters. **Its whole UI is generic** -
adding a generator means adding a class in the SDK and nothing at all here.

- `Utils/GeneratorFormBuilder.cs` - builds the parameter form by reflection over the generator's
  `ParametersType` public fields. The editor for a field comes from its **type** (primitives/enum →
  stock UI Toolkit fields, `IFloat`/`IVector2`/`IVector3`/`IColor3`/`IColor4`/`IString` → the
  existing `Composites/Values/*ValueView`, the id structs + `EaseType` → the existing
  `Inspector/Contextual/*SelectorView`); everything a type can't express comes from the generator's
  `GeneratorHints`. **Field order is `Hints.Order`, never `GetFields()`** - the CLI doesn't specify
  that ordering, so a form built on it can reshuffle after an unrelated recompile. Rows are then
  **grouped by `Hints.SectionOf`** (sections in first-appearance order - `Main` before `Additional`
  for every shipped generator) with a header per group; grouping reorders, so a Main field listed
  after an Additional one still comes first. A form with one section gets no header, and a section
  whose rows are all hidden hides its header too. `TextureResourceId`/`ColliderId` get the same
  preview the Inspector shows beside them (atlas `Image` + `uv`, `ShapePreviewCanvas`), and **every**
  id row is labelled by `Services/ReferenceNameService` - the same resolver the Inspector's own rows
  use, so a picker button and the cell that filled it cannot disagree about what a thing is called.
  Its id fallbacks stay here as `IdLabel`/`GuidLabel`/`ObjectLabel` (the service is allowed to be
  absent, which is what keeps this builder constructible without registries in an EditMode test), and
  a Guid shown raw is shown **in full**, never truncated to its first block. An unmapped type
  degrades to a disabled placeholder row rather than throwing. A field in `Hints.ReadOnly` gets its
  **editor** disabled but keeps its label live - it is there to be read (`mod_framerate_remap`'s
  current framerate beside its target), which is why `GeneratorsView.Select` calls
  `GeneratorExternalInputsService.Fill` **before** `Build`: a control reads its value once, at
  creation, so filling afterwards would leave the author looking at a default. Returns a
  `GeneratorForm` the caller disposes; typed fields commit debounced through `AsyncRunner`+`GameEditorSettings.Interface.DirtyFieldDelay`,
  toggles/dropdowns commit instantly, and every commit re-runs the `Visible` predicates (one field
  can show/hide another).
  **Every editor writes through `GeneratorForm.Write(fieldName, value)`, never `FieldInfo.SetValue`
  directly.** That one place converts what a control hands over into what the field takes (a
  dropdown gives the enum member's *name*, not the enum), **clamps it to `Hints.Ranges`** (plain
  numbers plus the literal `FloatValue`/`Vector2Value`/`Vector3Value` variants - a `Composites/Values`
  editor hands over a whole `IVector2` and can't know the generator's limits) and commits exactly
  once. It is also what
  makes the write path testable: UI Toolkit dispatches `ChangeEvent` **only when a control is
  attached to a panel**, so in an EditMode test `toggle.value = true` updates the control and
  reaches nothing - an event-only write path would be untestable outside a live editor by
  construction. Don't reintroduce a direct `SetValue` in a new editor branch.
- `Utils/GeneratorTextService.cs` - key → display text. A generator's `NameKey`,
  `{NameKey}_{field}` and its section keys are the only identity a user ever sees; **class names are
  never shown**. Humanizes for now, becomes a localization lookup later without any generator
  changing.
- `ViewsUnmanaged/GeneratorsView.cs` - the modal for `Content`/`Modifier` generators (toolbar button
  `open-generators` → `EditorView.OnOpenGenerators`): list from `GeneratorRegistry`, auto-form,
  live `Estimate` + the reason it can't run (`LevelScope` in Prefab Mode, empty selection, over
  `LevelRules.MaxObjects`), then one `OpRunGenerator` per Generate, after which the modal **closes**
  (what it generated is now selected behind it). The start/end frame, layer and seed live on this
  screen, **not** in any generator's parameters - every generator needs those four, and so is
  "Group Into One Object" (`GeneratorContext`'s grouping, named after the generator's own label) and
  "Layer Per Object" (its layer split) - both **on by default**, both disabled for Modifiers, which
  create nothing to group or spread. A generated run is **never parented to the selection** (unlike
  `EditorView`'s single-object create): a batch inheriting whatever happened to be selected takes on
  its transform, layer and lifetime, which reads as the generator having produced the wrong thing -
  it parents to the scope root, or to its own container. The selection still feeds a Modifier's
  target set. A **`Content`** run that would add nothing is refused with the reason rather
  than offered as a Generate that silently does nothing - which is what an `ExternalAnalysis`
  generator with no usable data looks like (`gen_beat_flash` needs **markers inside the window**:
  markers are this project's beat grid, there is no detector). A `Modifier` is exempt from that
  check, not as an edge case: it edits and deletes rather than adds, so `GeneratorCost.Zero` is its
  correct estimate, and the check applied to it left every shipped `mod_*` permanently disabled.
  "**Whole Level**" (`generators-whole-level`) is the third run-wide switch: it writes
  `[1, FrameDuration]` of the active timeline into the two frame fields and **disables** them
  rather than bypassing them, so everything downstream still reads the window from one place and the
  author sees the numbers the run will actually get. It is what makes `mod_content_remover`'s
  "clean the whole level" case one click instead of two typed numbers. All four numeric fields are
  clamped on edit, not on run: frames into `[1, FrameDuration]` of whichever timeline is active
  (inside Prefab Mode, the *template's* own length - its root's span) and never crossing each other, layer into
  `ValueRules.[Min|Max]Layer` - an out-of-range window makes objects the author never sees, and
  only the ones off the left edge are reported (`RuleLevelFrame` bounds a frame there only, since a
  level's end moves). Parameters and
  the selected generator survive a close/reopen (`_parametersByKey`/`_currentKey`).
  Its `generators-view` element is declared in `EditorScreen.uxml` **before** every
  `*-selector-view`/`*-editor-view`: sibling order is draw order, and this is the one modal whose own
  form opens those pickers, so declared last it renders on top of whatever it just opened.
  **It is FULL SCREEN**, like Level Settings and Editor Settings, rather than the inset card every
  other modal here is - it holds a list, a form of a dozen fields and the context block at once, and
  the card gave the form a third of the height. It still has no `.uxml` of its own; the whole screen
  is that one element. Two consequences: the backdrop is fully covered, so `SubscribeBackdropClose`
  is unreachable and Cancel/`close` are the ways out; and the safe-area margin is what keeps the
  window off the physical edge, which is what still makes its rounded corners read.
  **The context block is a `Foldout`** (`generators-context-foldout`) - seven controls that belong
  to no generator, set once per run, and open they take the height the form needs. Its own `value`
  is the whole memory: the markup is built with the screen, so a collapsed block survives Open/Hide
  with no field on the view. **Its labels are cut with an ellipsis rather than wrapped**
  (`EditorStyle.uss`' `#generators-view` block, which also carries the row margins the wrapping grid
  needs and the exception that keeps the generator LIST wrapping) - a two-line caption in a
  two-column grid makes its own row twice as tall as the one beside it. Each of those controls binds
  its caption to its `tooltip` off the same table entry, so what is cut is one hover away.
  The list's two section headers are `editor_generators_content`/`_modifiers`, resolved through
  `_loc` like everything else here - they were English literals over translated rows.
- `ViewsUnmanaged/EditorCreateLevelView.cs` - the same treatment for `Level` generators: preset
  buttons come from `GeneratorRegistry.OfKind(GeneratorKind.Level)`, parameters from the same
  auto-form. The two file-format dropdowns stay hand-written (they describe how the level is
  *written*, not what is generated); both start on `GameEditorSettings.Serialization.LevelMode` and stay
  overridable for this one creation - the setting is the author's usual answer, not a lock.
- `Services/GeneratorExternalInputsService.cs` - the host half of
  `GeneratorRequirements.ExternalAnalysis`. A generator declares *what* it needs by implementing one
  of the SDK's `Generators/External/` interfaces; this decides *how* it is obtained from the running
  editor: waveform peaks from `AudioWaveformCache` (the same ones the audio timeline draws), beat
  frames from the level's **tempo map** (`GameEvents.Beats`, through the same `BeatMath` the editor
  draws and snaps with, so a generator acts on exactly the beats the author sees) with **markers** as
  the fallback - there is no beat detector, and placed frames are what a section with no steady tempo
  (a rubato intro, a hand-tapped hit list) is; a level carrying both gets the tempo map. Pixels come
  from a registered `Texture2D`: a game texture is a SUB-RECT of a shared atlas imported without
  Read/Write (`GetPixels32` throws), so the uv rect is blitted into a small `RenderTexture`
  (`sRGB` - a no-op under Gamma, stating the intent that the author's byte reaches the colour
  unaltered) and read back, whatever the import settings. This assembly does not reference
  `BH.SDK.UnityExtensions`' `ToPixelTexture`, and it would not crop the atlas anyway. `GeneratorsView` calls `Fill`
  on every estimate refresh, not once on selection, because these inputs usually depend on a field
  the author just edited (which texture, which track) - and once more *before* building the form, for
  `ICurrentFramerateInput`, the odd one out: not analysis at all, just the level's own framerate
  mirrored in so a `Hints.ReadOnly` row can show it. Everything is best-effort and silent: a
  generator handed nothing produces nothing, and the estimate showing zero is the feedback.
  `EditorCreateLevelView` adds the one input that predates a level - the audio file picker for
  `gen_level_audio_file`; the clip's duration is deliberately left unmeasured (decoding is async and
  needs a loaded level), so the generator falls back to its default length.
- `GeneratorFormBuilder` is registered in `EditorScope.ConfigureUI` (not `ConfigureChild`) because
  it injects the contextual selector views registered just above it.
