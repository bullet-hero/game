# CLAUDE.md - Assets/Code/Services/GameEditor/ViewsUnmanaged

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder map and the assembly-wide conventions. This file is folder-local.

Per-view design facts (scrub fields, `FrameHierarchyView`, level create/open, resource tabs): `Docs/Editor/EDITOR_VIEWS.md`.


## Framing into the panel, not the screen (`EditorInputCameraView.FocusRect`)

Every "show me this" jump - **Ping** (`PingSelectionService`) and **Ping Camera** (`EditorView
.OnCameraClicked` → `FocusCamera`) - lands its target inside **`input-panel`**, the hole the docked
panels leave, rather than inside the screen. Both go through the one private `FocusRect(center, size,
margin)`, which is where the whole decision lives; nothing else in this folder moves the camera by
jumping.

- **The camera is still full-screen, and that is deliberate.** Level content keeps rendering
  underneath the panels - they are drawn OVER it - so shrinking `camera.rect` to the panel would
  black out everything behind the inspector and the timelines. This is a framing decision alone:
  which world point sits at the panel's centre, and how much of the world fits across it.
- **Two pure calls carry it**, both in `Core`'s `CameraMath`: `CalculateContainHeightViewport`
  (full-screen camera height that fits a target whole inside a normalized sub-rect) and
  `CalculateViewportCenterPosition` (the camera position that puts the target at that sub-rect's
  centre). They are two calls rather than one because the height is **clamped** between them by
  `UserSettings.GameEditor.Camera.MinSize`/`MaxSize`, and the off-centre offset has to be measured against the
  half-size that survived the clamp. Covered by `Core.Tests/CameraMathTests`.
- **`input-camera` and `input-panel` are separate elements answering separate questions.** The view's
  own `Root` is `input-camera`: full-screen, `safe-area-ignore`, the surface pointers are read on (a
  press behind an open panel never reaches it anyway). `input-panel` is injected alongside it and is
  read for its `worldBound` alone - hence `EditorScope` registers this view by hand with **named**
  parameters, since `RegisterViewUnmanaged`'s `WithParameter(element)` binds by type and the two
  `VisualElement`s would collide.
- **`ResolveViewportRect` normalizes against `PanelSettings.GetResolutionUI()`** - the same
  full-screen reference every pointer mapping here uses - and flips Y exactly once (UI Toolkit
  measures from the top, a viewport rect from the bottom). It falls back to the whole screen for any
  answer it cannot trust: no element, a NaN `worldBound` (before the first layout pass), or a
  zero-sized panel. That fallback IS the pre-panel behaviour, so a degenerate layout frames exactly
  as it used to instead of putting the camera somewhere arbitrary.
- Nothing is read per frame: the rect is resolved at the moment of the jump, so opening or minimizing
  a panel needs no notification and the next press is already correct.

## The collection surfaces are built in code

`LibraryView` (the editor home screen's **Library** tab), `LevelCollectionsView` (Level Settings
**Collections**), `LevelPublicationView` (Level Settings **Publication**) and `ResourceConflictView` each
own a host element in the uxml holding at most its header (the title and the `?` hint, so the
hint keys stay visible to `HintKeyValidator`) and build every row themselves, since every row is a
list known only at runtime. What follows from that:

- **Text is set from `ILocalizedText` and re-set on `LanguageChanged`** (each view rebuilds), never
  bound by id - there is no markup to bind. Every key is a FULL literal (`LibraryView.KindKey`,
  `PublishReportRows.ProfileName`): a prefix concatenated at runtime fails
  `LocalizationCoverageTests`' grammar check and hides the key from `EveryKeyDeclaredInCode_HasAnEntry`.
  The one exception is `editor_publish-rule_<kebab>`, which falls back to the analyzer's own message.
- **Every one must be `AddChild`ed by its parent** (`EditorSettingsView`, `LevelSettingsView`,
  `EditorView`) or `InitializeImpl` never runs.
- **The conflict modal has TWO hosts** (`resource-conflict-view` in `EditorScreen.uxml`,
  `level-resource-conflict-view` in `LevelSettingsScreen.uxml`), because Level Settings covers the
  editor screen and sibling order is draw order. `ResourceConflictResolver` opens whichever host's
  ancestors are displayed - which is also why the view must not `DetachWhenHidden`.
- **`ShareView` is the one share surface** (plain class, built by `ShareViewFactory`): the
  Publication tab hosts it for the open level, the Library tab in its modal for a collection or a
  single theme/shape/effect/prefab. It owns the destination choice (the generic search picker, not a
  dropdown - `SearchDomain.ShareDestination`), the run button and the busy slot; the controls and the
  check are the destination's (`Services/Share`). The archive export that sat on the
  Dangerous tab, and the Library's export and publish buttons, are destinations now.
- `PublishReportRows` is the one rendering of a readiness report, used by every share destination;
  `ResourceRows` is the one enumeration of a `LevelResources` both collection surfaces list.
- **A row is Style.uss' `.list-row1`**, shared by both list surfaces: a button's ground and radius,
  `--pressable` when pressing it does something (open a collection, open an editor, show a texture,
  tick an entry), `--checked` for a ticked entry. Buttons inside it stop the click from reaching the
  row. An empty list shows `.list-empty1`, laid OVER the scroll view so it is centred in the space the
  rows would fill. Layout numbers are `library-*` in `EditorSettingsStyle.uss` and `collections-*` in
  `LevelSettingsStyle.uss`, never inline.
- **The Library edits entries where they live.** A theme, a shape or an effect opens in the level's own
  resource editor in DETACHED mode (`OpenDetached`, `Resources/CLAUDE.md`), and the result goes to
  `ResourceLibrary.Put`: the personal library file, or the player's own collection. A Workshop entry
  opens read only. `Create` saves into the page's target collection, or the personal library when
  none is picked. A collection's manifest is edited in a modal the view draws itself; so is a texture
  preview. Audio plays from the row's own button through `AppAudioService`, one track at a time,
  stopped when the page or the tab changes. `Add file` goes through `CollectionsService.AddMedia`.
  `Open folder` exists only where `FileSystemService.CanRevealFolder` - desktop. A page whose header
  would crowd the title (Collections) puts its primary actions on `library-actions`, a row of their
  own under it.

## ViewsUnmanaged/

sub-panels registered via `RegisterViewUnmanaged` (visibility driven by
  their own parent, e.g. a `TabView` or a modal open/close call) - hierarchy view, camera input,
  log/notifications, level create/open, level metadata/resources tabs,
  `LevelHistoryView` (the Level Settings **History** tab - the session's operation tree drawn like a
  git log, newest first, one column per branch, with a click walking the level to that node; rows
  are hand-built and virtualized by a stock `ListView`, and `HistoryGraphCell` paints ONE row's lanes
  so nothing off screen is drawn and no single `Painter2D` mesh approaches the 65535-vertex cap
  `AudioWaveformElement`'s header records), `BeatWindowView` (the
  **Beat window** - see `Timelines/CLAUDE.md`, "The Beat window"; it replaced `BeatPanelView`, the left panel's second
  tab, whose header argued a tapper could not be a modal at all), `ClipboardView` (the
  clipboard's serialized-exchange modal: one status line per timeline buffer, plus Clear /
  **Serialize Copy** (serialize every buffer into `GUIUtility.systemCopyBuffer`) / **Deserialize
  Paste** (read it back into the buffers - and **stop there**: nothing is written into the level.
  Deserializing and pasting are two decisions, and merging them took the second one from the author,
  since where a section lands depends on the playhead and the active scope. Ctrl+V on the timeline
  they actually chose is what places anything), plus a **result line** driven off
  `ClipboardService.Reported` - so an outcome produced with Ctrl+C/V while it is open lands there
  too, not only the button's own. Its deserialize is wrapped in a `try/catch` on purpose - the
  system clipboard holds whatever the user last copied anywhere, so "this is not our JSON" is the
  ordinary case and reports rather than throws. Like every unmanaged view here it only works once
  `EditorView` has `AddChild`ed it: that is what runs `InitializeImpl`, and without it the modal
  opens with every one of its buttons inert, close included), `LevelDangerousView`
  ("dangerous actions" panel: level delete - which opens `Services.Shared`'s `LevelDeleteView`, the
  one delete window in the game, so the level currently OPEN is deleted by the same question and the
  same two toggles as any level in a browser (its hand-rolled `delete-level-window` is gone) - plus
  the level's own **on-disk file format** - one
  dropdown + Save per file, `EditorService.SaveLevelAs`/`SaveMetaAs`. They live here because
  rewriting a level in another format DELETES the file the old one left behind
  (`FileLoaderService.SaveEnvelope`), and they touch the files only: no reload, no resimulation, no
  selection or undo-stack reset, since the model in memory is already what gets written. Both
  dropdowns are pushed on every `ShowImpl` from `GameData.MetaInfo`, which creating/loading/converting
  all move behind this screen's back). `LevelCoreView` is the Level Settings "Core" tab -
  Frame Length, Framerate and **two separate seed rows**, which is the part worth reading twice:
  - *Seed* is the level's own authored one (`OpLevelSettingsSeed`, undoable, Randomize/Clear;
    0 means "reroll every run" and is the default).
  - *Runtime Seed* is read-only and shows what this editor session actually resolved
    (`PlayerService.CurrentSeed`, i.e. `LevelState.Settings.Seed`) - a `TextField` rather than an
    `IntegerField` because it is a `uint`. Refreshed on `PlayerService.LevelInitialized` as well as
    from `RefreshFields`, since a level load changes it with this screen closed. **Regenerate**
    (`PlayerService.RegenerateSeed`) rolls a new one for the session only: no operation, no undo,
    no model write - reloading the level resolves it from scratch again.

  `EditorLevelView` is the editor's own launch screen and carries the per-launch seed override that
  outranks both (with its own Randomize/Clear pair, field-only - nothing is committed until Play).
  See `Core/Models/CLAUDE.md` "Determinism" for the three tiers.

- **`FrameHierarchyView` rebuilds on a composition signature, not on every simulated frame.** Its
  `SetRootItems` + `RefreshItems` rebinds every visible row, and each rebind writes a `Label`'s text,
  so the cost lands in UI Toolkit layout + text shaping rather than in anything the view appears to
  do. `ComputeFrameSignature` fingerprints exactly what the tree is built from (ids, types,
  parenting, the inframe filter); anything else a row shows (the `Active` checkbox, and object names once they
  stop being derived from the id) is invisible to it and is covered by the `LevelEditor.AnyApplied` /
  `PlayerService.LevelInitialized` subscriptions that invalidate it outright. Extend both together.

- **What the author has UNFOLDED survives that rebuild, and it is stored as a MODE plus its
  exceptions** (`Models/HierarchyExpansion`, `Tests/HierarchyExpansionTests`). `SetRootItems` builds
  the row identities from scratch, resetting expansion exactly as it resets selection, so a tree the
  author had opened into snapped shut on the next edit; `RestoreExpansion` re-applies it between
  `SetRootItems` and `RefreshItems`, in the same suppressed window `ResyncTreeSelection` uses and for
  the same reason. Five things about the shape are decisions:
  - **A `HashSet` of nodes that DISAGREE with the base, never a flag per row.** The fold button
    (`hierarchy-expansion-cycle`, left of the panel's `?` - ONE button, where there used to be two
    arrows) is then ONE write plus a `Clear`, and the restore costs O(exceptions) rather than
    O(rows) on a level with 19k objects. The invariant - the set never holds a node whose state
    equals its base - is what makes `IsExpanded` one lookup, and it is what those tests pin.
  - **THE BASE IS PER KIND NOW, not one bool.** The button cycles three rungs
    (`Models/ExpansionMode`: Expanded / Partial / Collapsed, always three steps), and a rung
    resolves to an `ObjectTypeMask` where a bit PRESENT means that kind opens by itself - `All` and
    `None` at the ends, `GameEditorSettings.Interface.ExpansionMask` in the middle. Two consequences
    here: every read and write goes through `LevelState.Instances.ObjectTypes` for the row's kind
    (`IsRowExpanded`/`SetRow`), and the camera and local-player rows, which are in no such map, take
    the kindless overload and follow "is this rung showing anything at all". `RestoreExpansion`
    keeps the O(exceptions) path on the two END rungs and walks `_childrenRegistry` on the middle
    one, since there is no single ExpandAll to start from when the answer differs per row.
  - **HOLDING the button opens `ExpansionMaskView`**, which edits that middle rung's mask.
    **`EditorView` has to `AddChild` it**, and for the whole life of that window nothing did:
    registered in `EditorScope`, adopted by nobody, so `InitializeImpl` never ran. `View.Show`
    does not require initialization, so the window OPENED - empty, its toggles being built in
    that method, with a dead close button and a dead backdrop, Escape the only way out. Every
    unmanaged view here fails exactly this way; `ContextMenuView`/`DangerousActionView` are the
    two that must NOT be adopted, for the opposite reason recorded above.
    `LongPressGesture` does not consume the press, so the click behind it is swallowed by a flag -
    without it one hold would open the window AND cycle the mode.
  - **`_suppressExpansionSync` is `_suppressSelectionSync`'s twin.** `ExpandItem`/`CollapseItem`/
    `ExpandAll` all raise `itemExpandedChanged` exactly as a click on the arrow does, so without it a
    restore records itself and one Expand All fills the set with every node in the tree. That event
    is also the ONLY capture point - the arrow, the left/right keys and the buttons all reach it - and
    an alt-click reports a whole subtree as one change on its root, which is why
    `isAppliedToAllChildren` walks the descendants.
  - **IT IS NOT THIS VIEW'S FIELD ANY MORE.** `Services/ExpansionService` owns it, because the object
    timelines fold by the same state (`Timelines/CLAUDE.md`, "Folding a subtree out of the
    timeline") and two surfaces reading one author gesture cannot each keep a copy. Three things
    follow: the view reads `Expansion` per access rather than caching it (a cached reference would
    survive an entry into Prefab Mode and fold rows of a scope it was never about - the service keeps
    a separate pair per scope, since a template numbers its objects from one exactly as the level
    does); every write here ends in ONE `Notify()`, raised after a whole subtree is recorded rather
    than inside `Set`, because an alt-click reports thousands of rows; and the view rebuilds on
    `Changed`, which is how the tree's arrows follow a fold made on a timeline while
    `GameEditorSettings.Interface.SyncTimelineExpansion` is on. That setting is the whole of what it
    decides - with it on, `ExpansionService.Timeline` hands out this view's own instance.
  - **The row menu carries a Fold in Timeline row while the two are NOT synced**, and only then:
    synced, this row's own arrow already is that control, and a second way to press it beside the
    first explains only that the author forgot the setting.
- **It is session state and a level load clears it** (`OnLevelInitialized`), which is also the only
    sweep the set gets: a node whose object was deleted keeps its entry until then, costing one hash
    entry and answering nobody, since the tree never asks about a row it does not have. Nothing is
    written to the level or to `settings.json` - what is unfolded is a property of the view, not of
    the content.

- **A ROW IS DRAGGED ONTO ANOTHER TO REPARENT IT**, which is the tree drawing its own edit: what a
  reparent does is move a row under another one. `Utils/HierarchyDropRules` (pure, tested) decides
  what a given drop does; `FrameHierarchyView`'s drag region owns the pointer state machine. Four
  things about it are decisions rather than defaults:
  - **A mouse and a pen only.** A finger's vertical drag is how the list scrolls and the rows ARE the
    vertical axis, so the two gestures cannot be told apart here, and the hold that would
    disambiguate them is already the context menu. On a phone the parent is changed from the
    inspector's Parent row.
  - **The press is not consumed, the movement is.** The tree still selects a row on pointer-down -
    a drag that began by clearing the selection would carry whatever was selected BEFORE. Only travel
    past `Selection.LongPressMoveThreshold` (the same number a hold tolerates, so one movement can
    never be both) captures the pointer, which is also what stops the tree scrolling under a drag.
  - **Dropping on empty space unparents**, and the tree itself carries the highlight for it
    (`hierarchy-tree--drop-root`) since there is no row to light. A refused drop is shown while the
    button is still down (`hierarchy-row--drop-refused`) rather than being answered with silence
    after it is released.
  - **A multi-selection moves as one undo step** (`GroupBuilder`), and a child dragged alongside its
    own parent is dropped from the payload - it travels with that parent already.

- **Inframes are OFF, and it is a preference rather than a panel toggle.**
  `GameEditorSettings.Interface.RenderInframes` (SDK, per-device `settings.json`, default false) decides
  whether the objects an effect SPAWNS get rows of their own - engine-owned rows that cannot be
  selected or edited and that appear and vanish on their own as the playhead moves, i.e. a
  diagnostic view of the simulation rather than the content the tree exists to navigate. It used to
  be a `Toggle` inside this panel's own options window, reached by a `…` button beside a
  "Frame Hierarchy" title - a menu, a title and a header row for one checkbox, all three now gone.
  It is edited on the **Editor Settings** screen (Home), which writes it through the same
  `FileLoaderService.DebounceSave` + `GameData.SettingsChanged` pair `SettingsView` uses; the
  hierarchy reads it live and additionally rebuilds on `OnSettingsChanged`, since nothing simulates
  a frame while a settings screen is open.

- **A ROW ICON IS FITTED, NOT STRETCHED.** The `logo` element is a glyph-sized square and its
  `background-size` used to be two percentages, which scale the two axes INDEPENDENTLY. Most of these
  icons are square so nothing showed - but the SVG importer crops a vector image to its own GEOMETRY
  (the transparent full-viewport rect every file carries is invisible and does not count), so
  `ObjectCamera` imports as 23x13 and the camera row drew a camera stretched to twice its height.
  `background-size: contain` is the only value that keeps an aspect ratio, and it costs the 80% inset
  the inline style used to apply.

- **The hierarchy's own styling lives in `UXML/Utils/FrameHierarchyStyle.uss`**, referenced by BOTH
  `FrameHierarchyButton.uxml` (one row: the Active checkbox's size and centring) and
  `EditorScreen.uxml` (the `TreeView` those rows sit in: the muted grey selection, the label-coloured
  expand arrow). Neither file can carry all of it - the row is its own `.uxml` and the tree is not -
  which is why it is a shared sheet rather than a per-screen one. Per root CLAUDE.md's Rule 6, a new
  sibling sheet is how this folder gets styling `Style.uss` doesn't cover; don't edit the shared one.

- **A hierarchy row is sized by its TEXT, and a LEAF KEEPS ITS ARROW'S SLOT.** A row's label is
  `--size-text-min` (30px) at most, and the icon, the Active checkbox and the arrow beside it were
  68, 50 and 60 - so the panel read as a list of icons with captions. All three take
  `--size-hierarchy-glyph` now, declared on `#frame-hierarchy-tree` itself (a sheet attached to a
  subtree has no `:root` to reach), and the row height is `fixed-item-height` in `EditorScreen.uxml`,
  which no stylesheet can supply - the two are kept in step by hand. Unity lays a leaf's arrow out
  and merely turns it INVISIBLE (`visibility: hidden` with `display: flex`, measured), and that is
  the behaviour `FrameHierarchyView.UpdateNesting` restates rather than replaces: collapsing it
  outright (`display: none`) was tried and made an icon's left edge meaningless, since a leaf spent
  no arrow and sat a whole glyph left of an expandable sibling at the SAME depth - a nested leaf
  could line up left of the thing it hangs under. The reserved slot puts every icon at one depth in
  one column, which is in turn what lets the indent step be HALF a glyph
  (`--size-hierarchy-indent`, 20px = `UpdateNesting`'s `IndentWidth`): nesting is read off the
  column, not off the arrow's width, and 40px a level ran a third-level row off a docked panel.
