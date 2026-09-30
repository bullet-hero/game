# Changelog

## gv 1.1.0 - 2026-09-30

sv 1.1.0 · mg 2

### Technical

- Settings, both kinds of statistics and a level's `metadata.json` are written at model generation 2
  (`V2_SimplifyEntrance`). A 1.0.0 file opens through its migrator, but 1.0.0 refuses anything 1.1.0
  saved - a whole level folder included, because its meta moved
- `Share` replaces the scattered export buttons: one searchable modal with Archive (folder, tar.gz,
  zip, protected or encrypted zip), Afterbeat and Steam Workshop, each running its own readiness
  check. The export blocks left the Dangerous tab, and a Workshop re-publish updates the same item
- Resource collections: a Library tab in the editor settings (My library, My collections, Workshop),
  a Collections tab in Level Settings to import one with its dependencies or build one from the level,
  and a conflict dialog when the level already holds a different copy
- A level, each of its resources and now its cover declare AI generation as Not specified / No / Yes,
  and the menu's level card says when anything inside is AI-generated
- A Sandbox screen with a six-step tutorial, a hand-driven attack board and a one-time offer on first
  launch, plus a placeholder built-in `tutorial` level and its own completion statistics
- Simplified Chinese, all 3386 keys. Noto Sans SC/TC are subset to GB2312 and Big5, so the four UI
  font files are 14.98 MB, down from 35.5
- Controls: the device used last leads, dash and pause work from any active device, and the priority
  list and manual device choice are gone. Tilt is read against gravity with the phone flat as rest and
  needs no calibration, every gamepad button but Start/Select dashes, and stopping on release is per
  device (mouse on, touch off)
- A Quick Setup screen on first launch and from the menu - performance, effects, language and volume
  presets, with the platform default always one of them. Advanced settings sections start folded
- Colliders Only mode (Settings, Graphics): a played level draws only its hitboxes as flat fills on a
  plain background, and the run counts like any other
- Knockback travels 7.5 units, down from 10 - one full dash - and a dash right next to the cursor
  always fires. Zen takes hits without spending lives, and bullets passing through is a separate
  `No Collision` option with its own statistics
- Android falls back to OpenGL ES 3 when a device has no Vulkan, and the manifest no longer requires
  Vulkan - the 0.16.0 build had hidden the game from such devices in the store

### Steam

The first update after the release, and a big one

Levels and collections can be published to the Steam Workshop straight from the editor. The Share button now holds every way to send a level: an archive, an Afterbeat level or the Workshop. Publishing the same level again updates the item you already have

Collections are sets of reusable resources - prefabs, themes, shapes, effects and the media they use. The editor has a Library for them, and a level can take a whole collection with everything it depends on. Workshop collections you subscribe to show up there by themselves

There is a Sandbox in the main menu now: a tutorial for moving, dashing and dodging, and a board to throw attacks at yourself by hand. The game offers the tutorial once, on first launch

Quick Setup picks performance, screen effects, language and volume on one screen. It opens by itself on first launch and is always in the menu

Colliders Only mode is in Settings, Graphics. A level draws nothing but what can hit you, which is good for learning a hard section. A run there counts like any other

The game speaks Simplified Chinese

Controls got simpler: the device you touched last leads, and a dash or a pause works from any of them. Every gamepad button but Start and Select dashes. The mouse stops the avatar when you let go, touch does not, and both can be switched

Knockback after a hit is shorter, 7.5 units instead of 10, and a very short dash near the cursor now always fires. Zen mode takes hits again without spending lives. If you want bullets to pass through you, that is the new No Collision option

Files saved by 1.1.0 do not open in 1.0.0. Files from 1.0.0 open as before

### Google Play (en)

- A Sandbox with a tutorial: moving, dashing, dodging
- Quick Setup: performance, effects, language and volume on one screen
- Colliders Only mode for practice: a level draws only what can hit you
- Chinese language
- Phones without Vulkan can install and play again
- Tilt needs no calibration: the phone lying flat is rest
- A second finger always dashes and no longer presses buttons
- A shorter knockback, and a short dash always fires
- Editor: collections, a library and one Share button

### Google Play (ru)

- Песочница с обучением: движение, рывок, уклонение
- Быстрая настройка: графика, эффекты, язык и звук на одном экране
- Режим "Только коллайдеры" для тренировки: уровень рисует только то, что может задеть
- Китайский язык
- Игра снова работает на телефонах без Vulkan
- Наклон без калибровки: покой - телефон лежит на столе
- Второй палец всегда делает рывок и больше не нажимает кнопки
- Отброс короче, короткий рывок срабатывает всегда
- Редактор: коллекции, библиотека и одна кнопка "Поделиться"

### itch.io

The first update after the release, and a big one

#### Sharing and the Workshop

- The `Share` button holds every way to send a level: an archive (a folder, tar.gz or zip, optionally with a password), an Afterbeat level or the Steam Workshop
- Levels and collections can be published to the Workshop from the editor, and publishing again updates the same item
- A level, each resource in it and its cover can say whether they were made with AI. The level card shows it when anything inside was

#### Collections

- A collection is a set of reusable resources: prefabs, themes, shapes, effects, textures, fonts and audio. The editor's Library keeps yours, and the Workshop ones you subscribe to
- A level can take a whole collection with everything it depends on, or give its own resources away as one

#### Playing

- A Sandbox in the main menu: a six-step tutorial and a board to throw attacks at yourself by hand
- Quick Setup: performance, screen effects, language and volume on one screen, opened on first launch
- Colliders Only mode (Settings, Graphics): the level draws only its hitboxes, for learning a hard section
- Knockback is 7.5 units instead of 10, and a short dash near the cursor always fires
- Zen takes hits without spending lives, and `No Collision` is its own option for bullets passing through
- Simplified Chinese

#### Controls

- The device you touched last leads, a dash or a pause works from any of them
- Tilt reads the phone lying flat as rest, no calibration
- Every gamepad button but Start and Select dashes
- The mouse stops the avatar when you let go, touch does not. Both can be switched

#### Android

- Phones without Vulkan can install and play again, the game falls back to OpenGL ES 3

Files saved by 1.1.0 do not open in 1.0.0. Files from 1.0.0 open as before

## gv 1.0.0 - 2026-09-27

sv 1.0.0 · mg 1

- The release. From here on a level, settings or statistics file opens in every later build - a
  format change comes with a migrator - and a file written by a newer build is refused with a request
  to update instead of being half-read

## gv 0.16.2 - 2026-09-24

sv 0.16.2 · mg 1

## gv 0.16.1 - 2026-09-24

sv 0.16.1 · mg 1

- Leaving a nested prefab no longer throws `Collection was modified` when the outer template had a
  selection to restore

## gv 0.16.0 - 2026-09-23

sv 0.16.0 · mg 1

- A level animating its aspect costs 19 ms a frame on Android, down from 30-45. The camera is now
  permanently full-screen and the letterbox is applied when the frame is composited, so URP stops
  reallocating its render targets on every frame the bars move

- The display stays awake while a level plays, and takes the system timeout back the moment playback
  pauses. `Screen.sleepTimeout` was never written at all, so a run steering with a held stick - and
  every bot run, which touches nothing - was counted as idle and the phone locked mid-level

- A low-memory warning is held until the level stops instead of being answered inside it. Android's
  `onTrimMemory` was running `GC.Collect` plus `Resources.UnloadUnusedAssets` on the main thread
  where a device capture measured them at 163 ms and 715 ms - two frames of 735 ms and 523 ms in
  thirty-three seconds of play, each one losing the run. Under real pressure the process can now be
  killed during a level, which is the trade being made

- The game camera writes its viewport rect only when the rect it lands on moves by a whole pixel.
  It was written every frame from a continuous float, so URP's render graph reallocated every
  intermediate target sixty times a second even while the level's aspect stood still

- The Licenses modal folds. Both heading levels are foldouts now and both are larger than the entries
  under them - the level's own resources open, everything shipped with the game starts shut

- A double click on a timeline clip near the viewport's edge no longer drags the object a lane up and
  swallows the click. The edge scroll waits 0.3 s and a double click is allowed 0.35, and the scroll
  was armed on the press - so the view travelled under a pointer that never moved, and the growing
  delta committed a layer change by itself. It is armed when the drag is recognised now

- Opening another level from inside the editor rebuilds the object list, and a Prefab Mode session
  does not outlive the level it was opened in. `LevelInitialized` used to fire one line before the
  flag it announces, so every surface guarding on that flag returned early from inside the very
  notification meant to rebuild it

- `Ctrl+Shift+A` drops every selection at once - objects, keyframes, audio and beat - and
  `Ctrl+Shift+E` leaves every open Prefab Mode session. Both already had a button in the viewport
  overlay, which is hideable and nowhere near the timeline; both rebind like any other shortcut

- The effect picker offers **None**, so an object's effect can be taken back off. Once a value was
  set, nothing in the picker could clear it

- `--autosave on|off` forces the editor's autosave for one process without writing the setting back.
  Unset, the tick box still decides - `Docs/LAUNCH-ARGUMENTS.md`

- Deleting a resource deletes its licensing record. The record used to outlive the resource, so the
  Licenses modal went on crediting somebody for something the level no longer had - and it cannot
  tell, being opened from the level card where `metadata.json` is the only file in hand. Undo puts
  the record back at the index it held; the publish check for records a level arrives holding stays

- An effect emits in the direction its own object points, and a scrub redraws what playback drew. The
  local VFX graph had two inputs marked World inside a Local system, so the jet was pinned to world
  space and every replayed step took one angle instead of its own - a curved trail while playing and
  a straight one after a step backwards, on the same frame. Probed per step: 0 degrees and 90 degrees
  both landed the particle at world `(2, 0)`; the same pair now reads local `(5.000, 0.000)` on both
  paths

- An emitter shape that is not a Point - Circle, Line, Cone, Torus - rotates with its object. It used
  to stay world-aligned, so a rotated effect spawned along axes that had nothing to do with it

- A level effect keeps simulating while it is off screen, so particles authored to fly into the frame
  exist before they get there. The graph culled the simulation of any instance no camera saw, and
  since its bounds come from its own particles, an emitter outside the view never spawned one - which
  is why an effect could look right in the editor, where the viewport camera sees it, and be missing
  in the game. Off-screen in-frame effects now cost GPU time; slots the frame does not carry are
  still hidden

- An effect's linear force is an acceleration per second, the way the format always described it. The
  graph added it once per simulation step with no time in the multiply, so the authored number acted
  50x stronger at the shipped 50 Hz effect rate, moved by 20% if that rate went to 60, and lost three
  quarters of itself on a backward scrub. `lfrc` written before this is ~50x too strong and wants
  re-tuning - one particle at force `(1, 0)` over 1 s now travels 0.51 against 25.5

## gv 0.13.1 - 2026-09-21

sv 0.13.1 · mg 1

- Dragging a group that holds prefab placements moves what those placements place. The copies used
  to stay on the frames the placement had left, and one frame to the LEFT was enough to draw an
  anchored copy before its own start - `Frame must be at least 1` out of the frame builder, once per
  frame for the rest of the session. Dragging the placement itself was always covered

- A placement keeps reading its own keyframes from `Span.StartFrame - PlacementOffset` after its span
  is edited. Mirroring that edit into the runtime re-derived the origin as a plain start frame, which
  slid a trimmed placement's own animation against the content it places

- A level card names who wrote the music, on its own line under the level's own authors. Which
  resource gets named is a tick box on the resource's own record, `Show on the level card` - a level
  holding exactly one audio resource gets the line without ticking anything. The Licenses modal is
  unchanged and still holds everything else

- A timeline stops drawing a clip that is entirely behind another one on the same lane, and the
  order that decides which is which is a rule now rather than the order the pool happened to hand
  elements out in: a wider clip lies under a narrower one, and a selected or dragged clip sits on
  top of its whole lane. What is culled is exact-duplicate spans and clips paved over by narrower
  ones above them, and hit testing is untouched - a clip nobody draws is still clickable

- A timeline item is drawn opaque whatever alpha its colour carried. `_prefabItemTintColor` is
  `0.489, 0.319, 0.745` at alpha 1, which is what `0.55, 0.35, 0.85` at alpha 0.85 already looked
  like over the lane behind it

- A timeline gives its elements back the moment it stops being visible, and the element pool keeps
  at most 32 free ones in the panel. `display: none` takes an element out of layout and out of
  drawing but not out of UI Toolkit's own per-frame walk, so an unfolded level went on being paid
  for after it was folded back and an unselected tab cost what it cost while it was open

## gv 0.13.0 - 2026-09-20

sv 0.13.0 · mg 1

- A prefab template's root is selectable at last. Clicking its row in the Prefab timeline binds the
  inspector and the local timeline to it, so its keyframes can be edited like any other object's,
  and opening a placement lands on the root instead of on nothing. Selecting it loops autoplay over
  the template's own length. It was never a missing feature - every surface was already built for
  it, and one selection guard threw the root away before any of them saw it

- An autosave freezes the frame for half as long and writes the file once. It used to copy the whole
  level twice in one frame - once for the backup, once for the save beside it - and serialize each
  copy separately: 265 ms of frozen main thread on a 12.3 MB level, against 133 ms now, plus ~930 ms
  of thread-pool work and one full payload buffer saved per copy. The hint sweeps left the autosave
  path too, since the next explicit save recomputes them

- Every save writes its files without touching the main thread for the cleanup after them. Deleting
  the other format's stale file and rotating the backups folder both used to land mid-frame, four
  times per autosave

## gv 0.12.0 - 2026-09-20

- A theme slot carries a name now. The theme editor names whichever swatch is selected, the ThemeRef
  picker shows that name under the index, and a colour field pointing at slot 12 reads
  `12 - background` instead of `12`. A palette nobody named costs one null in the file, and a fully
  transparent slot reads as an empty box rather than as a hole in the grid

- A random vector or colour can be a SEGMENT rather than a box: two points, one roll, and the value
  travels the straight line between them instead of landing anywhere inside. That is what makes a
  random tint read as a tint and a random drift read as a direction. An axis is pinned by giving it
  the same number at both ends, and the line may fall as it advances - there is no min/max ordering
  on it, unlike every box in the format. The four corners of a texture colour still roll separately,
  or a gradient written with one segment on every corner would come out flat

- Every value field says what its modes mean. The `?` beside the Type dropdown explains each entry
  in the list it belongs to - what rolls per axis, what rolls once, what snaps to a grid, and that a
  random value is addressed rather than drawn, so a level plays the same everywhere

- `Vector4` and `Int` parameters draw a real editor. Both had none at all, so a generator taking one
  showed a placeholder and `Vector4Rect`'s W bounds could not be typed in the editor at any point

- A curve is edited by its tangents now, not just by where its points sit. The selected key grows a
  handle on each side, a broken-tangents toggle makes it a corner instead of a smooth pass, and a
  weighted side is dragged longer or shorter - the handle's distance from its key IS the weight. The
  preview line honours weights too, so it draws the curve that will actually play

- An image resource says its own tiling and offset, in four fields in its Import foldout. That is
  what every object using it samples while it has no UV keyframes of its own, so a sprite sheet is
  described once instead of on every object - and `WrapU`/`WrapV` finally have a tiling to wrap.
  Changing it does not re-read the file, unlike every other image field

- An object id counter runs to 2 147 483 647 rather than to 262 144. That cap belonged to how many
  objects a level may HOLD, while the counter measures how many ids it has ever MINTED - two
  quantities that drift apart with editing time, not with level size - and crossing it used to get
  "repaired" by clamping the counter back onto ids that were still in use. Past the new one a create
  refuses and writes nothing, and validation warns at three quarters of the range

- Coming back from a test run leaves the editor working: the camera rect, the selection border and
  the gizmo handles are drawn and alive, the preview player is there if it was there before, and the
  playhead and the speed field read what they read before Play. The run's own speed stays with the
  run, and leaving from inside a prefab comes back to the level rather than to a session that could
  not select anything

- Prefab Mode selects like everything else: ctrl-click a second clip, drag a box over ten of them
  with the Marquee the Prefab tab now carries, edit them all in one inspector, and Delete or copy
  the lot in one undo step. It highlighted exactly one object at a time and had no box at all.
  Descending into a nested template and coming back restores everything that was picked, not one row

- Dragging an object along a timeline takes its children with it, level timeline and Prefab Mode
  alike, so a hierarchy keeps its own timing instead of the children staying put and being clipped
  away by the parent that moved off them. They travel in the drag preview too, and one undo brings
  the whole subtree back. A prefab's materialized children are placed by the placement as before

- The avatar draws in front of layer 0 rather than behind it - its band moved from `(-1, 0)` to
  `(0, 1)`, so content on the layer a new object is created on is now BEHIND the player and covering
  the player is typing `1`. An Afterbeat import lands one layer higher to match
- `Q W E R T` switch the bottom panel's five timelines, left to right: level, local, audio, events,
  prefab. A press opens the panel it names rather than declining on a shut one, which is the whole
  difference from the tool keys beside it
- Tap Tempo ships with no key. It had `T`, which the tabs took; tapping is done in the Beat Grid
  window, still on `Shift+T`, and the binding is one row in Settings > Keybindings for anyone who
  wants it back
- `0` is an eighth gizmo rung that draws nothing at all - the selection stays selected, and neither
  the handles nor the marching-ants border are on top of it. `1` keeps the border
- An autosave saves the LEVEL as well as writing its copy to `backups/`, and says so in one console
  line instead of two. It was a copy alone, so an editor left running all evening had every edit in
  `backups/` and none of them in the file the level browser lists
- Clicking the last cell of the local timeline makes a keyframe on frame 60 of a 60-frame object,
  not on 59
- Packing a selection into a prefab puts its lowest root on layer 1, not on layer 0, which is
  `Prefab.Root`'s own. Every effective layer is unchanged - the placement takes the step the content
  gave up
- The parent picker opens with `In Frame` already on, outside Prefab Mode where nothing is simulated
  to be in a frame
- A generator's parameters are coloured by section: Main on the link blue, Additional on the warning
  amber, captions included, so a group is readable from any row rather than only from the one under
  its header
- The bot's debug overlay goes away with the preview player. A driver outlives the avatar it drove,
  so it went on drawing the last decision anything acted on
- The timeline tool is per tab: a blade armed on Lvl is still armed when I come back to it, and
  Settings > Game Editor > Timeline decides whether arriving at a tab resets it to Selection, which
  it does by default
- Editor playback has its own fader, Settings > Audio - the same level through the same path,
  listened to for hours instead of once, and the game's own volume is left where it was
- Leaving rect selection keeps what the box selected. The clearing ladder is two rungs now, a click
  on empty space and Escape
- Dragging a clip against the edge of a timeline scrolls the view after a moment, a marquee scrolls
  it with no delay at all, and the dragged clip or box follows the scroll
- Clicking the same point twice in a timeline steps to the clip or keyframe underneath - the walk
  the viewport already did for overlapping objects, now in all six timelines
- Deleting a level resource something still points at asks first and names the count. A resource
  nothing references is deleted straight through
- Leaving a prefab redraws the level timeline, so a folded placement's children are folded again,
  Partial included. Holding the fold button opens the Partial Folding window, which was registered
  but never adopted and so opened empty with a dead close button
- The local timeline loops over the span an object PLAYS at rather than the one it was authored
  with: a child of a lengthened prefab loops over the full range, and a child at 90 of a parent
  shrunk to 60 loops at 60
- A paste keeps a parent that is the camera or the player, those being scope-independent addresses
  that always resolve. An ordinary parent that did not come along is still dropped

## gv 0.11.2 - 2026-09-18

sv 0.11.2 · mg 1

- The fold button is a mode now, not a bool: one button per surface cycling
  `Expanded -> Partial -> Collapsed`, where "partial" is a mask of object kinds that open by
  themselves. Holding the button edits that mask, which also lives in Settings > Game Editor >
  Interface
- The frame hierarchy and the object timelines ride on one expansion state or on two, by
  `SyncTimelineExpansion`. Their initial rungs disagree on purpose - a timeline opens expanded,
  because folding there removes rows instead of merely closing them
- Audio is decoded whole in an editor session on every platform, phones included, and kept
  compressed in a game on mobile only. An editor reads its audio, and a compressed clip draws no
  waveform and seeks to the nearest packet instead of where it was asked to
- The reflex bot's `SamplingMarginRadii` is 1, down from 12. At 12 the cap was above every
  half-diagonal a corpus camera produces, so the bot rasterized itself at up to 13x its real size and
  a screen of small objects painted the field solid red
- `.nav-visible` goes on the active layer instead of the panel root, where a class flip re-matched
  every selector against the whole subtree - 119 ms on the editor screen each time WASD moved the
  preview avatar
