# The editor's viewport overlays

**What an author sees is public: `DocsPublic/en/docs/2_editor/5_workflow/3_speed-and-shortcuts.md` and `docs/2_editor/7_reference/14_editor-settings.md`** - that page is the source for behaviour, labels and defaults, and a change is not finished until it says so. This file keeps the internals.

Four overlays and the gizmos, kept together because they only make sense as a set: they share the
viewport, the reserved layer bands above `ValueRules.MaxLayer`, the rule that an overlay is built out
of ordinary inframe render objects rather than any Unity Editor gizmo API - and one key that takes
every one of them off the screen at once.

## Getting out of the way (`EditorPreviewModeService`, hold backquote)

"Show me the level" - held rather than toggled, so nothing has to be switched back and nothing can be
left switched off. There is no button, no command and no setting: a mode with a way in needs a way
out, and both would be surface this does not need. `ShortcutId.EditorPreview`, rebindable like every
other shortcut.

Two halves, hidden two different ways, because they are not the same kind of thing:

- **The UI is a texture composited over the finished frame**, so it is hidden by not compositing it
  (`Shared`'s `OverlayUICompositeFeature.Suppressed`). Everything that could hide the TREE instead -
  `display: none` on the root, disabling the `PanelRenderer`, clearing `targetTexture` - costs a
  layout pass, focus, scroll offsets or every element the panel holds. Skipping one blit costs
  nothing and hands the tree back untouched, which is what makes releasing the key instantaneous.
- **Every overlay on this page but the camera rectangle is real inframe objects in `LevelState`**, so it is hidden by ceasing
  to exist: `BaseInframeService.Hidden`, a create/destroy pair rather than a draw flag. There IS no
  drawn bit on an inframe object, and each service already tears itself down and rebuilds when its
  own mode is switched off - the grid does it every time it is toggled. The pair has to stay
  symmetric for it: whatever `Create` allocates or subscribes, `Destroy` releases or clears.

**What stays**: the level, the letterbox bars, the avatar and the CAMERA BOUNDS. The avatar is not an
overlay - it is what the author is previewing WITH - and the camera rectangle is what says which part
of the level is actually on screen, which is the question a preview is asked. Hiding it would leave
the author previewing a frame with no edge to judge it against. `EditorCameraService` is a
`BaseInframeService` too and does not opt in for a harder reason: tearing the camera's own inframe
object down for the length of a keypress would move the very view being previewed.

**The key is BARE, so it is refused while a text field has focus** (`UIFocusUtils.IsEditingText`). A
polled shortcut has no focus scope of its own, and renaming an object to `~` would otherwise strobe
the whole interface.

**The suppression flag is a static on a renderer feature and outlives this scope**, so the service
clears it in `Dispose`. Leaving the editor with it set would take the menu's UI down too, on a screen
with no key to press to get it back.

## The viewport grid (`GridModeService` + `GridOverlayService` + `Utils/GridMath`)

Authoring aid, drawn in the viewport behind the level's own content: an infinite world-space grid
whose cell is one world unit at the default zoom. Like the gizmos it is made of ordinary inframe
render objects - nothing here is a Unity Editor gizmo - and like them it keeps drawing while
playback is paused (`BaseInframeService`). It is deliberately not folded into `GizmosModeService`:
the grid is drawn whichever handle is active, and it is the one overlay that also answers an INPUT
question (what a position drag snaps onto).

- **The split between session and preference is the same one the gizmos already have.** Whether the
  lines are on screen right now is the current VIEW (`Services/GridModeService`, session state,
  toggled by `viewport-grid` in the input panel and by the `Toggle Viewport Grid` command). How the
  grid LOOKS when it is up, and where a session STARTS, describe how the author works, so those are
  remembered: `GameEditorSettings.Grid.ActiveDefault`,
  `GameEditorSettings.Grid.Size` (floored at `ValueRules.MinGridSize`) and
  `GameEditorSettings.Grid.Opacity` (`[0,1]`) - all per-device `settings.json`, all
  edited in Settings > Game Editor.
- **`ActiveDefault` is read ONCE, in `GridModeService`'s constructor, and never polled** - which is
  what makes it a starting state rather than a second switch: pushed live, changing it in Settings
  with the editor open would reach over and undo whatever the author had just toggled. The preview
  player's own `ActiveDefault` is the same shape (`EditorAvatarService` reaches `SetActive` once at
  creation), and `EditorView` needed no change for either: it already builds the `viewport-grid`
  button's checked state from `_gridMode.Enabled`.
- **The CELL follows the zoom by whole DECADES, copying Unity's own scene grid**
  (`GridMath.ResolveLevels`): every 10x of zoom divides or multiplies it by ten, anchored so that
  `Grid.Size` is what the DEFAULT zoom shows - the same `CameraDragViewportSettings.DefaultSize`
  every on-screen size in this screen is stated against, so a level authored on a half-unit grid
  still opens on one. **Two neighbouring decades are drawn at once**, the coarse one whole and the
  fine one fading in as the author zooms toward it, which is the whole reason the transition is
  invisible: a single snapped step changes the entire viewport in one frame and reads as the grid
  breaking rather than subdividing. The fade reaches zero **before** the decade boundary
  (`FadeStart`/`FadeEnd`, 0.3 and 0.85 of a decade) - so nothing pops when the step finally moves,
  AND the expensive level, ten lines per coarse one, is never drawn while too faint to read. That
  second job is what bounds the object count: worst case is ~220 lines at the default cell size and
  a 16:9 viewport, inside the `ResourceSettings.InframeCapacity` reserve shared with the gizmos, the
  marching ants and the collider overlays.
- **A fine line whose index is a multiple of ten is SKIPPED** - a coarse one already draws it, and
  two lines in one place blend the colour twice, so every tenth line would read as brighter. The
  skip is conditional on the coarse level actually being drawn, or it would punch a hole every ten
  cells. What is left is exactly the Unity look: major lines whole, minor ones at the fade.
- **Virtualization is the rest of the implementation** (`Utils/GridMath`, `Tests/GridMathTests`): the
  grid is infinite and only its intersection with the camera rect exists as objects, so the line
  count follows the SCREEN and panning across ten thousand cells allocates nothing after the first
  frame. A line's world position is its index times the cell, never an accumulated sum. Past
  `EditorSettings.World.GridMaxLinesPerAxis` a LEVEL switches itself off rather than being thinned,
  and the two resolve **independently**: a viewport holding no coarse line at all is ordinary at a
  large authored cell, and dropping a readable fine level with it would be a bug - only both failing
  draws nothing. Within one level, one axis failing drops both - half a grid reads as a bug, not as
  a limit. With the decades that cap is a guard rather than the working limit; the cell follows the
  zoom, so the count stays in one order of magnitude however far the author travels.
- **The HUE is never authored: it is the inverse of the camera background of the CURRENT FRAME**
  (`LevelFrameState.FrameBackground`, the same value `EditorCameraService` paints the camera with),
  so a level animating its background carries the grid with it instead of letting it disappear into
  one. **The background's own ALPHA is dropped, never multiplied in** - a level fading its background
  out would otherwise fade the grid out with it, and a guide that vanishes while the content it
  guides is still on screen is worse than no guide; the alpha is `Grid.Opacity`, whole. The settings
  asset is left owning one number, the thickness, which scales with zoom exactly as a gizmo handle's
  does - a line that thickens as the author zooms in reads as content rather than as a guide.
- **Every line shares ONE layer** (`ValueRules.MinLayerGrid` = 1250, between the selection band and
  the gizmos), unlike every other overlay here, which spends a `LayerPolicy` slot per piece. Those
  need distinct layers because their pieces overlap in different colours; a grid's lines are one
  colour, so the only place ordering could show is a crossing, where both answers look identical.
  The band itself is the point: above every authored layer (the grid is a backdrop for content),
  below the handles dragged across it.
- **Snapping: the magnet stays the switch, the grid only sets the STEP** - and the step is **half a
  cell** (`GridMath.SnapStep`). An author lines content up on the intersections and on the cell
  centres in equal measure, and a full-cell step makes whichever of the two the object did not start
  on unreachable. **The cell is the one the zoom resolved**, and which of the two decades it is is
  `Levels.SnapCell`'s answer: the fine one while it still reads as a grid, the coarse one once it
  has faded past `SnapVisibilityThreshold` (half) - snapping to lines the author cannot see is the
  same defect as ignoring lines they can, the other way up. `GizmosInputService` resolves it through
  the same pure `ResolveLevels` rather than reading `GridOverlayService`, so the two cannot disagree
  and neither is a frame stale. Only `GizmosMode.Position` is affected; rotation/scale/anchor steps keep their
  `EditorSettings.Gizmos.SnapConfig` constants, which is also what applies to position with the grid
  switched off.
## Seeing the colliders (`SelectionColliderOverlayService`, `ColliderViewModeService` +
`ColliderOverlayService`, `Utils/ColliderOverlayMath`)

A `ShapeObject`'s hitbox is its `ColliderId`, an id that need not agree with what it draws - the
selection border shows the object's RECT and says nothing about it, so before this nothing in the
editor could answer "where is the collider". Two overlays answer it, both made of ordinary inframe
render objects like the grid and the gizmos, and both drawing while playback is paused.

- **Per selection** (`SelectionColliderOverlayService`): the collider of every selected object, at
  the louder of the two opacities. **Off by default**, behind the one preference here that starts
  false - `GameEditorSettings.Selection.PreviewColliderOnSelect` (Settings > Game Editor). It is a preference
  rather than a session toggle for `GridSize`'s reason (it describes how the author works), and it
  starts off because the fill covers the object they have just picked and are about to work on.
- **The whole frame, behind a session toggle** (`ColliderViewModeService` + `ColliderOverlayService`,
  `viewport-colliders` beside `viewport-grid`, plus the `Toggle Collider View` command). Session
  state for `GridModeService`'s reason: which hitboxes are on screen right now is the current view,
  not a preference.
- **The global one walks the collision jobs' own arrays** - the frame's `ShapeIndexSpace`,
  `ColliderIds`, `ShapeIndex2Index`, `GlobalActiveMasks`, `GlobalTransforms` - never the authored
  model, so what is drawn and what is tested cannot disagree. Its own overlays are shapes in that
  same index space and do not draw each other only because every inframe object is registered with
  `ColliderId` Null (`ShapeInstancesGroup.AddInframe`). The **player's own circle**
  (`OverlapDetectionProvider.CircleData`) is collected alongside them, from the same value the
  collision pass tests with.
- **Nothing is drawn for an object with no collider, or an inactive one**, and that absence is the
  feature: it is how an author learns a bullet is decoration. `Active` gates collision too, so an
  inert hitbox must not read as a live one.
- **An overlay is a ROOT object carrying the target's OWN composed transform**, not a child parented
  to it - parenting would fold size and anchors in a second time. Handing the transform over
  unchanged is correct only because collision and rendering now share one mapping (see `GamePlayer`'s
  CLAUDE.md on `CollisionUtils.LocalToGlobal`); `Utils/ColliderOverlayMath` is deliberately the one
  place that could ever introduce a conversion, and it introduces none.
- **Its own layer band**, `ValueRules.MinLayerColliders` = 1400 (above the grid, below the handles),
  one `LayerPolicy` slot per fill rather than the grid's single shared layer: translucent fills at an
  equal z pick their own draw order and flicker.
- **Off-screen fills are culled and the count is capped.** Culling is against the camera rect, so the
  count follows the SCREEN (the grid's rule); past `EditorSettings.World.ColliderViewMaxObjects` the mode
  switches ITSELF off with a message rather than drawing some of them - a partial answer to "where
  are all the colliders" reads as a complete one. That cap sits inside
  `ResourceSettings.InframeCapacity`, which is shared with every other overlay here; raising one
  means raising the other.
- **The hue is `GraphicsSettings.CollidersMode.Color`** (Settings > Graphics > Colliders Only Mode >
  Fill Color), shared with the game's Colliders Only mode; only its RGB is read here. The two OPACITIES stay editor settings
  (`EditorSelectionSettings.ColliderOpacitySelection` / `ColliderOpacityView`). It used to be a
  constant on purpose - a colour field is a way for a hitbox to end up invisible - and became a
  setting at the author's request; Reset Graphics is what brings the red back.

## What the bot sees (`ReflexDebugOverlayService` + `Utils/ReflexDebugOverlayMath`)

Settings → Game Editor → Player → **Show What The Bot Sees**: the reflex bot's clearance field,
the cell it is heading for and how far it believes it can get, drawn in the viewport. The bot itself
is `GamePlayer`'s (`Bots/Reflex/`) and its record is `Docs/Bots/REFLEX_BOT.md` §8 - what
belongs here is why the overlay is shaped the way it is. It is not part of the gizmo/collider/grid
mode set: it answers to four preferences on `GameEditorSettings.Player`, not to a viewport mode.

- **It COMPUTES NOTHING.** Every number is read back off the lookahead the decision came from, so
  what is on screen and what the bot acted on cannot disagree. Same rule `ColliderOverlayService`
  follows by walking the collision jobs' own arrays rather than the authored model - an overlay
  that re-derives its subject is an overlay that can lie about it.
- **A `BaseInframeService`** (`Services.Root.Utils`), like the grid and the collider view, so it
  keeps drawing **while playback is paused** - which is most of when an author looks at it, and
  the one state where the bot's decision is completely stable.
- **It draws the REFLEX bot and nothing else**, which is why it asks `BotService` for that driver by
  name rather than through `IBotDriver`: a clearance field is what this bot happens to think in, not
  what a bot is. Another kind playing draws nothing at all.
- **The ramp is the design.** `ReflexDebugOverlayMath` reads clearance and answers with a colour,
  running red at zero clearance through to fully transparent at the influence radius - so a cell
  the bot considers safe draws nothing, and what an author sees is exactly the shape of the danger.
  The math is out of the service for the same reason `ColliderOverlayMath`/`GridMath` are: testable
  without a `LevelState`.
- **A master OFF with three parts ON.** Opening the master is meant to show the whole picture at
  once and the parts exist to take pieces of it away again, so defaulting a part off would make the
  master do nothing. Band `ValueRules.MinLayerBotDebug` (1450) - above the colliders, below the
  gizmo handles.
## Viewport gizmos (read all four services together - they only make sense as a set)

The editor's on-canvas drag handles. **Nothing here touches Unity's `OnDrawGizmos`/Editor gizmo
API** - handles are ordinary inframe render objects (`LevelStateBuilder.AddInframeShape`),
parented to the selected object itself exactly like `MarchingLinesPool`'s dashes, so
`BuildInstancesJob`/`BuildInstancesParentingJob` compose their world transforms for free. That's the
central design decision: the overlay places handles in the object's own **local** space, and
hit-testing reads each handle's already-composed `GlobalTransforms` entry instead of doing manual
matrix math.

- **A handle inherits the object's position and rotation, never its scale.** Every
  `GizmosShapeFactory.Build*` takes `unscale` (`GizmosMath.InverseScale`: 1/scale, sign kept,
  magnitude floored at `SelectionBorderMath.MinScale`) and multiplies lengths, offsets and the
  piece's own scale by it, so the composed piece has a positive scale and a constant on-screen size.
  Inheriting the scale mirrors the handles under a negative one: the X arrowhead points back at the
  origin whenever exactly one scale component is negative, and `TryHitShaft` misses a shaft whose
  composed scale is negative.
- **Anchor handles sit on the PARENT's rect** (`GizmosMath.AnchorHandleLocal`: the parent's
  `GetAlignmentPoint(anchor)` carried into the object's local space), which is the space the drag
  normalizes against. A handle placed on the object's own rect moves at `object FullSize / parent
  FullSize` times the cursor and the other way under a mirrored object. A **root object gets no
  anchor handles**: the parenting job never applies a root's anchors, so dragging them would change a
  number and nothing on screen. The anchor arrows follow the PARENT's axes too, the ones the drag is
  constrained along: each piece takes `frameRotation = parent.rotation - object.rotation`, which
  works because `Apply` adds rotations and multiplies scales component-wise.
- **Every division in `GizmosMath` is signed and zero-safe** (`SafeDivide`): a mirrored parent is
  undone by dividing by its negative extent, and a zero extent (a group node's zero
  `defaults.size`, a scale animated through zero) answers no change instead of infinity.
- **Anchors normalize against the PARENT, never the object.** An anchor edit resizes the object it is
  on, so dividing the world delta by the object's own size makes the next pointer move divide by a
  different size: the value oscillates on every move and still settles near the right place on
  release. Pivot is the one mode that takes the object (`self`), since a pivot lives in its own
  rotated box.
- **Hit-testing** (`GizmosInputService`): Center and Ring are tested in their own pass BEFORE the
  shafts, for every object, because the small Center sits inside the arrows' combined rect and a click
  meant for the middle must win. `AxisX`/`AxisY` are never queried: `ShaftX`/`ShaftY` carry one rect
  over the WHOLE arrow in the shaft's local space (thickness x `hitSizeOffset.x` across, the drawn shaft
  being a couple of pixels; `hitSizeOffset.y` x thickness past the tip, to cover the head; nothing
  behind the origin). `CollisionDetection.PointRectangle` takes the rect CENTER, not a corner. Center
  and Ring alone take the real-collider path (the same pipeline as `CollisionPointShapeJob`: AABB
  early-out, then `PointTriangle`), with the scale inflated by `colliderInflate` because the authored
  collider preset is inset from the rendered quad; Ring tests the filled `Circle` collider, not the
  drawn `Circle_T16`, so the whole disc is grabbable.
- **`BaseScale` is 0.5 and lives in `GizmosOverlayService`**: the handles read oversized on a phone's
  viewport. Halving there keeps every mode in proportion, which `GizmosShapeFactory`'s per-mode
  constants would not, and it cannot move into `Gizmos.Scale`'s default, because that number is the
  author's (a written settings file keeps its 1).
- **Inside Prefab Mode the overlay reads the selection as empty**: `SelectedIds` then holds the open
  TEMPLATE's ids, unique only in that scope, so one could equal a level object's id and a handle would
  grab the wrong object. It is read as empty rather than returned from early, so the teardown clears
  what the transition left behind.

- `GizmosModeService` - single source of truth: `ActiveMode` (`GizmosMode`: None/Position/Rotation/
  Scale/Size/Anchors/Pivot, the 7 mutually-exclusive `gizmos-*` toolbar buttons in `EditorView`) plus
  `SnapEnabled` (the independent `gizmos-magnet` toggle, **on by default**). `None` isn't "gizmos
  off as a feature" - it's the plain-selection mode where only `InframeSelectionService`'s border
  shows. Emits `OnModeChanged`/`OnSnapChanged` (UniRx).
- `GizmosModeKeybindingService` - binds `ShortcutId.GizmoNone`..`GizmoPivot` to those 7 modes 1:1
  (1 = None). Guarded by `UIFocusUtils.IsEditingText` like `DeleteSelectionService`'s Delete -
  without it, typing a digit into any number field would switch the active gizmo.
- `GizmosOverlayService` - a `BaseInframeService` (`Services.Root.Utils`), so it runs **regardless
  of pause**, same as the selection border; only the *ability to drag* is pause-gated, in
  `GizmosInputService`. Reconciles one handle set per selected+in-frame object (same per-object
  `Reconcile` shape as `InframeSelectionService`, generalized from always-4 pieces to N-per-mode).
  Every piece gets its **own** layer out of a `NativePool<float, LayerPolicy>` - distinct per piece,
  not per handle set, so a shaft and its own head meeting at the tip don't z-fight. Exposes
  `ActiveHandles` (keyed by the **selected object's** id, not the handle ids) for hit-testing. Its
  `Config` (snap steps: position/rotationDegrees/rotationRadians/scale/anchorPivot) is the only
  numeric config this feature puts on `EditorSettings`; handle *shape* geometry stays as local
  consts inside `GizmosShapeFactory` so each mode can be tuned independently.
- `GizmosInputService` - turns a grab-drag-release gesture from `EditorInputCameraView` into exactly
  the `OpKeyXxx`/`OpKeyXxxValue` operations the rest of the editor already uses. Its public
  `IsDragging` exists for one consumer: `EditorAvatarService` denies avatar input while a handle is
  held - the two no longer share a button, but a handle drag is an authoring gesture and the avatar
  must not wander off mid-drag because the steering button happened to be down (`ClaimPointer` only
  reaches this view; the avatar reads the mouse straight off the Input System). **Dragging itself
  creates no operation**: each tick writes the live value straight into the object's own native
  keyframe slot, bypassing undo/redo entirely, so the ordinary per-frame `Simulate` moves both the
  object and its handles - there is no separate "live preview override" render path to maintain. The
  real operation is executed only on release. Hit-test margins live on `EditorSettings`
  (`HitTestConfig`) rather than as consts, because the right padding depends on real on-screen handle
  size. Grabbing a `ShaftX`/`ShaftY` is translated to `AxisX`/`AxisY` inside `TryHitTest`, so nothing
  downstream needs to know shafts exist separately.
- `Utils/GizmosMath` - pure math converting a world-space drag delta into whichever local space the
  target track actually stores: `WorldDeltaToLocal` (anchored position - unrotate/unscale by the
  **parent**), `WorldDeltaToAnchorDelta` (normalized, by the parent's `FullSize`),
  `WorldDeltaToPivotDelta` (normalized, but by the object's **own** rotation/size, since pivot lives
  in its own box), plus the snap helpers. Every function is the inverse of a specific step in
  `RectTransform2D.Apply`/`GetAlignmentPoint` - read those first, and keep the pairing if either
  side changes. Covered by `Tests/GizmosMathTests`.
- `Utils/GizmosShapeFactory` - returns the local `RectTransform2D` for each handle piece
  (`BuildAxisShaft`/`BuildAxisArrowHead`/`BuildCenterHandle`/`BuildRotationRing`/`BuildScaleShaft`/
  `BuildScaleHandleBox`/`BuildScaleCenterHandle`); the caller owns which texture/color renders it.
  Each mode's geometry constants sit in their own `#region` deliberately, so tuning Position's arrow
  length can't disturb Scale's numbers. Every `Build*` takes a `sizeMultiplier` that
  `GizmosOverlayService` recomputes each `Tick` from the camera's `orthographicSize` +
  `GameEditorSettings.Gizmos.Scale`, keeping constant **on-screen** size at any zoom.

## The selection border (`InframeSelectionService` + `MarchingLinesPool`)

- **`MarchingLinesPool`** is the shared "marching ants" dashed-line renderer both
  `InframeSelectionService` (object selection outline) and `InframeCameraRectService` (camera bounds
  overlay) build their overlays out of; it owns the actual inframe render objects, callers only hold
  `MarchingLineChildrenHandle`s. Thickness and dash step are **per line**, which is what lets the
  selection border give its four edges four different ones. Why the dash count ignores the offset is
  in `EDITOR_VIEWS.md`, "Models".
- **The border is drawn at a constant on-screen weight**: `InframeSelectionService` multiplies
  `EditorSettings.InframeSelectionLine[Thickness|StepLength]` by the camera's zoom (the same
  `orthographicSize / CameraDragViewportSettings.DefaultSize` factor gizmos and the grid use) and
  divides the selected object's own `scale` back out, per axis - the dashes are that object's
  CHILDREN, so `RectTransform2D.Apply` would otherwise multiply their weight by it. Both settings
  therefore read as "how wide on screen at the default zoom", not "how wide in the level".
- **Its `size` is deliberately not divided out**: the border has to describe the rect - except for an
  EFFECT, which is outlined by the box its particles occupy instead (`BoxOf`, the same answer the
  picker gives, so what an author clicks and what they then see outlined are one box). That box
  carries an OFFSET as well as a size, since particles go wherever they were emitted rather than
  staying centred on the emitter, and the service remembers the last one each selected effect was seen
  at - a scrub reinitializes the graph, so the frame after one has no particles to measure and the
  border would otherwise blink out and back. A bare rect and a prefab placement keep their zero and
  outline nothing worth seeing; they are selected from the hierarchy.
- **Each corner is covered by exactly one strip**, and opposite edges run the SAME way rather than
  around the perimeter: dashes are cut from a strip's own start, so walking the outline in a circle
  gave the four edges a four-fold rotational symmetry with no mirror in it - which at one or two
  dashes an edge is a swastika and nothing else. See `SelectionBorderMath` (`EDITOR_VIEWS.md`,
  "Selection border") and `Docs/Issues/OBJECT_SIZE_DEFAULTS_HISTORY.md`.
- **The geometry is `Utils/SelectionBorderMath`** (covered by `Tests/SelectionBorderMathTests`),
  including the `MaxDashesPerStrip` cap - zooming in shrinks the world-space step, so a level-sized
  object would otherwise be cut into unboundedly many dashes, each a real inframe object.
- Both `InframeSelectionService` and `InframeCameraRectService` subclass `BaseInframeService`
  (`Services.Root.Utils`) and read `defaults.xxx` as the fallback for zero-keyframe slices - see
  `Docs/Architecture/KEYFRAME_FALLBACKS.md`.
