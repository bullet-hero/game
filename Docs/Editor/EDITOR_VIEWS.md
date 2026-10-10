# Editor views: design facts

The decisions behind individual editor views and controls (`Assets/Code/Services/GameEditor/Views`,
`ViewsUnmanaged`, `UI`) that the code cannot say by itself. Panels and their lifecycle are in
`PANELS.md`; the per-folder `CLAUDE.md` files carry the registration traps.

## Scrub fields (`UI/`)

- **UI Toolkit's own drag math is wrong for a small range and cannot be configured.** An
  `IntegerField` label dragger asks `UIUtils.CalculateIntDragSensitivity` for a step per point, and
  that bottoms out at 1 for every value small enough to matter, so `Layer` moved a whole draw-order
  band per pixel. `DragScaledIntegerField` re-declares `IValueField<int>` instead of overriding a
  method: the delta is applied by `IntegerField`'s private input element, and `FieldMouseDragger`
  holds its target as an `IValueField<int>`, so the dragger calls the re-declared members (on a mouse
  and on a finger alike - the dragger is pointer-driven).
- **A scale below 1 needs the remainder.** Unity rounds each move's step independently, so scaling
  the delta rounds a slow drag's every move to zero and a fast one's to two. The travel is
  accumulated in points and the value derived from the total, which also makes the drag reversible.
- **The mouse dragger is installed only where there is a mouse** (`PointerScrubService.IsMobile`). A
  touch also sends compatibility mouse events, so the dragger starts from a finger, takes the mouse
  capture and never receives the `MouseUp` (the label's pointer scrub owns the touch); it then
  swallows every later touch on the screen.
- **`FrameLabelField`**: `startValue` is unread - deriving the sensitivity from it made the field skip
  frames deeper into a level (`FrameScrubMath`); the framerate is the only input, read per move.
  The level's end is a ceiling applied inside the field (a stroke past it would keep accumulating),
  with `PlayerService` as the authority. Frame changes both by drag and by the per-Tick mirror of the
  playhead; only the drag may write the clock back, because a frame is a SNAPPED time and writing it
  back loses ~11% of real time at 60 fps (audio desync).
- **The field addresses a cell and shows a clock.** `value` is the frame (what a drag moves, what
  `FrameEdited` reports); the text is the level's own clock, which playback runs continuously between
  cells. Spelling the text from `value` froze the readout in 16 ms steps, most visibly at speed 0.1.
  The transport readout ignores the author's time format on purpose (time and frame at once, fixed
  width so a growing number does not move the toolbar).

## Tooltip shortcuts (`EditorTooltipShortcuts`)

One table, read once per hover by `TooltipRouter` through `TooltipShortcutRegistry`, and NOT derived
from `EditorCommandRegistry`. A command is an action the palette runs (several have no button, e.g.
`cmd_editor_add-rect`); a button is a place on screen (the panel handles and timeline tools run no
registered command). Joining them would need an element name for every command and a command for
every button. It is keyed by element name, so one row covers every copy of a control (the timeline
toolbar is authored five times in `EditorScreen.uxml` plus once in the beat window), which is why
`BaseTimelineView` takes no part. A tooltip naming the wrong key is worse than none: Flatten Prefab
has no shortcut, and Ctrl+G is Pack, its inverse.

## Frame span block (`FrameSpanView`)

- **Shown numbers are local to the parent span** (an object's parent, or the scope's timeline for a
  root), through `FrameSpan.ToLocalFrame`/`ToGlobalFrame`; a bare subtraction is off by `MinFrame`
  (a root object authored at 100 would read 99). The stored span stays absolute.
- **An anchor never makes a field read-only.** Typing into an anchored field applies at once and
  unticks the anchor. Ticking remembers where the edge WAS and unticking restores it. That memory
  survives a rebind of the SAME owner only: ticking executes an operation and the inspector rebinds
  off `LevelEditor.AnyApplied`, so a memory cleared by every `Bind` would be gone before the author
  unticks. The model has nowhere to keep it (two ints and the anchor bits), so the view keys it by
  owner. Capture happens on the off -> on transition only; a re-tick would read the parent's edge
  back and overwrite the only copy.
- **An anchored edge shows the parent's edge** (`FrameSpanFitMath.ResolveAnchors`), resolved on read,
  never written back: shrinking a parent from 600 to 120 left an anchored child reading 600 while
  playback fitted it to 120. Unanchored edges keep the authored number - an overhang is legal data
  that never plays, and the brief line says so.
- **Duration** has no anchor of its own: it moves the free edge, preferring the end; with both pinned
  the typed value wins and the end unpins. End is disabled together with Duration (one number seen
  from either side). In a multi-selection each field decides its own mixed state, since the three
  are derived: typing Start keeps every object's length, typing End does not.
- **Anchoring fires on the move, not on the state.** Forcing it on the state makes the Start toggle
  impossible to untick - it re-ticks itself inside the emit that cleared it.
- **Every edit goes through four public write methods**, not the field callbacks: UI Toolkit raises a
  `ChangeEvent` only for an attached control, so otherwise the write path is untestable (the same
  reason `GeneratorFormBuilder` routes writes through `GeneratorForm.Write`). Fields are resolved
  with hand-built fallbacks for the same reason. The template is positioned by nesting; a flex-grow
  1:2 split with `flex-basis: 0` collapsed the block to zero width.

## Adoption of unmanaged views (`EditorView.InitializeImpl`)

- **An unmanaged view runs `InitializeImpl` only when a parent `AddChild`s it.** `View.Show` does not
  require initialization, so a view nobody adopted still OPENS - empty (its toggles and wiring are
  built in that method), with a dead close button and backdrop, Escape the only way out. This is how
  `ExpansionMaskView` failed, and it applies to `InteropReportView` (opened from views that are not
  `ViewParent`s) and `UnsavedChangesView` (held by no field here: `UnsavedChangesGuard` opens it for
  seven operations across all three screens; the element lives in `EditorRoot.uxml`).
- **`ContextMenuView` and `DangerousActionView` must NOT be adopted.** Both are app-wide (`RootScope`,
  the panel's overlay host) and run their own `InitializeImpl` through `IInitializable`.
  `ViewParent.DisposeImpl` calls `ClearChildren`, so an adopting parent disposes them on the way out;
  VContainer dispatches `Initialize` once per session, so the next editor session re-ran
  `InitializeImpl` against already-disposed `CompositeDisposables`, and adding to a disposed
  composite disposes the subscription at once. The menu then opened with a dead backdrop and dead
  items and could not be closed by any press.

## Editor screen behaviours (`EditorView`)

- **Commands.** `RegisterCommands` describes every argument-free action once, so name, availability
  and shortcut are stated in one place for the palette and the context menus (the toolbar keeps its
  own wiring). Anything needing an argument stays out: "Create Rect Here" is the context menu's
  closure over the point it opened on, "Add Rect" is the command. Fold Selection is a Selection
  command (it acts on the selection); the timeline's Collapse All is a View action of one tab and is
  not a command. The selection summary is the one dynamic label (`EditorCommand` takes a `Func`) and
  carries the deselect shortcut because it IS the deselect action. Exit Prefab Mode leaves every
  session (as the viewport status button does); the Prefab tab's Save & Close leaves one level.
- **The Add menu** is one button, not six "+" icons that needed a legend. Its rows are the registered
  commands, so menu, palette and shortcuts cannot name an action differently; Audio is behind a
  separator because it adds a track rather than an object. It is anchored under the button.
  `PlacePrefab` asks for the template first and is ONE undo step: the import (staged by
  `LevelPrefabsService`) plus the placement and materialization, which are one operation because a
  placement's `ObjectId` is minted inside its own Redo (`OpLevelCreatePrefabObject`).
  "Create here" objects are created WITHOUT a parent, unlike the toolbar's: a parented object inherits
  its parent's transform, so the seeded position would stop being the pressed point.
  `GetSelectedParentId` answers for both scopes (the selection is scope-relative; a template's root
  answers like any object) and only when exactly one object is selected.
- **The undo/redo console line is two lookups**: "Undo {0}" is the sentence and the operation's name
  fills the hole (one key per operation would need 216 sentences). The detail is read off the graph
  node BEFORE the step - `Graph.Current` on an undo, its preferred child on a redo - and never by
  asking the operation again, because `Describe`'s numbers are the state the step is changing.
- **Read-only mode** (a history jump) is an affordance, not the gate: `LevelEditor.IsLocked` already
  refuses every write. `buttons` is the one element greyed. The viewport and transport stay live so
  the jump can be watched. It folds into the existing writers (Save via `BusyButtonView`, undo/redo,
  clipboard) because a second writer fights them in both directions.
- **The scrubber's filled half is pinned from code.** `EditorStyle.uss` gives the track and the fill
  one rule with `height`/`min-height`/`max-height` on the same token; only the track takes it.
  `BaseSlider` builds the fill on attach and drives its geometry inline, and `fillElement` is
  internal. The height is read back off the track's resolved height, so `--size-scrubber-bar` stays
  the one authored number. Offsets are pixels: a percentage `top` resolves to zero while `translate`
  resolves against the element, which hung the fill half above the track.
- **Hide viewport tools** is a second button beside Minimize Panels, not a mode of it: that one closes
  the three panels, this one clears the tool stacks off the viewport (what an author framing a shot,
  or a phone with 75 px buttons, wants). What hides is defined by markup position - the two
  absolutely positioned clusters in `input-panel`; the console, the banners, `panel-handles` and the
  transport are untouched. Session-only. The right cluster is hidden AROUND the toggle by hiding
  every sibling on the path from its row to the cluster root: the row is a grandchild of the cluster,
  so skipping it among direct children spared nothing and the button went with its row wrapper.
- **The player-input notice** shows only where a finger is what was taken (the rule is
  `ViewportPointerRoles`, platform-independent), asked per change since a keyboard attaches at runtime.
- **Play/pause** is polled against `Keyboard.current`, not routed through UI Toolkit focus (a space
  typed into a rename would toggle play); that also keeps a pad's dash button (`GamepadDriver
  .DashButtons`) and the XR binding out. The time label's context menu sets the rulers' format, not
  its own (always timecode plus frames); it uses the secondary press since the left button is a tap
  (numeric input) and a drag (scrub).
- **Multi-select status rules live in the view** because `MultiSelectModeService` must depend on
  nothing that reaches a selection service (VContainer would close a cycle through
  `EditorInputCameraService`). Entering Prefab Mode does not exit the mode: `PrefabModeService` clears
  the selection on every push and pop and `OnAnySelectionChanged` leaves the mode once empty. The
  button is disabled with nothing selected, polled from `Tick` (checked follows Ctrl) and written only
  on change, since a text write costs layout plus text shaping.
- **The 8 `gizmos-*` buttons are a radio group** (`gizmos-selection` = `GizmosMode.None`), not a
  `ButtonMaskGroupWrapper` (independent toggles); `gizmos-magnet` is separate.

## Level Settings and Editor Settings screens

- Library refreshes use one `AsyncRunner` per service: a `Fetch` clears its list and appends across
  awaits, so two overlapping runs interleave into duplicates. They are not gated on the busy slot
  (they read `resources/`, never the level's folder).
- `LevelSettingsView.DetachWhenHidden` is on for cost (`Docs/Plans/UI_PANEL_COST_PLAN.md`); the
  History tab's `RefreshTimes` scheduled item pauses with it.
- Read-only greys `buttons` only; the open tab stays enabled so the History tab's Cancel is reachable.
- A level need not have a folder: a shipped level is read through URIs and has a NULL
  `LevelDirectory`. Open Level Folder logs one line and stops, because a throw inside a `ClickEvent`
  callback is swallowed into "the button does nothing".
- Quit asks with all three answers; unlike Play, Discard really throws the edits away.

## UI Toolkit helpers with a reason (`UIElementsExtensions`)

- **`SubscribeBackdropClose` listens to PointerDown, not click.** A modal's root is its dim backdrop:
  every modal here is an absolutely positioned full-screen element with one translucent background
  and the window as its only child, so "the press landed on the backdrop" is `target == root`. UI
  Toolkit sends a `ClickEvent` to the COMMON ANCESTOR of where the press went down and came up, so a
  drag that starts on a handle inside the window (a curve point, a gradient stop, a slider) and ends
  past its edge would resolve to the backdrop and close the modal mid-edit.
- **`IsDisplayedInHierarchy` walks the chain.** UI Toolkit resolves `display:none` by skipping the whole
  subtree, so a hidden ancestor leaves every descendant's own `resolvedStyle.display` at Flex and its
  layout at whatever it was before it hid. Reading either on the element itself reports "visible" for a
  subtree that is not laid out - exactly the case per-frame work wants to skip.

## Viewport input and framing (`EditorInputCameraView`)

- **Mouse roles are a hard split** (`Utils/EditorInputRoles`). Left is the primary button, so all
  author work lives on it: grabbing a gizmo handle, panning by dragging, selecting by clicking
  (within `ClickTolerance`). Middle also pans. Right does nothing here because it steers the preview
  AVATAR: KeyboardMouse Absolute mode reads the mouse straight off the Input System, and
  `EditorAvatarService` points it at the secondary button while this screen is up
  (`ControlService.OverrideHoldButton`). A finger has no second button, so it takes turns with the
  avatar: while the preview player exists, `SetAvatarOwnsTouch` leaves every touch with no role. When
  ownership changes in the middle of a gesture the running touches are ENDED properly, the up event
  first, so `GizmosInputService` commits exactly as on a real release; flipping the flag alone would
  leave the camera panning under a touch nobody listens to and a gizmo drag waiting for a `PointerUp`.
- **A button with no role is asked about BEFORE the duplicate check.** Every mouse button shares ONE
  `pointerId`, so a role-less button taking the slot would make the next press read as "already in
  entries": holding the steering button would disable panning, selecting and gizmos. Asked first for
  the mirror reason too: pressing it WHILE panning is an ordinary two-handed gesture. The secondary
  button is therefore watched by its own gesture, outside the pointer state machine.
- **A click is a tolerance, not `IsDragging`**, which any one pixel of movement sets: the button that
  selects also pans, so a click that twitched must still be a click. A claimed pointer (a gizmo drag)
  never fires `OnClick`. A modifier-click also ENTERS multi-select, as in the timelines and the
  hierarchy; otherwise a Ctrl-click built a selection the toolbar's mode never learned about.
- **A hold is the finger's secondary press** and opens the context menu (multi-select is one of its
  items, `EditorInputRoles.ResolveHold`); the press is still consumed so the release does not also
  select. One shared scheduled item, since only a single-pointer press can be a hold.
- **Framing** (`FocusRect`, see the folder `CLAUDE.md`): a target is CONTAINED, never fitted by the
  shorter axis, because the game camera letterboxes into the level's authored aspect and anything
  less than the whole camera rect on screen shows the author less than the player sees (a
  `ScreenLimit` of None makes the two answers identical, which hid the difference).
  An object is framed with a MARGIN so its own selection border is not cropped; the camera rect takes
  none, being a boundary judged by eye. The clamp is the one every pan and pinch obeys
  (`ValueRules.MinZoom` is 0, so a zero-size camera or object is ordinary data), and the off-centre
  offset is measured against the half-size that survived it.

## Creating and opening levels

- **Create (`EditorCreateLevelView`).** Every Level-kind generator is a preset with a
  reflection-built form; nothing on the screen knows a generator by name. The file-format dropdowns
  describe how the level is WRITTEN, start on `GameEditorSettings.Serialization.LevelMode` and stay
  overridable for this creation. Creating takes the busy slot, so the button greys during any
  write; availability is handed to `BusyButtonView` because two writers of it overwrite each other.
- **The audio input is the host half of `GeneratorRequirements.ExternalAnalysis`.** The song's length
  is read AT PICK TIME from its container header (`AudioDurationReader`: a few reads for .ogg and
  .wav, nothing for .mp3, whose exact length needs a frame-by-frame walk; 0 reaches the generator as
  "unknown" and it uses its default - a deliberate trade). It cannot wait for creation: by then a
  staged file has moved and a `content://` document has no path.
- **A picked song is STAGED when the path is not real.** `gen_level_audio_file` keeps an
  `AbsolutePath` resource, which a `content://` document cannot be (the `ACTION_OPEN_DOCUMENT` grant
  lasts until the device restarts), so the bytes are copied to the OS cache at once and
  `CommitStagedAudio` moves them into the level's folder as a `LevelPath` resource after the folder
  exists (the cache is clearable). The LEVEL is repointed, not the parameters: a generator copies the
  path by value into a `ResourceKey` and `meta` is born inside Create. The sweep walks every audio
  resource, so any generator that stages a file is covered. Rewriting only the parameters left the
  level pointing at a deleted cache file, and on Android the song never loaded with no error
  anywhere, since a missing resource is ordinary data. Files move BEFORE the level loads.
- **The archive import takes ONE file or folder, read whole.** Its passphrase is not a generator
  parameter: parameters are what a PRESET serializes, i.e. a password on disk. A protected archive is
  answered by ASKING (the reader tells "none typed" from "wrong"), and the same file is re-read on the
  next press without reopening the picker. An imported placement has a `PrefabId` and an EMPTY id
  table (the SDK writes placements, Core materializes them), so `MaterializeImportedPrefabs` runs
  with `syncLevelState` false, as no `LevelState` exists yet. The interop report is ONE console line
  saying there is something to look at plus the window: a line per note reads as chatter.
- **Open (`EditorLevelsView`).** It shares `LevelBrowser.uxml`/`LevelBrowserView` with the menu; the
  differences are the busy gate, the unsaved-changes guard and what a row means. Order in
  `LoadLevel`: a NEWER level is refused first, off metadata alone (no copy this build writes would
  keep what it cannot read); a shipped level is offered as a copy BEFORE the unsaved guard, since it
  must precede `EnsurePassphrase` (a copy asks for no password) and two back-to-back modals are
  wrong; the passphrase is asked before the load and cached, so everything downstream is unaware
  (declined: the browser is as it was; WRONG: forgotten, so the next click asks again).
- **Copy.** Nothing is written until the answer is in, and for Copy-and-open the unsaved guard has
  agreed: `CreateLevelAsync` returns silently on a taken busy slot, so writing the media first would
  leave resources with no `level.*`. The slot is NOT taken around Copy-and-open (`TryEnter` is not
  reentrant); Copy-only writes its documents directly and holds it. Copy-and-open is listed first
  because an author who reached for a builtin level in the editor wanted to edit it.
- **Delete.** The open level is excluded (disposing it is what Level Settings > Dangerous Zone does
  via `EditorService`); the row stays visible and greyed. "Open" is asked per menu opening from the
  session, since `GameData.MetaInfo` outlives the editor scope (`EditorService.HasOpenLevel`). No
  unsaved guard and no passphrase: a protected level whose password is lost must still be removable.
- **Rescan, not fetch.** `Rescan` drops the cache first because `LevelsExplorer.Fetch` only ADDS (a
  deleted folder stays listed); it is `Clear(MetaInfo)`, which keeps the held level's meta so nothing
  on screen points at a disposed texture. It runs whenever the panel opens: levels here are the ones
  being edited, and saving under a new name, copying, importing or deleting elsewhere would not show
  in a fetch. The whole browser follows the busy slot (no button to grey; a silent refusal reads as a
  stopped browser). `--editor --level x` lands here because opening for EDITING goes through
  `EditorService`.
- **Play (`EditorLevelView`)** asks with TWO answers: the trip back from Game re-reads the level from
  disk, so a Discard would take the work at the return. Nothing saves after the guard: it returns
  true when it saved or there was nothing to save, and the round trip needs the file to match memory.

## Clipboard modal, community links, small views

- **`ClipboardView`** shows results here as well as in the console, because it is the one place the
  clipboard's own state is on screen; the colours are inline (Rule 6 forbids editing existing sheets).
  Deserialize fills the BUFFERS and nothing else: where a section lands depends on the playhead and
  the active scope, so an import that also pasted wrote into the level at whatever moment a button was
  pressed. The system clipboard holds whatever was last copied anywhere, so "not our JSON" is the
  ordinary case and reports.
- **`CommunityView`**: which links exist is `BuildSpecService`'s answer from the spec asset the build
  carries (a `#if` in the UI would make every next screen repeat it); an empty url is skipped; it
  rebuilds on a language change because `CommunityLinkAsset.UrlFor` differs per language.
- **`CopyLevelView`**: nothing is destructive, so none of its answers is the red one (unlike
  `UnsavedChangesView`); labels are `runtime-text` since the title names the level; no inline offsets
  in the markup (a percent inset is one aspect ratio's layout, `EditorSettingsStyle.uss`).
- **`ExpansionMaskView`** edits a SETTING, not view state: `DebounceSave` plus
  `GameData.SettingsChanged` (which reaches `ExpansionService`, the exception reset and the repaint).
  No Apply button; the same mask is editable in Settings > Game Editor > Interface through the same
  `EnumMaskEditor`, and neither is the master.
- **`AuthorsEditorView` teardown touches only subscriptions, never the tree**: a screen's
  `PanelRenderer` can release its elements BEFORE the owning container is disposed (Play-mode exit
  destroys both in an undefined order), and a hierarchy write then throws and aborts VContainer's
  whole dispose chain, so the scope's player-loop items keep ticking against dead services.
- **`BeatWindowView`**: a segment's span block has no anchors (no parent) and no override slot (level
  data is never part of a prefab). `T` is a window gesture, not a global one. A segment created at the
  playhead starts at the first free frame past any segment covering it, and runs to the next one.
  Its fields disable in read-only mode: a field that accepts a number and drops it is worse than one
  that will not take it. The window detaches while hidden (`Docs/Plans/UI_PANEL_COST_PLAN.md`).

## Colour wheel (`ColorWheelView`)

- **Rendering.** The ring and the square are each ONE vertex-coloured mesh (`MeshGenerationContext
  .Allocate`), not `Painter2D` fills: `Painter2D` has no gradient fill, and many independently filled
  wedges/cells leave visible seams where each shape's anti-aliased edge fails to blend with its
  neighbour's. Shared vertices between adjacent cells make one continuous surface. Only the two pointer
  indicators use `Painter2D` (the ring's is always a white outline; the square's switches white/black at
  Value == 0.5 so it stays visible on dark and light picks).
- **Two constructors.** `(VisualTreeAsset, bool)` clones its own template into itself and IS the on-screen
  element (`Color3ValueView`/`Color4ValueView`). `(VisualElement, bool)` binds onto markup that already
  sits elsewhere (`ThemeEditorView`'s `theme-editor-wheel-container`, filled by a UXML `<ui:Instance>`)
  and is then a pure behaviour controller, never added to the tree. `Color3ValueView` ignores `.a`
  (`includeAlpha: false` pins it to 1); `Color4ValueView` uses the full RGBA.
- **A drag is one edit, not sixty.** `ColorChanged` fires on every pointer move and slider tick, which a
  live preview wants and an undo step must not get (one pass around the hue ring used to leave a history
  step per frame). `ColorCommitted` carries the same value once the author stops: a consumer that
  previews subscribes to the first, one that turns a change into an operation to the second. "Stopped"
  is a pointer-up for the wheel and a short settle timer (`CommitSettleMs`) for the sliders, which have
  no release that reaches the view; a drag schedules nothing. The timer runs on the ROOT element,
  because in bind mode the instance is never in the tree and its own scheduler would not tick.

## Frame hierarchy tree (`FrameHierarchyView`)

The fold/expansion model, the drag-reparent rules, the inframes preference, the row sizing and the
signature-gated rebuild are in `ViewsUnmanaged/CLAUDE.md`. What is not:

- **Rows and bindings.** One `Row` per recycled element, created on its first bind and kept in
  `userData`: the lookups and the change-handler registration are per-ELEMENT work, bind/unbind run
  per REBIND. The handler reads its target off the `Row`, so it registers once and never holds a stale
  `ObjectId`. The CHECKBOX's `userData` is the source of truth, because a second registration on one
  element would toggle two objects per click. The tree's own `ScrollView` cannot carry the
  `scrollview1` class from UXML (a `TreeView` builds it), so the class is added in code instead of
  forking the scrollbar's look into `FrameHierarchyStyle.uss`.
- **A valid id is not a promise the model still holds it.** Rows come from `LevelFrameState` (a
  snapshot of the last simulate) while the checkbox reads the live `LevelState`; deleting an object
  removes it from the scope at once but leaves it in the frame until the next simulated frame, and a
  paused editor may not produce one. Overlay services (marching ants, gizmo handles, grid, collider
  fills) and the avatar create and destroy inframe objects on their own `Tick`, so any UI event in
  that window reads an absent id (`Key: ObjectId=-1317 is not present` came from an Active toggle
  during playback). Absence is ordinary data: the row is bound like the camera/player/inframe rows,
  and the signature folds in a sentinel so a vanished object hashes differently from a never-present
  one.
- **The signature is FNV-1a, 64-bit** (a collision is silent: the tree would keep the previous
  frame's composition) over exactly what `UpdateFramePrePass`/`UpdateFramePass` read, in that order.
  It hashes the RAW order, which is deliberately conservative now that `SortRows` imposes the display
  order (`FrameHierarchyOrder`): the query can return the same objects in another order, which
  rebuilds into an identical tree. Order independence would need `Layer` folded in, which every layer
  edit already invalidates through `LevelEditor.AnyApplied`. A language change forces a rebuild too:
  the camera row's name is the one string-table text.
- **The camera's ROW id is `int.MinValue`.** UI Toolkit reserves -1 as "no parent" (`BaseTreeViewController`
  walks `GetParentId` up to -1 to measure depth) and `ObjectId.Camera` is -1, so every child of the
  camera measured at depth zero and drew flush with it. `LocalPlayer` (-2), `PrefabRoot` (-3) and the
  inframe ids do not collide. The format owns `ObjectId`, so the row id moves, to a value no id can
  reach; both directions live in the view so the two cannot be swapped. For the same reason "step
  out to the parent" on a folded row finds the parent by INDENTATION, not by id.
- **Indent.** Unity's indent is switched off in the sheet (`.unity-tree-view__item-indents`): the
  `TreeView` writes the indent elements' width inline from `--unity-tree-view-indent`, so a USS rule
  such as `width: 20px` is silently outranked and a child lined up flush with its parent. `UpdateNesting`
  sets arrow and indent together (either alone gave no visible nesting) and keeps a leaf's arrow slot.
- **Selection.** The tree is a LEVEL surface, but the selection is scope-relative: inside Prefab Mode
  it holds the open template's ids, so the view neither reads nor writes it
  (`SelectionApplies`) - reading would light whichever row shares the number, writing would put a
  level id in a template set. `_suppressSelectionSync` guards `OnSelectedIndexesChanged` against the
  view's own mutations (`AddToSelectionById` and friends raise `selectedIndicesChanged`
  synchronously like a click). `SetRootItems` resets the tree's selection and fires
  `selectedIndicesChanged([])` once; unsuppressed that deselects the real selection in
  `SelectionService` (reproducibly after the first Size keyframe on a Text object), so it is
  suppressed and the visual selection resynced from the service. A keyboard move is deliberately NOT
  suppressed - it is a selection change like a click. `OnFocusOut` clears only the tree's own highlight
  and never flows into `Deselect`, or clicking any unrelated UI would deselect everything; focus
  moving INSIDE the tab (arrow stepping, a row's Active checkbox) is not a loss.
- **Multi-select.** Ctrl is the only way in. The tree's own Shift range-select is swallowed on the
  way DOWN (`SuppressRangeSelect`): this editor has no range select, a key meaning "toggle this one"
  in five places and "take everything between" in a sixth is worse, and Shift also dashes the preview
  avatar. Undoing the range afterwards would show it for a frame and fight the tree's anchor. In the
  mode a plain click (reported as "exactly this row") is a toggle, gated on `IsMultiSelectNow` so
  releasing Ctrl under `MultiSelectRequiresHold` gives a replacing click again.
- **Keyboard.** The rows are focusable (a `TreeView` takes no focus from a click, and without it the
  Root `KeyDownEvent` handler is off the event path). `EditorScope` disables focus navigation for the
  whole editor panel (`UIFocusUtils.DisableFocusNavigation` swallows `NavigationMoveEvent`), so all
  four arrows are handled here, which also lets left/right mean fold/unfold. Focus follows the
  selection because rows are recycled elements: the focused one can scroll away and be rebound to
  another object, taking the keyboard with it.
- **Reveal** (`SelectionRevealService`, a selection made elsewhere) scrolls the tree where it stands
  and never switches a panel or tab. Three things must hold at once: the panel is up (a hidden
  subtree's `ScrollToItem` lands on a frozen layout), the tree holds a row for the object (it is
  rebuilt per frame) and the index resolves; the request is kept until it can run. The registry is
  read with `TryGetValue`, never the indexer: a timeline can select an object outside the frame shown.
- **Expansion restore cost.** The two END rungs cost O(exceptions): the tree returns from
  `SetRootItems` collapsed, so only the unfolded handful is touched (Expanded pays one `ExpandAll`
  first). PARTIAL has no single `ExpandAll` to start from (the base differs per kind) and asks every
  registered row, which is fine for one panel's rows but not for the 19k objects a level timeline
  folds. Every call passes `refresh: false`; the caller's one `RefreshItems` covers it.
- **The row context menu** carries the one selection control every surface has
  (`SelectionSummaryService`), present only when it would do something; "Fold in Timeline" only while
  the two surfaces are NOT synced and only on an object something hangs off. A placement and its
  materialized children cannot be packed (`PrefabPackService.CanPack`) and already belong to a
  template, so the row offers them the way into Prefab Mode instead. Both ways in are a hold on
  touch and the secondary button on a mouse (`EditorInputRoles`), recorded trickle-down so the drag
  candidate exists before the tree's own selection handling runs.

## Resource tabs and canvases (`ViewsUnmanaged/Resources`)

- **Pooled rows.** Every list is a `ListView` over a snapshot (`Level.Resources.Textures` is an
  unordered `Dictionary`, `ListView` needs an `IList`). Click and change handlers are wired ONCE per
  pooled element in `MakeItem` and read their target from `userData`; `BindItem` only repoints. State
  that belongs to a resource (the expanded set in `LevelTexturesView`) is held BY RESOURCE, never by
  element, because a recycled `Foldout` shows whichever resource it currently serves. Per-row
  tooltips and labels are set from code for the same reason (markup would describe whichever
  resource the pooled element shows). `UnbindItem` runs for every pooled element when the panel hides,
  bound or not, so nothing there may assume a resource.
- **The URI-type dropdown** is a `LocalizedEnumDropdown` built in code (`choices=` in UXML is CLR
  member names no key can reach); `Undefined` (no answer) and `StreamingAssets` (game content) are
  not choices. It is SEEDED with `LevelPath`, because `Value` starts at `default(TEnum)` = `Undefined`
  while the field itself opens on row 0 (`index="0"`), so Create would be told nothing was picked.
  On Android the browse field holds a `content://` URI, legal for `LevelPath` only:
  `LevelResourcesService.ResolveUri` COPIES that resource into the level folder, so the uri need only
  survive until then; `AbsolutePath` keeps the string and a document grant does not.
- **Reimport and export take the busy slot.** Two unguarded reimport presses ran
  `RemoveUserTexture`/`AddUserTexture` twice over one id (the second Remove hit a gone entry, both
  Adds registered a `BatchMaterialID`). Library export tests for the file BEFORE writing, so two
  presses both pass and write one path twice (and list the entry twice); rows are pooled, so the busy
  slot is the whole guard.
- **Remove asks only when the reference count is not zero** (`ResourceDeleteConfirmView`; zero
  also means "this family cannot be referenced"). Undo restores the resource and its licensing record
  at its index (`ResourceMetaSync`), which is what makes deleting the record safe, but not the imported
  file. A reference-less resource goes straight through: an always-shown dialog is dismissed unread.
- **Texture tab.** Image headers are probed with `HeaderProbeBytes` (33 bytes for a PNG, a few hundred
  for a JPEG's segments). The UV rect is one authored answer, so the four fields share a handler
  sending all four numbers (one history entry), reading the untouched three off the row rather than
  the model (an uncommitted sibling must not revert), clamped to `TextureResourceUV`'s range.
  Wrap dropdowns send the other axis too, read off the MODEL since a pooled control agrees with it
  only after its own bind. "What the image became" is read fresh and synchronously, only for an
  expanded row; a `DirectUrl` resource is never fetched (no web request from a settings row).
- **Detached editors.** The three resource editors (theme, shape, effect) work on a private draft and
  produce one operation on Save. Opened from the Library, `_detachedSave` hands the finished model to
  the opener and the level is never touched; read-only (Workshop) greys Save. The shape editor's undo
  is a local snapshot stack (the graph is a few KB, nothing has reached the level), its active mode
  is `:checked` styled by `btn-check1`, and an empty click with a point selected deselects rather than
  adds.
- **`CurveEditCanvas`.** A tangent handle sits at the Bezier control point itself, so its distance
  from the key IS the weight (unweighted, a third of the segment: `CurveMath`); a side with no
  neighbour has none. Turning "broken" off averages the tangents at once (an imported key can hold
  two slopes). A side newly weighted starts at `CurveMath.DefaultWeight`, the weight at which weighted
  and unweighted segments are the same curve. Handles are hit-tested first, only for the selected key.
- **`GradientEditCanvas`.** Colour and alpha keys are two independent lists, evaluated separately like
  `UnityEngine.Gradient`; `ColorHDR.A` is ignored (a colour key's alpha is never read by Unity, and
  multiplying would double-count). The preview is a plain linear blend whatever the Mode.
- **`ShadowsMidtonesHighlightsCanvas`** reproduces URP's volume-inspector strip: x is luminance
  scaled to `max(highlightsEnd, 1)`, the shadows weight is `1 - smoothstep(shadowsStart, shadowsEnd,
  x)`, the highlights weight is `smoothstep(highlightsStart, highlightsEnd, x)` and the midtones are
  what the two leave (from `ShadowsMidtonesHighlightsCurves.shader`). It is hlsl's `smoothstep` (two
  edges and a sample), NOT `Mathf.SmoothStep`, so it is written out. It only draws - the limits are
  edited in the fields under it. A band the keyframe switched off is dimmed (URP has no such flags).
  `Painter2D` has no blend modes, so the screen-blended fills are translucent ones under the stroke.
- **`ShapePreviewCanvas`.** Every point is measured against `contentRect`, and a canvas filled while
  its panel is hidden is generated at 0x0 (frozen layout): `SearchPickerView.Open` binds every cell
  (497) BEFORE `Show()`. So it repaints on the geometry event and refuses a 0x0 pass, making that
  repaint the only one. It draws ONE path per triangle: batching them into one path leaves holes along
  shared edges (interior edges are traversed twice and antialias against each other). That is not the
  fill rule - the catalogue's winding is uniform (0 of 497 presets mix it, measured off the preset
  asset). The cost is answered by the picker's virtualized grid, which draws the tens a viewport holds.
- **`LibraryBrowserView`** is one class for the four browsers (each kind supplies its row template,
  list element and naming). A row is an ENTRY, not an id: the library and a collection may both offer
  an id and differ, and picking imports THAT entry with its closure (`CollectionImportService`).

## Other tabs

- **Generators (`GeneratorsView`).** Nothing knows a generator by name (registry, form builder,
  `NameKey`). Parameters are kept per generator while the modal lives; the context block (window,
  layer, seed) is not any generator's parameters. The window is bounded by the timeline it writes
  into (`FrameRules.LastFrameOf`; the template's own `FrameDuration` in Prefab Mode): editing Start
  pushes End along, editing End pulls it back, they never cross. An anchor pins an edge as in
  `FrameSpanView` (typing wins and unpins); "Whole Level" is both anchors on, so every consumer keeps
  reading the two fields. The toggles are written BEFORE the single `ClampContext` that reads them. A
  run that adds nothing is refused with the reason (`gen_beat_flash` with no marker in the window); the
  generator says whether empty is normal (`IScopeGenerator.AllowsEmptyRun`), not its `Kind`
  (`gen_capacity_hint` writes something `GeneratorCost` cannot measure). Only Content generators
  group. A dangerous configuration (`mod_content_remover` with Invert or a whole-level window) is
  asked about, not refused, against the context the run will get. Results parent to the scope root,
  not the selection (a batch would inherit that object's transform, layer and lifetime). Escape goes
  through `KeybindingsService.SubscribeCancelWindow`.
- **History tab.** A `ListView` for virtualization: every row owns a `Painter2D` canvas and the
  history holds up to `LevelEditorSettings.OperationGraphLength` of them; `FixedHeight` is
  load-bearing as the lane lines are drawn against the row height. `HistoryGraphCell` is sized
  explicitly (`align-self: stretch` plus a height: with no children, `align-items: center` laid it
  out at zero and nothing drew, and lanes must reach both row edges exactly). Edges are one cubic
  with VERTICAL control points so the bend never overshoots into a neighbouring column (corners read
  as a zigzag at the lane step). A branch dropped for capacity is said out loud, as a cumulative
  count. A slid root is not labelled "Level opened". Refreshes coalesce onto the next frame.
- **Interop report.** The log gets ONE line (count and worst severity), the window the rest. Sorting
  the source once replaced looping severities (the loop ran five times over every issue); ties keep
  the conversion's order, hence an index tie-break (`List<T>.Sort` is not stable). Each finding can
  carry up to 32 places, so rows pool.
- **Level Core tab.** Frame Length and Framerate change the MEANING of every authored frame
  (shrinking strands keyframes, a new rate replays them at another speed), so each carries a sentence
  and a button into the generators modal; the request goes up to `LevelSettingsView`, which closes
  the screen first, as injecting the parent would be a dependency cycle. The seed row changes nothing
  authored; clearing to `LevelRules.NullSeed` is first-class.
- **Dangerous tab.** Format rows live there because rewriting a level in another format deletes the
  file the old one left (`FileLoaderService.SaveEnvelope`); both format buttons write the in-memory
  model, so they ask first (Save writes and clears the dirty flag). Delete takes the id BEFORE the
  delete (it disposes the level and clears the meta), removes statistics and backups AFTER the folder
  (a crash leaves orphans the Settings cleanup sweeps), and checks the busy slot in front of the runner
  while `EditorService.Delete` takes it: `AsyncRunner.CallAsync` cancels the run in flight. Its
  element names must not be `copy-level-*`, which the copy modal over the other settings screen owns
  (both hang off one panel root and this screen is instanced first).
- **Backups tab** lists file names only (newest first): a preview would deserialize every copy. The
  confirmation is a SIBLING declared after the list in `LevelSettingsScreen.uxml` (sibling order is
  draw order) because `DangerousActionView` sits under this screen; the same holds for
  `ResourceDeleteConfirmView`, `RawAddView` and `UnsavedChangesView` (which therefore lives in
  `EditorRoot.uxml`). The nested confirm takes its own cancel subscription while it is up.
- **Publication / Share.** `ShareView` is the one surface for everything leaving the device; the
  destination picker opens above every screen (`EditorPickers.uxml`), the last choice is remembered
  per KIND of subject, and the run holds the busy slot throughout. The subject is reopened on EVERY
  show so a destination re-grades the level as it is now. `PublishReportRows` titles a rule through
  `editor_publish-rule_<kebab>` and falls back to the analyzer's English message (the SDK has no
  string table); a `-bare` detail covers a rule whose facts differ by case. Presence is asked with
  `TryGetTemplate`, never `TryGet`: `TryGet` formats with no arguments and Smart Format throws on the
  first `{1}` it cannot fill, which aborted the whole report.
- **Search palette.** Two modes are two buttons because the author knows which they want; unlike
  `SearchPickerView`, choosing ACTS on the editor. Resources are in neither mode. The list virtualises
  and `SearchService` caps the results: both halves are needed. Escape goes through
  `SubscribeCancelWindow` (handled in the field callback it consumed only the UI event and Cancel still
  reached `EditorEscapeService`). The window claims a ring scope (`RegisterRingScope`) because
  `.nav-visible` lives on the active navigation layer, which it is not. On a phone the focus is the
  bug: `TryOpenFor` opens the input window instead of raising the keyboard over the layout.
- **Raw tab.** English by design (it shows the model as the file stores it); a `ListView` over a FLAT
  list of visible rows, since a `TreeView` materializes the whole tree (millions of nodes on a real
  level). Expansion yields chunk by chunk up to `ChunksPerExpansion`, then a "load more" row. All
  three editing controls are built once per pooled element and a mode switch flips `display` (building
  per bind flickers and drops focus). Glyphs are plain ASCII: a missing glyph is an invisible button.
  `_builtModel` tells entering/leaving Edit Mode (swaps the model: rebuild) from a committed field edit
  (must not collapse the tree). `RawAddView` mints a key on opening, bumping the id counter even on
  cancel - harmless on a DRAFT; only leaf fields are offered.
- **Notifications and teardown.** A notification outlives its message, so leaving the editor meanwhile
  is ordinary: the wait must end and the takedown must survive a `Root` that no longer parents the
  message. The panel releases its elements BEFORE the app's teardown (exiting play mode), so a
  teardown error line reaches a `Root` that throws from an `async void`; that is reported as a fresh
  line, which arrives here again - a loop `ErrorReportService._reporting` cannot close because the
  rethrow lands a frame later. `resourcesReleased` is the engine's own condition.
- **`LogView`** is a modal: entries are collected always but the list refreshes only while visible.
  `LevelFontCacheView` is read-only on purpose - `FontCharacters` has one writer, `FontCharacterService`.
  `VideoExportView` refuses until ffmpeg is usable (green ready, amber too old, coral missing), hides
  the parameters while running, keeps two timelines (frames and sound advance independently) and
  freezes the LAST FRAME into `_frozen`: the service reports the next stage BEFORE releasing the
  capture, and a background pointing at a released render texture draws white.

## Editor scope and entry point

- The return leg from a played level runs from a STARTABLE (`EditorEntryPoint`): it ends in
  `ObserveStart`, which fires `LevelStarted` synchronously, and `EditorAvatarService` subscribes in its
  own `Initialize`; VContainer runs every `IInitializable` before any `IStartable`, so an entry point
  is the first moment every subscriber is in place (another `Initialize` would depend on the
  registration order inside `EditorScope`).
- `ValueClampReporter` is static, since a clamp happens inside a `VisualElement` nothing injects into;
  the editor claims it and routes it to `UserLogger`, so the message lands in the console next to the
  field. An editor session READS its audio (the waveform via `AudioClip.GetData`, seeks to an exact
  frame), which a compressed clip cannot answer, so it decodes on every platform (`AudioLoadPlanner`
  has the numbers: ~90 MB a track). It is claimed before a level opens (`GameData.SetMeta` splices it
  into the `ResourceContext`). Both are restored on Dispose: `GameData` and the static outlive the
  scope and would otherwise carry the editor's answer into every level played afterwards.
- `EditorScope` locks orientation horizontal (`OrientationContext.Editor`) whatever the player or the
  level prefers, the preview player included: the docked panels have no vertical layout and the
  viewport is a hole in them. It uses `UiSoundScale.Editor`: the global `UiSoundRouter` goes silent
  and `EditorSoundService` says only what an edit RESULTED in, since a click under every press is
  fatigue over hours. The collider overlays are two services (one per selected object, always on; the
  global view behind a session toggle) because "what does this hit" and "what hits anything" are
  different questions.

## Models: marching ants, expansion, small types (`Models/`)

- **The dash count depends on the line's length only, never on the offset** (`DashLayout`). The exact
  number of dashes an offset needs is one lower half the time, so an offset-derived count crosses an
  integer boundary once per crawled cell, i.e. every 1/`MarchingLineSpeed` seconds, simultaneously for
  every line (they share one offset). Each crossing sent `MarchingLinesPool.Resize` through
  `AddInframeShape`/`RemoveInframeShape` for every line at once: with a large selection, thousands of
  `LevelState` add/removes in one frame, on a strict beat. Holding the count at the offset-independent
  maximum costs one degenerate (zero-length) dash per line. The layout is in `Models/` and not nested in
  the pool because `MarchingDashesJob` rebuilds it per line on a worker thread.
- **`MarchingDashSlot` holds four direct indices** into the flat storage behind `LevelState`'s
  `NativeListedHashMap`s (`AsDataArray`), resolved once per structural change. That is four indexed
  stores per dash instead of the eight hash lookups of the `SetInframe` path, and the only way the
  writes run in parallel. Valid while each map's `DataVersion` is unchanged; the pool re-resolves the
  whole table when any of the four moves. `MarchingLineChildrenHandle` is biased by one so `default`
  reads as invalid (line 0 belongs to the first overlay of the session).
- **Marching segments are axis-aligned with rotation 0** (`LineChildrenData`). `RectTransform2D.Apply`
  composes a child's scale along its OWN pre-rotation axes, so a segment rotated 90 degrees to stand
  for a vertical line would be scaled by the parent's X and shear under a non-uniform parent scale.
  Swapping which axis carries length and thickness avoids it; the rotated-strip fallback for a diagonal
  is exact only for a uniform parent scale.
- **`HierarchyExpansion` is a base plus its exceptions**, never one flag per node: "expand all" is one
  write (the alternative on a 19k-object level is a set the size of the tree rewritten by one button).
  The set holds only nodes that disagree with the base; `Set` removes rather than stores a value equal
  to the base, and moving the mode empties the set instead of inverting it. The base is a MODE
  resolving to an `ObjectTypeMask`, so the answer differs per node TYPE - "everything open except the
  prefabs" is not a default plus a bounded set of exceptions, as the exceptions would be every
  placement. The mask and the starting rungs are DELEGATES read on every use: a settings edit shows in
  an open editor with no further press (the starting rung is read only by `Clear()`, so a mid-session
  edit never moves a surface under the author). A moved mask bit flips the meaning of every exception
  of that kind; the type cannot see it, so `ExpansionService` compares and calls `ResetExceptions`.
  The camera and local-player rows have no `ObjectType` and follow "is this mode showing anything".
  The state is session-only view state, cleared on level load; the id of a deleted object stays until
  then (one hash entry, never asked about). The hierarchy opens collapsed, the level timeline expanded
  (folding there removes rows the author authored).
- **`RawTouchedPaths`** records ancestors beside the path itself so a change under a collapsed branch is
  visible from a row the author can see; own and below are kept apart so the dot draws filled vs hollow.
  A structural edit marks the COLLECTION's path: a removed item has no path any more and an appended
  one's path shifts when anything before it is removed.
- **`ResolvedField`** rows carry the value as one `float4x4` (a `float2` is `c0.xy`, a per-corner colour
  is all four columns), so the view keeps one scratch array and the formatter takes one parameter
  instead of nine overloads each needing a dirty check. A row shows no default caption: it doubled the
  width of a row that must fit a docked panel, and the state square already says "unanimated".
- **`RuleIssueEntry` is a snapshot.** `RuleIssue` re-reads its value off the live model on every
  `GetValue()`, so untouched rows of a scrolled list would re-render as the draft changes. A graph
  finding shares the row shape and never carries a repair (`CanFix` is false).
- **`TimelineToolMode.All` grows with the enum**: a timeline answering `All` takes a new tool silently,
  so one that must not have it spells its flags out (Marquee was such a mode while Prefab Mode could
  select one object only). `TimelineToolScope` is one slot per timeline so the slots are an array; it
  is not `BottomPanelTab` because the Beat window's strip is not in that `TabView`, and
  `TimelineToolTabResetService` is the one place that maps the two.
- **`GizmosMode`'s rung below `None` draws no selection border either.** It exists to LOOK at a level (a
  border hides a bullet): a choice that stays made, unlike the preview key that takes every overlay away
  while held; the object stays selected, inspectable and draggable in the timelines.
- **`SelectionData`'s "same click" needs both the position and the stack unchanged** (the level keeps
  playing under a still cursor, so an index into a replaced list means nothing); the index wraps at the
  CURRENT result count. The position compare is a tolerance, not equality: far below anything an author
  can aim at, far above matrix round-trip noise. The remembered stack is clamped to its capacity,
  since live creation can outgrow it (`LevelPlayer.RoutineCapacityGrowth`).
- **`PrefabModeNames.Chain`** is the one place a session is named (timeline breadcrumb and toolbar
  status); at depth one it equals the pre-nesting label, so the `{0}` strings did not change.

## The `EditorSettings` asset (`Settings/`)

`EditorSettings` holds tuning, not preferences: numbers whose wrong value makes the editor WRONG rather
than uncomfortable, plus every asset reference. What an author may like differently lives in
`UserSettings.GameEditor` (`Docs/Issues/EDITOR_SETTINGS_HISTORY.md` has the test each field was put to).

- **Groups are nested `[Serializable]` classes, not `[Header]` attributes**: a group can be collapsed,
  passed to one consumer whole and read at a glance in the YAML. They are nested INSIDE the asset class
  so `EditorSettings.CurvesGroup` cannot collide with `Core.Models.Groups.CurvesGroup`. Nesting changes
  the serialization path of every field it moves, so the asset was migrated field by field rather than
  re-authored (some values differ from the defaults, and every asset reference is a GUID).
- **A new field reads back as 0 from older data.** Hence a non-positive value falls back to the code
  default rather than being clamped to an arbitrary floor (0 means "written before the field existed"),
  and hence the edge-autoscroll numbers are plain fields on the class: a `*Drawer.Config` STRUCT has no
  initializers, so a member added to one reads 0 from every older asset. A whole new `Config` field is
  absent from the old asset altogether, so Unity keeps its initializer (otherwise a colour reads back as
  transparent black). The same worry is answered a different way for the snap radius and the edge grab
  zone, which are the author's now: an absent JSON key leaves the constructor's default.
- **A serialized array sized by an enum goes stale.** `FrameHierarchyType`'s logo array keeps its old
  length in an already-serialized asset, so a new member needs the array resized and a logo assigned, or
  `FrameHierarchyView` throws `IndexOutOfRangeException` when that type appears in a level.
- **Panel widths are project constants, not preferences**: typing a percentage into a settings screen is
  worse than dragging a splitter, so they belong to the swipe handles. A panel opens at its authored
  width, a swipe may widen it up to Max, nothing may leave it narrower, and the dragged width lives for
  the session only (an asset is not where a hand's work is recorded). A panel RESTS closed or anywhere in
  [Min, Max]. Min DUPLICATES the ordinary width on purpose (the narrowest its layout survives; under it
  the content breaks); both are authored here so they move together, while `flex-grow` in
  `EditorScreen.uxml` is only a reference. The band under Min is the stretch between closed and open: a
  release inside it goes to the nearer end, and it is exactly the stretch the handle's arrow turns
  through (`PanelSwipeMath.Rotation`). The left panel has Max == Min (its width is what the editor was
  laid out against). Duplicated numbers can be edited apart, so reading them is ordered: a Max under the
  width or a Min over it degrades to "no headroom".
- **Icons are `VectorImage`, not `Texture2D`.** Every picture the UI draws is an `.svg`; a raster field
  would force a few back through the importer as textures, and Vector Graphics hands those back
  READABLE, which UI Toolkit's dynamic atlas refuses to pack.
- **The collider cap is a contract with `ResourceSettings.InframeCapacity`**: that per-frame reserve
  (`PlayerService.EnsureLevelCapacity`) is shared with the marching-ants dashes, the gizmo handles and
  the grid, and overflowing it drops objects out of the frame index space silently (`BuildIdsJob`).
  Half the reserve leaves the others theirs. The fill HUE is a constant in `ColliderOverlayMath`
  (a hitbox reads as one thing whatever the taste); only the opacities are the author's.
- **Picker caps** are sized by the biggest collection a picker shows (the shape catalogue alone is 497
  entries; a cap under it silently hides the tail). The list virtualises; grid cells are pooled across
  openings, so only the first opening of the shape picker builds them.
- **Lane heights are per timeline.** `ConfigData.laneHeight` SIZES the scroll content while the drawer
  configs DRAW the lanes, so a Local tab reading the shared 24 while its drawers said 16 drew every row at
  two thirds of the space reserved, and the label font (derived by `LaneTextDrawer.FontHeightRatio`)
  came out at ten pixels against Events' sixteen. The audio timeline is taller so a waveform reads and
  rebuilds every `laneHeight`-bearing config from that one value; Events has far more lanes (one per
  event track plus group headers) and a smaller height. Events keys cannot be dragged between lanes
  (`allowVerticalDrag: false`): a drag only changes `Frame`. The selection box takes its look from
  settings but its grid from each timeline (`WithGrid`), since a box on a different grid from the clips
  it catches is worse than none. The Level timeline's Layer floor/ceiling is only the range before real
  data arrives; the data still expands it.
- **Edge autoscroll is sized for a finger**, as the long-press pair and the edge handle are; an author
  who overshoots just scrolls faster. The delay stops a drag ending near the edge from running away
  (a marquee passes zero, the box being cheap to redraw).
- **`BoundedFieldRow` draws a slider only up to a widest interval**: at +-10000 (Position) one pixel
  of slider travel is tens of units, so the control stops being imprecise and becomes wrong. The default
  keeps Layer (span 2000) and Framerate (1..1000) sliders and drops Position and the generic +-1e6 range.
- **Selection border widths are on-screen widths** stated at `CameraDragViewportSettings.DefaultSize`
  (`InframeSelectionService` scales by the zoom and divides the object's scale out), so they can be
  heavier than a world-anchored width, which had to stay thin enough not to swallow a zoomed-in object.
  `DefaultSize` is load-bearing beyond the camera's start: gizmo handles, grid lines and selection
  borders divide the live orthographic size by it, so moving it moves all of them. The pan/zoom limits
  are the author's alone (`UserSettings.GameEditor.Camera`): a second copy on this asset would be what
  the camera clamps against while the settings sliders move nothing.
- **The licence table is its own asset** (`LicenseInfoSettings`); `EditorSettings` holds a reference,
  not a copy, because every screen that builds a licence field already takes this asset.

## Utils: pure rules and shared builders (`Utils/`)

Most of this folder exists so a rule can be tested in EditMode: UI Toolkit raises `ChangeEvent` and lays
out only on a live panel, a `PointerDownEvent` cannot be constructed, and `KeybindingsService` resolves
its `InputAction`s in field initializers, so a rule written against any of them is untestable by
construction. The live sensors stay where they are and hand their answer over as a bool or a number.

### Input ownership (`EditorInputRoles`, `ClipboardDomainPolicy`, `ViewportPointerRoles`)

- **One table says who owns an input.** The rules used to sit beside whichever piece consumed them (the
  viewport's roles, the avatar's stolen button and key, a hold's meaning in three gesture
  implementations, a focus guard copied into four services). A mouse has a second button, so the editor
  keeps the primary one (pan, select, drag a gizmo) and whatever else wants a press takes the
  secondary. A finger has neither a second button nor a modifier, so the same conflicts are resolved by
  taking turns, which is why the avatar's own toggle, and nothing else, redistributes ownership. A pen
  sides with the mouse: it is an authoring instrument, precise enough to grab a handle, and nothing
  steers the avatar with it. There is one table for every platform including a desktop with a
  touchscreen; branching on `PlatformKind` would make one gesture mean two things on one screen.
  `ViewportPointerRoles` is one row of that table, which the viewport carries for a gesture's whole life.
- **While the avatar exists the viewport goes deaf to touch** (no pan, no pinch, no tap-select, no gizmo
  drag); editing continues through the hierarchy, the timelines and the inspector. A timeline has no
  avatar competing, so a lone finger MAY draw a marquee there, and the view keeps other ways to move
  (pinch-zoom, the finger that survives a pinch, two scrollbars; a mouse keeps the middle button as the
  desktop escape hatch out of the tool). Only the MAIN area answers Marquee: the ruler scrubs the
  playhead and the lane gutter scrolls.
- **A hold opens the context menu on every pointer**, the mouse included - a deliberate reversal of an
  earlier `None` for the mouse (it already has a second button). The gesture is the one thing a phone
  teaches that a desktop then denied. The cost is bounded by two numbers: a press that sits still for
  `Selection.LongPressDelay` before it starts dragging opens a menu it did not ask for, and
  `LongPressMoveThreshold` decides how still is still. In the viewport a held finger belongs to the
  avatar, like every other touch (a menu on a surface that ignores taps would be the one thing still
  answering). A mouse keeps all three roles whatever the avatar does, since the avatar takes the
  SECONDARY button and never the primary one; with a preview player up, the hold is the only way into the
  viewport menu that is left, the right-click one being steering by then.
- **Additive click is ONE bool**: a finger has no Ctrl, so "the mode applies now OR Ctrl is down"
  collapses once, in `MultiSelectModeService.AdditiveClick`, and no view reads a keyboard modifier. What
  a non-additive click on an ALREADY-selected item does is not decided here: the viewport and the events
  timeline toggle it off, the level timeline re-selects it (existing, separately reasoned behaviours).
- **A pinch is not a click.** The finger still down when the other leaves restarts the gesture from where
  it stands, zeroing the travel the click tolerance measures, so its release would read as a tap on
  whatever it rests on - a selection the author never made, at the end of every zoom. Neither the
  tolerance nor a drag flag can answer (the finger genuinely has not moved since the pinch ended); only
  the gesture's history can, which is why it is a fifth input.
- **The keys the screen takes from the control core come from the live binding**
  (`ShortcutKeyBindingMaskBridge`): play/pause is rebindable, so a constant (`KeyBindingMask.Space`)
  would claim a key the screen no longer uses. Shortcuts are polled against the keyboard, so without the
  focus guard Delete in a rename also deletes the object, a digit in a number field switches the gizmo and
  Space toggles playback. All seven shortcuts answer alike; the shortcut stays a parameter so the next one
  needing an exception (a clipboard action a text field should handle itself) changes no call site.
- **Arrows belong to the avatar while it exists**: they are bound to Move beside WASD and the preview
  avatar keeps moving whatever holds focus (`EditorAvatarService.DriveAvatarGated`). One press that walked
  the player AND moved the timeline selection behind it belongs to neither. It is the keyboard half of the
  pointer rule; a key has no surface, so it is taken from the timelines outright.
- **Delete acts on the most specific selection**: a keyframe is a narrower edit than the object owning it.
  Keyframes and objects are exclusive by design (`KeySelectionService`), so the chain is written out
  anyway: the priority is the rule, the exclusivity only makes it unreachable. There is NO prefab-mode arm
  (object selection is scope-relative, a template's objects arrive through `Objects`). Objects, audio
  tracks and beat segments are independent sets on different tabs, so they are returned together; beat
  segments are exclusive with keyframes only because `EventsTimelineView` clears each when the other fills.
- **Paste is routed by the ACTIVE TIMELINE, copy by the SELECTION.** A paste has to land where the author
  is looking; a copy has a source and therefore a most-specific answer, as Delete does. Reading the tab for
  both meant Ctrl+C on an object selected while the Local tab was open copied nothing. Every timeline keeps
  its own buffer, so clips can never be pasted over keyframes: the fallback picks which buffer is FILLED,
  never which one a paste reads. The active tab wins whenever it has something of its own; Prefab Mode
  splits one selection into two domains (a template's objects paste back into a template).
  `ClipboardDomainPolicy` is the buffer side (content flags, count, the modal's label), extracted because
  `ClipboardService` takes a `KeybindingsService` and cannot be built in EditMode.

### Operations and selection (`EditorExtensions`, `GroupBuilder`)

- **`TargetScope`/`TargetCounter` are pinned on the FIRST Execute only**, to the active scope (the level,
  or the template while Prefab Mode is open), and then follow the operation through every undo/redo
  replay; `LevelEditor.ResyncIfPrefabScoped` resyncs the other placements of the same prefab. Pinning is
  recursive because an `OpGroup`'s children each read `TargetScope ?? level.Game` on themselves: an
  unpinned child falls back to the level, and since `ObjectId` numbering is scope-relative that edits an
  unrelated object sharing the number inside Prefab Mode. The group's own scope is pinned too, so a
  template resyncs once per group rather than once per child.
- **Pooled operation types serve call sites with and without a selection snapshot**, so the snapshot fields
  are cleared first on every rental; a stale value from an earlier rental could otherwise leak into an
  unrelated Undo/Redo.
- **`init` returning false SKIPS a target** (the rented operation goes back unused and nothing reaches the
  undo buffer). Every single-target call site guards itself with `if (value == Object.Xxx) return;`, and
  at N targets that guard must move inside the loop or a legitimate "make them all 8" is suppressed just
  because the first target already was 8. Zero survivors executes nothing.
- **Selection folded into an undo step is for a genuine consequence only** (an auto-selected new object);
  a manual click elsewhere uses `SelectionService.Select`. The N-object form takes a CALLBACK, not a
  list: a paste mints its ids inside its first Redo. A move that can be a no-op
  (`KeyframeOperation.MoveSkipped`) is only knowable after Execute, so a skip leaves selection untouched
  and writes no snapshot-after. In a batch only the one executed operation carries the snapshots
  (`UndoWithSelection` reads only the top-level one), written unconditionally: an all-skipped batch has two
  identical snapshots, and comparing two `HashSet` enumerations (undefined order) would give false changes.
- **`GroupBuilder` rents the `OpGroup` only at Commit**: zero operations must execute nothing (an undo
  step that undoes nothing is worse than none), exactly one must execute itself unwrapped (the ordinary
  inspector edit stays bit-identical), and renting up front would mean un-parenting a child to unwrap
  while `OperationPool.Release` recurses into a group's children. `Discard` exists because an operation
  is rented before the caller can tell whether it has anything to do. A committed builder is refused a
  second Commit: it never disposes its children, so the pooled instance behind `Committed` would already
  be reset when selection snapshots are written onto it.
- **Which frame an edit lands on has two answers** (`EditorFrameUtils`): a template stores frames local to
  the placement (`PrefabMaterializer.ApplyPlacementFrameOffset`), every other timeline the level's global
  frames. A session opened from the resource list has no placement, so nothing maps the level clock onto
  the template's and the template's own start is the one answer always inside it. The arithmetic is its own
  method because the services around it need the whole editor graph; a wrong conversion is silent.
- **`DegradedSavePolicy`**: a level read with substitutions lost whatever this build did not understand,
  and an ordinary save would write back what is left. The answer is to back the file up, then let the save
  through (never block: a format that opens but cannot save is a read-only viewer), ONCE per opened level,
  since the backup preserves the file as it was before this session wrote over it and a backup per save
  would push the real one out of the rotation.
- **`EditorContextMenuItems`**: `ContextMenuItem` lives in `Services.Shared` (the level browser opens a
  menu) and `EditorCommandRegistry` cannot follow it down, so a finished row (label, action, enabled flag)
  crosses the boundary. Label, shortcut and enabled state are snapshotted because a menu is rebuilt per
  opening; an unknown id yields a disabled row naming it (`cmd_editor_undo?`), since a silently missing
  entry is the hardest wiring mistake to notice. The five rows are built in one place so the icons are
  shared too (a per-timeline copy had none). Audio is not among them: it adds a track and only the toolbar
  offers it.

### Playhead scrubbing (`FrameScrubMath`)

How far one drag moves the playhead depends on the LEVEL'S FRAMERATE only, never on the dragged value -
which every other numeric field takes. Unity's `UIUtils.CalculateIntDragSensitivity`
(`max(1, sqrt(|value|) * 0.03)`, truncated to a whole number by the `long` overload) is 2 past frame 1111
and 3 past 4444, so about eighteen seconds into a 60 fps level the playhead skipped every other frame, and
WHICH frames were unreachable depended on where the author was. A frame is an address, so a rate that
varies with the address is broken, not coarse. The rate is a TIME: `PointsPerSecond` panel points of drag
move one second of level, so a stroke covers the same amount of music at 24 fps and at 60 fps;
`MaxFramesPerPoint` caps it. **A frame takes four points**, and that number is about hands: a panel point
is not a screen pixel (the panel is 1920 wide and scales to the window), at a frame per point the
smallest hand movement jumps past the frame it aimed at and a thumb (tens of points) could not land on one
at all. It is deliberately the slowest rung: crossing a level is the timeline's and the progress slider's
job. The modifiers are the spread around it (`UIUtils.Acceleration`: Shift's 4x restores one frame per
point at 60 fps, Alt's 0.25 goes to sixteen points per frame); a phone has neither and wants the rung that
lands on a frame. The two constants move TOGETHER: their ratio fixes the framerate at which the cap starts
to bind (60). The remainder is carried between moves, since each move is worth a quarter frame or less.

### Viewport grid (`GridMath`)

The grid is infinite and the viewport is not; what is drawn is the intersection, recomputed per frame from
the camera rect. Nothing allocates and nothing iterates the grid (a line's index maps to its world
coordinate by multiplication), so panning ten thousand cells costs what panning one does. The count is
CLAMPED rather than thinned: cells below a pixel are more overdraw for less information, and the cap is
what the caller reports as "the grid stopped being drawable". **The cell is the authored size moved by
whole decades of zoom**, as Unity's scene grid does: every 10x divides or multiplies it by ten and the two
neighbouring decades are drawn at once, the coarse one at full strength and the fine one fading in. One
hard switch would change the whole viewport in a frame, which reads as the grid breaking. The fade reaches
zero BEFORE the decade boundary (`FadeEnd`, not 1), so nothing pops when the step moves and the fine level
(ten lines per coarse one) is never drawn while too faint to read, which keeps the object count off the
shared inframe reserve. The snap step is half a cell: content is lined up on the intersections and on the
cell centres in equal measure, and a full-cell step makes whichever the object did not start on
unreachable.

### Selection border (`SelectionBorderMath`)

- The four strips are the object's own children, so everything is in the parent's local units and
  `RectTransform2D.Apply` multiplies it by the parent's scale on the way to the screen: a world-space
  weight is DIVIDED by it, per axis (strips are axis-aligned, rotation 0). Only the weight is divided; the
  endpoints stay the rect's bounds. `center` exists for an effect, outlined by the box its particles are
  in; a child's local origin composes onto the parent's CENTRE, not its position.
- **The dash count is capped** because zooming in shrinks the world-space step (it is a constant number
  of pixels): at the minimum zoom one border costs tens of times the dashes of the default zoom, each a
  real inframe object. The cap trades dash size for count and is sized off what can be seen - a strip
  across a 4K viewport at the authored step is about a hundred dashes.
- **All four strips run left-to-right and bottom-to-top, never around the perimeter.** Dashes are cut from
  a strip's `PointA` (`DashLayout`); walking the outline in a circle turned each edge's pattern 90 degrees
  from the previous one, a four-fold symmetry with no mirror in it that at one or two dashes per edge
  reads as a swastika. Opposite edges starting from the same end make identical patterns, a mirror. That is
  wrong for a degenerate rect (zero height puts top and bottom one thickness apart, the patterns land on
  each other and the border reads as solid blocks), hence `Strip.Inverted` on one of each opposite pair;
  inverting a colour pair leaves the mirror a mirror, since the start points are untouched.
- **One strip per corner**: the horizontals overrun by one thickness (`outer`) and keep the corners, the
  verticals stop at the object's half height, where the horizontals' inner faces are. Stacking both in the
  same four squares made the corners visibly unequal, whichever looked eaten changing as the pattern
  crawled. `mid` offsets each centerline by half its thickness so the border sits outside the bounds.

### Collider overlays (`ColliderOverlayMath`)

The overlay's transform is the target's OWN global transform with only the layer replaced. That is correct
only because collision and rendering share one mapping (`CollisionUtils.LocalToGlobal`, derived from
`RectTransform2D.GetRootMatrix`); any conversion here would be a second place for the two to drift. The hue
is `GraphicsSettings.CollidersMode.Color` (RGB only), shared with the game's Colliders Only mode; opacity
is the editor's own. **There is no culling margin any more** (the constant stays to say so): it was 1.25
because 31 of the 80 shipped presets reached outside their rect, out to about 0.58. Every built-in shape is
AABB-centred inside [-0.5, 0.5] (the generator audits it and `ShapeGeometryUtils.Sanitize` clamps a level's
own geometry), so the rect is the bound. A circle keeps the default size and puts the diameter in scale;
the drawn polygon is the Circle preset while the test is an exact `CircleTriangle`, so the overlay matches
the collider to the preset's tessellation, not the pixel. `ColliderAutoBind` is a MODIFIER of one action -
picking a shape - and never a state of an object: it asks about the picked value and the preference only,
not the current `ColliderId` nor the collision toggle, because an author who wants the hitbox to follow the
silhouette wants it to follow from wherever it was. `ReflexDebugOverlayMath` maps clearance to red at zero
through transparent at the influence radius so the grid reads as a field and a safe cell draws nothing;
negative clearance saturates (the bot expects to be hit there) so the deep interior of a big collider does
not drown out the boundary.

### Generator forms (`GeneratorFormBuilder`, `GeneratorTextService`, `ExternalInputSlot`)

- **No UI is written per generator**: a parameters class is plain public fields and the form is built by
  reflection - the editor from the field's TYPE, order, ranges, units and visibility from
  `GeneratorHints`. Order is `Hints.Order`, never `GetFields()` (the CLI does not specify it, so a form on
  it silently reshuffles after a recompile); a field missing from it is appended (and the SDK's own test
  fails on it); an unrecognised type gets a disabled placeholder row. Rows are grouped by
  `Hints.SectionOf` in the order sections first appear (Main before Additional for every shipped
  generator); a single section gets no header.
- **Colour separates the sections**: two bold headers in a column of a dozen caption-over-editor pairs left
  the author counting rows back to the last header. Every caption, header included, wears its section's
  hue; the class is on the LABEL and the palette stays in `EditorStyle.uss`. An unknown section falls back
  to Additional's (`GeneratorSections.Default`).
- **Every editor writes through `GeneratorForm.Write`**: one place converts what a control hands over (a
  dropdown gives a string, not an enum), and a UI-less caller (a test, a preset loader) drives the same
  path. **Clamping lives at that one write path**: a `Composites`/`Values` editor hands over a whole
  `IFloat` and knows nothing of the generator's limits (typing 1e9 in a Size field would create objects
  the format rejects, and the control would keep showing the number it wrote). Only literal Value variants
  are clamped; a Random* variant carries bounds of its own.
- A code-built dropdown must override `width: 100%; margin: 0`: `.dropdown1` sets `align-self: center` and
  an 8 px margin, so it shrink-wraps its text. Picked references show by NAME via `ReferenceNameService`,
  the id only where nothing names it; the service and the registries may be absent, which keeps the
  builder constructible in EditMode.
- **`GeneratorTextService` resolves stable snake_case keys**; humanizing is the fallback ("Bullet Wave"
  from its key alone until someone writes an entry). A hint key is the generator's own key with one prefix
  (`gen_bullet_wave` -> `hint_gen_bullet_wave`, which satisfies the key grammar), so a new generator gets a
  hint by existing. FIELD labels are not localized (hundreds of keys for text camelCase already spells,
  `Docs/Issues/LOCALIZATION_HISTORY.md`); a class name is never shown, since only the key survives a
  rename. `InteropTextService` stays English on purpose (same record): a conversion report is attached to
  bug reports and matched against the converter's source; an `InteropIssue` remembers up to
  `MaxTrackedPaths` places and shows the count first, because it says whether the list is the whole story.
- **`ExternalInputSlot`**: `GeneratorFormBuilder.Build` owns its container (clears and refills it), so the
  host's native pickers must LEAD the form, in the order added, as an insertion index inside ONE flex
  column - appending put the folder picker below the values it decides, and a wrapper would give those
  rows another parent and lose the "inspector-fields" spacing.

### Tab strips (`TabHeaderScroll`, `TabStripFit`)

A `TabView` header has a fixed width and a growing number of tabs, and the timeline strips carry a
`#timeline-buttons` block laid absolutely over the right end of the band (`bottom: 100%`). Two decisions:
**the buttons win** (reserved as a right margin, measured off the overlay itself because the block holds a
different count per tab and `--size-editor-tool-strip` moves; only the active tab is laid out, so whichever
overlay reports a geometry is the one covering the header), and **the tabs scroll** - a second way beside
Unity's pair of `RepeatButton`s (`unity-tab-view__next-button`), by wrapping the header container in a real
`ScrollView`, which gives the strip the drag every other list has. `TabView.UpdateButtons` writes the
arrows' `display` INLINE whenever the strip overflows, beating every USS rule, so they are styled and not
fought, and the transform they animate is independent of the `ScrollView` offset. **The strip must be able
to overflow at all**: a `ScrollView` stretches its content to the viewport width, and tab headers
(flex-shrink 1) squeezed into it instead - nothing overflowed, nothing scrolled, `UpdateButtons` never
showed its arrows, and the last timeline tab (Prefab) was squashed away on a small window. The
`.tab-header-scroll` rules in `Style.uss` pin the container and every header at flex-shrink 0.
**Compacting comes before scrolling**: five icon-only timeline tabs are about 300 points and fit any
window, so the arrows serve a case that no longer happens. It is opt-in per strip because a tab without an
icon compacts to a blank button; a strip asks and then proves every tab carries one. The header container
is reparented, not rebuilt (`TabView` holds the reference), and `Dispose` puts it back. A hidden caption
stays reachable through a tooltip read off `Tab.label` when applied (a UXML `tooltip` on a `Tab` lands on
its content, not the strip button). `TabStripFit` has hysteresis because compacting changes the width
being compared: a rule reading "does it fit now" would expand, stop fitting, compact again, once a frame
forever, so the width remembered is the EXPANDED one and both directions decide against it, with slack on
the way back so a caption does not blink one pixel of a resize drag away.

### Hierarchy and timeline rules (`HierarchyDropRules`, `TimelineCollapseRules`, `PrefabTintRules`, `TimelineToolShortcuts`)

- **Four drops are refused**: onto itself (not an edit); a parent onto its own descendant (a cycle: the
  runtime walks a parent chain into a fixed-size stack, so it is silence, not a crash); onto the parent it
  already has (`OpLevelObjectParent` would record an undo step that changes nothing); and past
  `LevelRules.MaxObjectDepth` (the operation refuses it too and logs, but a gesture that looks accepted
  and does nothing is worse than a row that never highlighted). **The reserved parents are real targets,
  each legal in one scope**: the camera (-1) and the local player (-2) are rows in the tree and legal
  parents at level scope (`IsValidParent`, not `IsValid`) but not inside Prefab Mode, where
  `RuleParentObjectIdValid` rejects them; `PrefabRoot` (-3) names `Prefab.Root`, a real object, and is the
  mirror (accepted inside a template, refused at level scope). Dropping onto a row has to mean what the
  row is.
- **The timeline is a flat projection of a tree**: a row's position is its effective Layer, so "folded"
  cannot be a drawing property and is asked BEFORE a row exists (does any ancestor have its subtree
  closed). Folding never moves a clip: two objects sharing a layer still share a row. A placement needs no
  special case, its children being ordinary entries parented to it (`PrefabMaterializer.RemapParents`;
  reading `placement.ObjectIds` would answer one level only). There is no memoization:
  `LevelRules.MaxObjectDepth` caps a chain at 15, so the walk is O(objects x 15) with no second dictionary
  and no dependence on `Objects`' enumeration order. The mask, not a bool, must be whole for the
  "nothing folded" early-out, and there is none for an EMPTY mask (roots have no parent, so telling them
  from the rest still takes the walk). One method resolves a row's kind for the fold glyph, the fold tint
  and the double-click. A parent is resolved, not taken at face value: unset, camera, local player and a
  dangling id are legal values and no row; a template's root is one, via `TryGetObject`.
- **The prefab tint means INHERITED, not overridden**: a clip or track is tinted while it is still the
  template's and the tint drops once an override lands. Three timelines draw it and each used to decide
  for itself; the views draw, `PrefabTintRules` owns the question. It is its own pass over the scope (a
  placement can be found before or after its children in dictionary order; a nested placement is an
  ordinary entry of the template's `Objects`). A placement's own tracks are overridable since
  `PrefabRootUtils.ApplyRoot` writes the template's seven tracks onto it on every materialize and resync
  (`ModificationRecorder` case 2); asking the recorder makes both cases one question.
- **A tool shortcut asks which timeline** (`ScopeOf`) **and whether it can answer** (`SupportedBy`). An
  unsupported press does nothing: the Selection fallback exists for DRAWING (`Resolve` leaves the stored
  mode alone), and writing it through a shortcut would leave the Local tab holding a tool it cannot
  perform. Which tools exist differs per timeline: the Local timeline draws keyframe POINTS (no span to
  trim, nothing to cut), the Prefab timeline has one highlight rather than a selection. A closed bottom
  panel answers the same way: the shortcuts are polled without focus and would otherwise be live while the
  author looks at something else. The magnet is global state with a button on every tab, folding applies
  to the two object-TREE tabs only; neither is a tool.
- **Local timeline facts** (`LocalTimelineView`): local keyframe ids are EPHEMERAL, regenerated on every
  rebuild (Add/Remove/Move, Undo/Redo), so `TimelineItemsDrawer._selectedIds` is resynced from
  `KeySelectionService` or a stale `:checked` bleeds onto an unrelated point. The edit that replaces or
  removes the bound object leaves the selection unchanged and announces nothing, so every rebuild
  re-reads the binding from the id. Points are drawn centered on their frame, so the scroll content has
  `PointWidthFrames` of padding at both ends (not in the arrow's `MaxFrame`): without it, "fit all
  frames" lands the content width exactly on the viewport's and the scrollbar jitters. The time arrow
  lives in local frame space and converts through the bound span start via `PlayerService`, never a raw
  `time * framerate` (an elapsed distance, not a frame); the global playhead is clamped UP to the span
  start BEFORE `ToLocalFrame`, which asserts a non-negative result. The beat grid is rebased into
  `ShownSpan()` (a template root's authored span is the empty default).
- **`ExpansionButtonClasses`**: three states cannot ride on `:checked`, so the fold button wears one of
  three classes (one arrow rotated: up, a quarter turn left, upside down; neutral, amber, blue). The class
  goes on the button and the style on its child `.collapse-cycle__icon`, because `rotate` turns a whole
  element and would swing the plate and focus ring. The class reports the STATE, not the next action.
- **`HiddenRefreshGate`**: a panel nobody can see owes one refresh on an edit instead of refreshing
  synchronously (several refreshes walk the level: override toggles, track bindings). A hidden or detached
  root records a debt and starts a cheap parent-chain poll that repays it once; a visible root refreshes at
  once, since deferring would reorder it against the other listeners of the same dispatch. Visibility is
  `IsDisplayedInHierarchy` plus panel attachment, never `View.IsVisible` (the inspectors stay bound while
  the right panel is closed).
- **`PanelTabRequest`**: a request and an availability are measured one step apart. A right-panel tab is
  available when its own view has hidden its placeholder, written from a scheduled rebind one panel
  update after the selection (five keys arriving together rebind once); `EditorPanelsService` polls from
  `Update`, one step earlier in the frame, so the poll after "select this key and show me its tab" reads
  the previous selection's placeholder and resolves off it - the first click opened the wrong tab.
  Holding the request across the gap fixes every tab at once; a view pushing its placeholder early would
  not, since `any` means something different in each and an early answer the rebind contradicts is a
  header that appears and vanishes.
- **`PingCycle`**: the walk order is sorted by raw id (creation order, predictable from the level), never
  the `NativeHashSet`'s bucket order, which changes when the set grows. The cursor survives everything
  except a rebuild, which the caller does on the selection's change channel. Candidates absent from the
  current frame are skipped, not removed (they are still selected and come back with the playhead);
  scanning the whole order once keeps a mostly-invisible selection pinging.
- **`HistoryGraphLayout`**: rows are newest first, so a node's parent (older, ids in application order) is
  always below and one top-to-bottom pass suffices. Lanes are never compacted (`OperationNode.Lane` is
  assigned once and kept for the session), leaving gaps by design so a graph looks the same twice.
- **`FrameHierarchyOrder`**: `LevelFrameState.FrameIds.Ids` is whatever the span index emitted
  (`NativeIntervalIndex` promises no order) and shifts when it is rebuilt; objects sharing one span move as
  a block. The order is imposed here: layer first (the draw order; layer is parent-relative, so comparing
  siblings by their own layer compares effective ones), the id as the tie-break that makes it total.
- **`SelectionBuckets`/`KeySelectionGrouping`** are the routing of the Object and Keyframe tabs. A
  heterogeneous selection keeps every type's foldout (three shapes and a text show the Rect fields over
  all four, the shape foldout over the three); hiding them unless uniform would remove the shape editors
  from the commonest mixed selection. Keyframes are bucketed in three dictionaries because `KeyId.Id`
  means an `ObjectId`, an `AudioId` or nothing per domain.

### Inspector rows and the Resolved foldout

- **`InspectorRowActions`** owns the trailing pair of every field row (a `?` hint and a reset to the SDK
  default) and the placement at the top of a Foldout. Style.uss owns the look (`.hint-btn--field`,
  `.btn-icon1 .btn-icon--reset .btn-icon--field`); the class names are written here only. Two inspectors
  build rows in opposite ways (the audio one from scratch, `Wrap`; the effect one appends, `AttachTo`) and
  must produce the same shape or the icon columns line up in one panel and step in the other. The control
  keeps its wrapper (a template may author `width: 100%`, which resolves against the parent). The third
  shape inserts the row where an AUTHORED control already stands, wrapping the field's BLOCK: the
  `.inspector-fields` element, which is the control itself in one markup style
  (`class="toggle1 inspector-fields"`) and an ancestor holding a Label above it in the other; wrapping the
  inner control in the second case would put the pair beside the value and under the caption. A captioned
  block gets the pair on its caption line (beside the block the buttons centre against three lines of
  field). The class travels with the block so the gutter stays one. The resolve and the append are two
  methods: the caption path ends in the appending half, and a builder calling the resolving half back
  would recurse into a `StackOverflowException`. A `<ui:Foldout>`'s uxml children land in its content and a
  button inside the header Toggle would fold the group (`HintTooltipButton`), so the row is authored in the
  content and reparented onto the Foldout, where `.foldout-actions` lays it over the 54 px header band; the
  markup keeps the hint key (a window hint's `_header`/`_body` pair is collected by a uxml scan) and both
  buttons stay reachable while the group is collapsed.
- **Resolved foldout** (`ResolvedFieldCatalog`, `ResolvedValuePack`, `ResolvedValueFormat`,
  `KeyPresenceMath`, `AngleUnits`): every localization key is a WHOLE LITERAL (`LocalizationKeyAudit`
  scans for whole strings, so a composed key ships as a blank label). A row is kept only when every
  selected type carries it; a union would show a UV row for a selection holding a `TextObject`. Rows below
  the keyframed half (summed layer, inherited Active, parent-composed transform) have no indicator and
  no default. The formatter appends into a caller-owned `StringBuilder` and never returns a string - it
  runs per row, per selected object, per simulated frame, and the caller calls `ToString` only on a real
  difference (at three decimals a small fraction of frames). The angle unit arrives as a factor and a
  suffix, since `AngleUnits` is the one place that knows the display unit (the field holds display units,
  so the bound it clamps against is converted too: degrees checked against radians would refuse
  everything past about 57). `KeyPresenceMath` is a linear scan on purpose: the binary search of
  `KeyTrackMultiEdit.FindIndexByFrame` assumes a sorted track and the SDK enforces uniqueness, not order,
  so an imported or hand-edited level may hold any order; one pass answers existence and both neighbours.
  An empty track is `Default` and a frame outside the keys is `Hold` (both without a keyframe), hence a
  state and not a bool; disagreement across a selection is `Mixed`, because showing one of two would be a
  guess. `RuleIssueFormatter`'s three values (`(null)`, `Count = 12`) stay English: they sit in the Rules
  tab beside a model path like `Objects[3].Positions[0].Pos.X` and describe the model, as the Raw tab does
  for its enums.
- **Track tables** (`KeyOperationTypes`, `AudioKeyOperationTypes`, `LevelKeyOperationTypes`,
  `LevelKeyValueOperationTypes`, `KeyTrackModificationFields`, `EventTracks`, `LocalTracks`) are the "one
  track, several tables" bookkeeping of every keyframe family: a new animatable field touches
  `LocalTracks`, `KeyOperationTypes`, `KeyTrackModificationFields` and the InspectorKey track dictionaries,
  a new event track `EventTracks` with `LevelKeyOperationTypes` and `LevelKeyValueOperationTypes`.
  `EventTracks` exists because the 25 event tracks are 27 properties of four unrelated aggregates holding
  a dozen keyframe types; it reads the SDK model, not `LevelState` (`EventsTimelineView.CollectFrames`
  answers "what frames exist" from the native mirror, but a copy needs the authored keyframe object).
  `LocalTracks.Get` wraps a track in three delegates so a copy can carry the keyframe; the per-frame
  readout uses the allocation-free twin (thousands of closures a second otherwise), from the same
  switch. `KeyTrackModificationFields` takes the OBJECT: while addresses were JSON keys it answered per
  track, because `ShapeObject.Colors` and `TextObject.Colors` are both `c`; they are two declarations and
  two ids, so the Colour track means a different field per bound type.

### Search, shapes, themes

- **`SearchInvalidation` is correct by default and precise by table**: an operation it does not recognise
  rebuilds every content domain, always right and merely slow, so a new `OpXxx` can never desync the index.
  Only Object is patched (`LevelRules.MaxObjects` is 262 144; only it has a non-generic way to name what
  changed, `IObjectTargetedOperation`/`ICreateObjectOperation`); a patch is a re-read, and trusting the
  marker to mean "the object exists" is a bug (`OpLevelDeleteObject` implements it too). Four
  implementors of `IObjectTargetedOperation` reach a whole subtree - a delete takes a placement's
  materialized children, a split cuts every descendant and mints a copy of each, setting a `PrefabId`
  (un)materializes the subtree, removing overrides re-applies the template across every child (a Name
  override among them) - so they rebuild the domain, as does a seeded placement (one id named, a subtree
  written). Nothing indexes a keyframe (an entry carries name, authored span and tags), so most keyframe
  families invalidate nothing; the audio family is conservative because its two tracks sit on the
  `LevelTrack` the row is built from. The resource operations are an explicit type table: they share
  neither a prefix nor a base, and a name match would silently reclassify on a rename. A family missing
  from it falls to Content, coarse and never wrong.
- **`PrefabSearchEntries`**: the merge of the prefab domain's two tiers, kept out of the provider so it
  needs no `FileLoaderService`. One id yields one entry and the level's copy survives (importing a library
  prefab keeps its id unless a copy was asked for, and the level's copy may have been edited since). The
  order counter runs across both tiers because `SearchEntry.Order` is the catalogue position the domain
  is ranked by. The object count goes through Smart Format (Russian has three forms of "object") and the
  root counts - a template owns it as a field (`Prefab.Root`), so `Objects` omits it and an empty template
  would read "0 objects".
- **`SearchResourceTitles`**: `TextureResource`, `FontResource` and `AudioResource` carry no Name (an id
  and `Sources`), so the old pickers showed a bare number, useless to type into a search box. The name is
  the source file's, recovered through the registry as `FontSelectorView` did for its rows; the id stays
  the subtitle (it is what the format stores and what the Metadata tab shows). A resource whose file
  failed to load has no registry entry and is named as missing, still with its id.
- **`SearchGridLayout`** does the wrapping as arithmetic: a wrapping container cannot be virtualized and
  the shape domain is 497 cells each with a `Painter2D` preview. `SearchPickerView` draws a `ListView` of
  rows. One column is the floor, not a defensive check: the width is unknown before the first layout
  (NaN, or 0 while the modal is `display:none`) and the geometry callback corrects a one-cell row.
- **Shapes**: `ShapePreviewUtils` applies no offset of its own to either branch (the renderer and
  collision both read the authored coordinates; an old `VisualPivot - 0.5` shift put the preview where
  nothing else did). Both tiers are dictionary lookups (the library's own index, `Resources.CompositeShapes`)
  because a linear scan survived 78 entries and does not survive 497; a Guid has no range shortcut for the
  tier, so game-defined is tried first. The name is the generated catalogue name (`Hexagon_S4_2_T8_I`
  decodes the shape) or the `CompositeShape`'s `ShapeName`; the variant without placeholders exists for a
  caller with no preview (a picker button), where "(unnamed)" next to a shape is enough but alone is not.
  `ShapePivotPresetFactory` lives in `Services.GameEditor` because `AlignmentPresetsView` is in `GameEditor`
  and cannot reach `ShapePreviewCanvas`; the geometry is built from the catalogue (six small shapes),
  so the column draws in a project whose library is not generated yet. Its duplicate tolerance is looser
  than the form column's `Mathf.Approximately` (generated geometry lands on its centre exactly, hand-dragged
  corners do not). Both shape fields are read, since the pivot is one point shared by the renderer and the
  narrowphase (`CollisionUtils.LocalToGlobalFast`); built-in shapes are not collected (game-defined, which
  the collection the id resolves in decides, never its value).
- **Themes**: `ThemeDisplayUtils.Exists` is decided by `GameData.LevelState.Themes.Matrices` (what
  `ResolveColor`/`FrameMath.GetTheme` render from), `TryGetName` is a best-effort lookup into the game
  presets (the asset's own name) or `Level.Resources.Themes`. A theme can exist without a name, never the
  reverse: gating existence on the name lookup made every game-defined theme read "not found". A SLOT
  name comes only from the level's themes (a preset is a Guid and a `float4[]`, with no `ThemeData`);
  callers show nothing rather than "(unnamed)", which beside a swatch reads as data. `ThemeSlotCell` is
  shared by the theme editor and the ThemeRef picker (the same 64 slots) and stays a bare swatch so the
  grid reads as a matrix; a faint border keeps a transparent slot visible. The cell is 56 for a phone
  touch target, and the containers are `8 * (CellSize + margins)` plus 16 px slack with `flex-shrink: 0`:
  an exact fit rounds down by a fraction and wraps the eighth cell onto a ninth row.
- **Beat tapping** (`BeatTapMath`, `BeatCommitPolicy`): a tempo is a least-squares fit over (index, frame)
  - first-versus-last lets one late tap decide, and averaging intervals telescopes to last minus first -
  which lands a hand-tapped 30-second run within a frame of the real tempo. A tap is an elapsed distance
  (`timeLevel * framerate`, from zero), so the timeline origin goes back on and comes off again when the
  phase is measured against the span's own start. The fitted span starts at the first tap and covers as
  many whole beats as taps. `BeatCommitPolicy` decides, from numbers and flags the window has, which of
  the two buttons ("Create from taps", "Apply taps") a moment allows; they used to live in two panels over
  one history, never on screen together, so nobody could see the same taps feed both.
