# CLAUDE.md - Assets/Code/Services/GameEditor/Utils

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder map and the assembly-wide conventions. This file is folder-local.


## `HierarchyDropRules` - what a dragged hierarchy row may be dropped on

The pure half of the frame hierarchy's drag-and-drop reparent, written against `IObjectScope` and two
`ObjectId`s for the same reason `EditorInputRoles` is: a `PointerDownEvent` cannot be constructed in
EditMode. `Resolve` answers `Reparent` / `Unparent` / `Refused`, and the refusals are the content -
onto itself, into its own subtree (a cycle, which the runtime answers with silence rather than an
error), onto the parent it already has, and past `LevelRules.MaxObjectDepth`. The camera (-1) and the
local player (-2) ARE valid targets at level scope and are refused inside Prefab Mode, where
`RuleParentObjectIdValid` rejects them; `PrefabRoot` (-3) is the exact mirror - accepted INSIDE a
template and refused at level scope, since it names `Prefab.Root`, a real object with a row of its
own. It used to be refused everywhere on the grounds that an empty-space drop produced the same
reference, which was true while the root was a sentinel and stopped being the point once it had a
row (`Docs/Issues/PREFAB_ROOT_HISTORY.md`). A root as the DRAGGED id is still refused, by the
`IsValid` test at the top. `IsCarriedBy` is the multi-selection half: a child dragged alongside its
own parent travels with it and is dropped from the payload rather than moved twice.

The gesture itself - threshold, pointer capture, the highlight classes - is
`ViewsUnmanaged/FrameHierarchyView`'s own drag region.

## `ABInteropSurface` - the Afterbeat interop's UI entry points

One helper, three callers: the theme and prefab import/export pairs (`LevelThemesView`/
`LevelPrefabsView`) and the Create Level preset (`EditorCreateLevelView`); the level export is a
share destination now (`Services/Share/AfterbeatShareDestination`). It HIDES rather than greys,
which reversed what those surfaces used to do - a disabled button beside "Not available on this
platform" is a promise the build cannot keep, and the whole interop reads and writes real
`System.IO` paths, so it does not exist on Android or iOS until it is rewritten against
`IContentStore`. The answer is always `ABFolderService.IsSupported` (i.e.
`FileSystemService.CanUseRawPaths`), never a platform test.

## Input ownership and the context menu (`EditorInputRoles` + `ContextMenuView`)

**One table answers "who owns this press", and one view draws every context menu.** Both replaced
rules that used to sit next to whichever piece consumed them, and both are worth reading before
adding any gesture to this screen.

- `Utils/EditorInputRoles` - the table. Three regions: **Pointer** (`ResolveViewportRoles`,
  `ResolveSecondaryPress`, `ResolveHold`, `ResolveSelectionClick`, plus the button constants and
  `AvatarSteeringButton`), **Keyboard** (`ResolveShortcut`; the keys this screen claims are derived from the live binding by `EditorAvatarService` through `ShortcutKeyBindingMaskBridge`) and **Action
  priority** (`ResolveDeleteTargets`, `ResolveClipboardDomain`, `ResolveCopyDomain`). Nothing in its signatures is a
  `VisualElement` or an `InputAction`: the live sensors stay where they are (`UIFocusUtils` reads the
  focused element, `EditorAvatarService` knows whether the avatar exists) and hand their answer over
  as a `bool`, which is the only reason any of it is testable in EditMode.
  - **The preview avatar is the only thing that redistributes ownership, and it reaches exactly one
    surface.** With an avatar up, the viewport's secondary press is steering and a held finger there
    is nothing; everywhere else both are the menu, whatever the viewport is doing.
  - **A hold opens the menu on every pointer, mouse included.** It used to be the finger's secondary
    press and only that (`ResolveHold` answered `None` for a mouse and a pen, on the grounds that a
    second, slower way in opens a menu on every paused drag); the gesture is now the same on a phone
    and on a desktop, and that cost is real - `GameEditorSettings.Selection.LongPressDelay` and
    `LongPressMoveThreshold` are the two numbers it is tuned by. The one exception is a held FINGER
    in the viewport while the preview avatar exists; a mouse keeps its hold there, since the avatar
    takes the secondary button and the hold is then the only way into that surface's menu.
    `HoldRole.MultiSelect` is kept in the enum with no branch returning it, as the record of what a
    hold used to do.
- **`ContextMenuView` IS NOT IN THIS ASSEMBLY ANY MORE** - it is `Services.Shared`'s, hosted by
  `context-menu-view` in `Root.uxml`'s `overlay-host`, and the editor resolves the very same
  instance out of the root scope. It moved when the level browser needed a menu, and the move was
  forced rather than tidy: declared in `EditorScreen.uxml` it rendered UNDER
  `EditorSettingsScreen.uxml`, which is where the editor's own browser lives - the same trap
  `LevelBackupsView` and `RawAddView` each record. `DangerousActionView` moved with it and for the
  same reason. **Nothing here may `AddChild` either of them**: they initialize themselves through
  `IInitializable`, and `EditorView` adopting one as well is not merely a double `InitializeImpl` -
  it makes them stop working after the FIRST editor session. `ViewParent.DisposeImpl` calls
  `ClearChildren`, which disposes every adopted child, while VContainer dispatches `Initialize` once
  per session; the second entry into the editor then re-ran `InitializeImpl` against
  `CompositeDisposable`s that were already disposed, and adding to a disposed composite disposes the
  subscription on the spot. The menu opened with a dead backdrop AND dead item clicks - no press
  could close it. Both `DisposeImpl`s now `Clear()` rather than `Dispose()` so a re-initialize can
  work at all, but the adoption itself is the bug and is gone.
  Everything else about them is unchanged - items rebuilt per opening, elements pooled, a disabled
  item shown rather than dropped - plus one addition: `ContextMenuItem.Destructive` draws a row as
  the red one, which the level browser's Delete uses.
- **`ContextMenuAnchor` is a snapshot, and that is a correctness rule.** It carries the press
  in panel space (where to draw) and in the opening surface's own space (what to act on), captured
  once at the press. The editor keeps running under an open menu - the level plays, so the camera
  moves; a timeline scrolls - so resolving "here" when the item is finally clicked would create the
  object somewhere the author never pointed. The surface converts, since only it holds the camera or
  the scrollers; the menu never interprets it. `Services.Shared`'s `AnchoredPopupLayoutMath` (moved
  out of this folder once `Services.Root`'s hint tooltip needed the same placement, and Root sits
  BELOW this assembly; tests moved with it to `Services.Shared.Tests`) then flips the menu at a
  screen edge rather than sliding it, so no item ends up under the cursor that opened it.
- **A timeline's menu belongs to EMPTY SPACE only.** A press landing on a clip, a keyframe or a beat
  segment opens nothing at all (`BaseTimelineView.OpenContextMenu` asks `IsOverItem` →
  `TimelineItemsDrawer.TryGetItemAt` and returns). Items there are drag targets first - moved,
  trimmed, slipped, bladed - and a menu competing for the same press competes with the gesture the
  author came for. **Timeline items have no hold gesture either, for the same reason**: a finger
  resting on a clip before it moves is the beginning of a drag, not a command, and the hold that used
  to live there (multi-select, then briefly a menu) additionally had to swallow the click that
  follows it to avoid undoing itself. The hierarchy keeps its hold - a row is not draggable.
- **Right-clicking a keyframe no longer deletes it.** Local/Events used to remove it outright, with
  no confirmation and no affordance; Delete now goes through the selection, like every other delete.
- **One selection control, everywhere** (`Services/SelectionSummaryService`). The toolbar's
  `multi-select-status`, the viewport menu, the level timeline's menu and every hierarchy row's menu
  show the SAME label - `Select (N)` or `No Selection`, never "Multi select" - and run the SAME
  action: with something selected it drops the selection, with nothing selected it starts multi-select
  mode. Mode shows as the control's checked state, not in its text. Two consequences: the button stays
  enabled with an empty selection (that is when it starts the mode), and multi-select always starts
  from an empty selection - extending a set picked under different rules reads as the next click
  having selected more than it touched. It lives in its own service because it needs every selection
  service, which `MultiSelectModeService` deliberately cannot take (see its own header).

## Utils/

static helpers: `AngleUnits` (radians↔display-unit conversion, only at the UI
  boundary), `GizmosMath`/`GizmosShapeFactory` (see "Viewport gizmos" in `Docs/Editor/VIEWPORT_OVERLAYS.md`),
  **`EditorInputRoles`** (the editor's ONE input-ownership table - see its own section above;
  covered by `Tests/EditorInputRolesTests`), `ViewportPointerRoles` (the three-flag result that table
  hands the viewport - data only, no logic),
  **`EditorContextMenuItems`** (one row built out of a registered `EditorCommand` - the item type
  itself is `Services.Shared`'s now, and `EditorCommandRegistry` could not follow it down there),
  `GridMath` (the viewport grid's virtualization, its decade resolution and its half-cell snap step,
  pure, `Tests/GridMathTests`),
  **`TimelineToolShortcuts`** (which timeline a tool shortcut reaches and whether it can answer -
  the tool is global, the set of tools is per timeline, and a press the active tab cannot honour does
  NOTHING rather than falling back onto Selection, which would overwrite the tool chosen for another
  tab. `Tests/TimelineToolShortcutsTests`),
  **`PrefabTintRules`** (the one answer three timelines draw in the prefab tint: which ids in a scope
  came from a template - `CollectPrefabSourced`, each placement plus everything it materialized - and
  whether one track of one object still reads exactly what its template says - `IsTrackInherited`.
  **The tint means INHERITED, not overridden**, and it drops the moment an override lands. A
  placement's OWN seven tracks are in scope for that now: since `Prefab.Root` exists they are written
  from the template on every resync, so "it is a placement, therefore inherited" went on tinting a
  placement the author had already dragged. Nested placements need nothing extra - one inside a
  template is an ordinary entry in that template's `Objects`. `Tests/PrefabTintRulesTests`),
  **`TimelineCollapseRules`** (which rows a FOLD takes away, beside `PrefabTintRules` and written
  the same way - pure, over `IObjectScope`, testable in EditMode. `CollectHidden`: an object is
  hidden when any ANCESTOR is folded, never by its own state. `CollectParents`/`HasChildren`: what
  gets an arrow, which is the same question as what folding would actually hide. `ExpandAncestors`:
  what a reveal runs so Ping still reaches an object inside a fold. **A placement needs no special
  case** - a materialized child's `ParentObjectId` points at it, so one ancestor walk answers
  prefabs, nested prefabs and plain parenting alike; reading `placement.ObjectIds` would answer one
  level deep. Parents resolve through `ObjectScopeExtensions.TryGetObject`, which is what makes a
  template's root a parent at all, and an unset `ParentObjectId` is NOT resolved to that root -
  one interpretation, matching `FrameSpanFitMath`'s. **The early-out is over the MASK, not a bool**
  - `EffectiveMask == All && ExceptionCount == 0` - since a mode missing one bit folds every object
  of that kind while no exception has ever been written; there is deliberately no matching early-out
  for an EMPTY mask, because a root has no parent and so is hidden by nothing, and telling the roots
  from the rest still takes the walk. `IsExpandedRow` is where the three surfaces that hold an id and
  nothing else - the fold glyph, the fold tint, the double-click - resolve a row's KIND, since the
  base answer is per kind now. `Tests/TimelineCollapseRulesTests`),
  `KeyTrackModificationFields` (`(KeyTrack, RectObject)` → the `ModificationFields` id the matching
  `OpKeyXxx` declares as its `ModificationField`; lets `LocalTimelineView` ask "does this track carry
  a per-instance override?" via `ModificationRecorder.TryFind` without renting a pooled operation
  just to read a constant off it - returns `None` for the two audio tracks, which aren't
  `RectObject`-scoped. **It takes the object**: Colour is two declarations sharing one wire key, so
  it is two ids and the answer depends on which type is bound), `ShapePreviewUtils` (resolve a `ShapeId` to triangles for preview - applies NO offset of its own,
  and both tiers are dictionary lookups now: it used to linear-scan the 78 game-defined presets,
  which does not survive 497),
  `ShapePivotPresetFactory` (the "pivot on this form's centre of mass" buttons the Pivot field's
  `AlignmentPresetsView` shows - it lives here rather than beside that view because only this
  assembly can reach `ShapePreviewCanvas`, and drawing the real shape is what removed the last
  reference to the deleted preset atlas),
  **`InspectorRowActions`** (the `?`+reset pair every inspector field row ends with, and the
  `MoveActionsIntoHeader` trick a group's own pair needs - a uxml child of a `<ui:Foldout>` lands in
  its CONTENT, and a button inside the header `Toggle` is fired by that Toggle, so the row is
  authored in the content and reparented onto the Foldout, where `Style.uss`' `.foldout-actions`
  lays it over the right end of the 54px header band. Three entry points because the two inspectors
  build rows in opposite ways - `Wrap` makes a row, `AttachTo` extends one that exists, `WrapField`
  wraps one already placed by markup, moving the `inspector-fields` gutter onto the new row so the
  panel keeps one gutter rather than two. A captioned block - a `text1` Label directly above the
  value - puts the pair on the CAPTION line instead, and the row built for that holds the caption
  itself: the builders therefore append through the private `AppendPair`, never back through
  `AttachTo`, which would resolve the same caption again and recurse until the stack ended,
  `InspectorRowActionsTests` pins it),
  `EditorExtensions` (`LevelEditor.Execute/Undo/Redo` overloads taking `GameData` directly, and the
  entry point that pins `TargetScope`/`TargetCounter` on an operation before its first `Execute` -
  see `Assets/Code/GameEditor/Base/CLAUDE.md`, "Prefab Mode / `TargetScope`"), `KeyOperationTypes` (`KeyTrack`
  → structural `OpKeyXxx` `Type`, for the 12 object value tracks), `AudioKeyOperationTypes` (same,
  for the 2 audio tracks), `LevelKeyOperationTypes`/`LevelKeyValueOperationTypes` (same, for the 27
  level-global event tracks - structural vs. in-place-value-edit respectively),
  `GeneratorFormBuilder`/`GeneratorTextService` (the generator system's UI half - see
  `Docs/Editor/GENERATORS.md`), `PanelLayoutMath` (the editor panel frame's share math, and the whole reason
  `EditorPanelsService`'s sizing is testable at all), `PanelTabMath` (its counterpart for which tab
  survives a tab going unavailable - see `Docs/Editor/PANELS.md`), `ThemeDisplayUtils`
  (`Exists(gameData, themeId)` checked against the runtime `GameData.LevelState.Themes.Matrices`;
  `TryGetName(...)` is a separate best-effort lookup against game-defined/user-defined resources - a
  theme can `Exist` without a resolvable name; a past bug gated existence on the name lookup, making
  every game-defined theme read as "not found" - don't reintroduce that coupling).
  `UIFocusUtils` (which guards polled shortcuts like Delete/Space/Ctrl+C from firing while a text
  field has focus) **moved to `Services.Shared/Utils/`** when the shortcut service did - it is
  `BH.Services.Shared.Utils` now, not this assembly's.
  - **`LocalTracks` / `EventTracks`** are the clipboard's track-access pair, and they read the SDK
    MODEL rather than `LevelState` - that is what separates them from `EventsTimelineView`'s own
    `CollectFrames`, whose branches answer "what frames exist" for drawing. A copy needs the authored
    keyframe object itself, and only the model has one. `LocalTracks` covers the 12 per-object tracks
    plus an audio track's 2 (the SDK's own `ObjectTracks` covers the same properties but exposes only
    frames, which is all a frame-level modifier needs, and keys off `ObjectTrackMask` rather than this
    assembly's `KeyTrack`); `EventTracks` covers the 27 level-global ones. Adding an animatable field
    or an event track means touching these alongside `KeyOperationTypes`/`LevelKeyOperationTypes` and
    their `*Value` twins - the same "one track, several tables" bookkeeping that family already carries.
  - **`EditorFrameUtils`** owns the one place that decides which coordinate system the playhead is
    read in: local to the active placement while the Prefab tab is up, the template's own first
    frame when Prefab Mode was opened without a placement, global everywhere else. Both
    "create an object here" (`EditorView`) and "paste here" (`ClipboardService`) need that same
    answer, which is why it is not re-derived per caller.
  - **`KeyOperationTypes.GetValue`/`AudioKeyOperationTypes.GetValue` now mirror their `GetStructural`
    twins one-for-one.** They used to cover only the tracks gizmos drag; a paste adds a keyframe with
    the structural operation and then writes the copied payload with the value one, so every track
    a selection can hold has to be reachable.
