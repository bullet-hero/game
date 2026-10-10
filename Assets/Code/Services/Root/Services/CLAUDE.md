# CLAUDE.md - Assets/Code/Services/Root/Services

Read `Assets/Code/Services/Root/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Gamepad and keyboard navigation

Everything outside the editor is playable with a pad or a keyboard alone. `Services/
UINavigationService.cs` is the whole of it, plus `Services.Shared`'s `NavigationScan` (which subtree
owns navigation, and what it should focus) and `NavigationGeometry` (which element lies in a
direction). Registered in `RootScope` beside `SafeAreaService`/`OrientationService`, and given the
same element they get - the PANEL root, since a modal in `overlay-host` is a navigation layer as
much as a screen is.

- **A LAYER IS A USS CLASS, `nav-layer`**, read with `ClassListContains` and matched by no
  stylesheet - the `safe-area-bleed` trick. The active layer is the LAST one in tree order that is
  displayed, re-resolved every frame: nine of the eleven overlays are registered unmanaged and never
  reach `ViewManager` at all, so there is no event to subscribe to. `nav-first` picks the element
  that takes the first focus, `nav-skip` excludes a subtree.
- **THE BOUNDARY IS A BOUNCE, NOT A FENCE.** `Focusable.excludeFromFocusRing`, `NavigateFocusRing`
  and `FocusController.focusRing` are all `internal`, so the engine's ring cannot be scoped by any
  supported API; focus that lands outside the active layer is pushed back to it. `SetEnabled(false)`
  on everything else was tried and reverted - Unity's default runtime theme carries fifteen
  `:disabled` rules, so every screen behind an overlay went visibly grey, and disabling
  `overlay-host` killed Settings and the loading screen outright.
- **A PAD'S SUBMIT IS NOT A CLICK.** `Button.OnNavigationSubmit` raises the `clicked` DELEGATE and
  nothing else, and this project has 361 `ClickEvent` handlers against 25 uses of `clicked` - so the
  service synthesises a `ClickEvent`, once, centrally. **It does so only when the focused element is
  inside the active layer**: a running level claims no layer, and South is both the dash and the
  device-abstract Submit, so without that gate a dash pressed whatever the engine's ring had
  wandered onto. `LogDeclinedSubmits` prints the ones it refuses.
- **THE MOVE IS ALWAYS CONSUMED**, and the direction resolved here rather than by the engine:
  `ScrollView.OnNavigationMove` page-scrolls whenever the ring finds nothing that way, which on a
  settings page is constantly. Geometry decides (`NavigationGeometry`, cross-axis weighted so a
  column stays a column); document order is the last resort, for the holes geometry cannot answer.
  Navigation stands aside entirely while a `.unity-base-dropdown` list is open - it brings its own.
- **`.nav-visible` is this project's `focus-visible`** - set by a move or a submit, cleared by a
  mouse MOVEMENT. It goes on the ACTIVE LAYER, never on the panel root: a class toggle re-matches
  every selector against the changed element's whole subtree, so the root cost a full restyle of the
  panel per flip - 119 ms on the editor screen, where `UI/Navigate`'s WASD binding flipped it against
  every mouse movement while steering the preview avatar. A surface that draws a ring without being
  a layer (the editor's search palette and picker) claims one through `RegisterRingScope`. Whether
  the ring is DRAWN and whether the player is NAVIGATING are two facts: the second is never cleared
  by a mouse twitch, which is what lets a run finished on a pad open the result screen already
  focused.
- **`Services/InterfaceDeviceService.cs` is the "what is the player holding" half**, and is
  deliberately not `ControlDeviceResolver`: that one answers who steers the AVATAR and is gated by
  the player's own checkboxes, the platform and the hardware, all wrong for a menu. It samples
  edges and stick deflections (never `wasUpdatedThisFrame`, which a connected pad reports every
  frame), hides the mouse cursor while a pad leads - enforced per frame, then handed back ONCE so
  `KeyboardMouseDriver`'s own hide-while-steering keeps working - and reports every switch. What
  DRAWS that switch is `Services.Menu`'s `DeviceToastView`, bottom right of the main menu for a
  second, using the same `.controls-device-icon--*` picture Settings does - and it lives in that
  assembly rather than in the panel root beside the stats overlay because it belongs to ONE screen:
  it is an orientation aid for a session that has just started, and over a running level or the
  editor it would be a notification about something the player is not thinking about. The FIRST
  answer of a session is never announced (`Services.Shared`'s pure `InterfaceDeviceTracker`):
  arriving with a mouse is the case nothing needs to be said about.
- The traps behind each rule of the service: `Docs/Architecture/UI_NAVIGATION.md`.
- **The editor is not navigable and gains an exit instead** - `Services.GameEditor`'s
  `EditorEscapeService`, on Back and on the pad's Start.

## Central services (read these first)

### The UI renders into its own texture, and that is not a preference

**The UI is not a screen-space overlay panel.** UI Toolkit's rendering is broken in the presence of
URP post-processing, Bloom most sharply, and *neither* way of drawing an overlay panel survives it:

- Drawn by URP (`DrawScreenSpaceUIPass`), its stencil-based clipping silently fails - a `ScrollView`
  or an open dropdown is laid out and clickable but invisible or unclipped. Only once the camera
  needs an intermediate texture, i.e. only with post-processing on, which is why the menu was fine
  and Game/Editor were not.
- Drawn by the engine instead, clipping works but Bloom scales the whole UI into a corner by exactly
  its `Downscale` factor.

Owning the target removes the question: the stencil lives in our own texture and no pipeline state
decides where the UI lands. `OverlayUIPanelService` owns the texture and the panel wiring (including
the screen-to-panel input mapping an offscreen panel needs); `Shared`'s `OverlayUICompositeFeature`
plus `OverlayUIComposite.shader` composite it. Every alternative measured and rejected is in
`Docs/Issues/UI_OVERLAY_HISTORY.md`. Cost: one full-screen RGBA + depth-stencil target and one composite pass per frame.

**The composite pass owns its viewport and paints the letterbox bars.** It runs at `AfterRendering`,
which URP records after `FinalBlitPass` - so it inherits that blit's viewport, `camera.pixelRect`,
and on a letterboxed screen (`GameCameraService` writes `camera.rect` every frame for `ScreenLimit`)
render graph merged the two and squeezed the UI into the game frame while the panel's layout and
hit-testing stayed full-screen. **Camera bounds letterbox the LEVEL, never the UI** - the HUD,
Settings and the loading screen all span the whole screen, which is also the only shape that works
while a modal covers a still-running game. The bars are painted by the same pass because nothing else
clears them: URP imports the backbuffer with `clearOnFirstUse` off, so the region outside the frame
is never resolved on a tile-based mobile GPU and flickers with old frames. `Shared`'s `LetterboxRects`
is the decomposition.

### Anti-aliasing is authored as a setting

`UserSettings.Graphics.AntiAliasing` (SDK), applied by `AntiAliasingApplier`. **A phone defaults to
no anti-aliasing** (`GameSavesFlow.ApplyPlatformGraphics`, on a fresh settings file and on every
graphics reset). MSAA is out because the level renders into an offscreen target, URP takes the
camera's MSAA from that target, and on a release build MSAA 2x cost the phone its 60 fps while FXAA
left the GPU half idle - `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`. FXAA, the phone default before
that, is out because it keeps URP's post-processing pass scheduled on levels whose own stack is off
(see `AntiAliasingApplier` below), for edges a ~400 ppi panel barely shows. A settings file already
on disk keeps whatever it holds. **MSAA** is the model's default and the desktop's,
and the reason is the shape rework rather than taste: level content is per-shape baked geometry, so
every edge that aliases is a real geometric edge - the one case multisampling resolves exactly, at
full sharpness, on every platform this ships to. It would have bought nothing back when a shape was
alpha-painted into a quad.

**FXAA** is the alternative offered, for one reason: its cost is a single full-screen pass no matter
how much the level overdraws, while MSAA's blending resolves per sample and therefore grows with
transparent overdraw - the trade a weak phone running the 1000-shape menu background actually faces.

**TAA/STP are deliberately not offered at all**: ghosting behind fast-moving bullets is a readability
problem in this genre, and the jitter fights the Glitch effects. HDR ships **off** everywhere
(nothing drawn needs values above 1, and it doubles the bandwidth MSAA multiplies). Depth priming
stays off unconditionally - measured as a loss on this content - so URP's "no priming under MSAA"
rule costs nothing here.

- `Services/ErrorReportService.cs` - app-wide crash/error catcher, registered **first** in
  `RootScope` for eager exception-hook wiring (see Composition root above). Hooks three sources:
  `Application.logMessageReceived` (`LogType.Exception`), `AppDomain.CurrentDomain
  .UnhandledException` (marshalled onto the captured `SynchronizationContext` since it isn't
  guaranteed main-thread), and `UniTaskScheduler.UnobservedTaskException`. Keeps its own rolling
  `CircularBuffer<string>` of every log line since launch (capped by `UserLoggerSettings
  .MaxReportEntries`) - separate from `UserLogger`'s buffer, which only fills from explicit
  `Debug`/`Info`/`Warn`/... calls and stays empty outside `GameEditor`. Publishes `Models/
  ErrorReport.cs` (`ErrorSource` enum: Exception/UnhandledException/UnobservedTaskException, plus
  `Message`/`StackTrace`/`Time`/`FullText`) via `OnError` (UniRx `Subject`) for `ErrorView` to show.
- `Services/CollectionsService.cs` - the player's resource COLLECTIONS: folders under
  `persistentData/resources/collections/<guid>/` (manifest `collection.*`, the four data kinds in their
  own subfolders, media in `media/`), plus subscribed Workshop items read in place. Sources are
  `ICollectionSource`s built by `RootScope.BuildCollectionSources` (`local`, and `workshop` when the
  build's spec has a Workshop level source) - the level-source pattern, confidence included. It owns
  create / save / delete (writable only), archive import and export (the SDK's `CollectionArchive`) and
  `CopyInto`, which runs the SDK's export planner so a copy always carries its CLOSURE and its credits.
  `AddMedia` puts a file from the device into a collection as a new texture, font or audio under a fresh
  id and a free name in `media/` - bytes in, since an Android pick is a SAF uri - and adds nothing when
  the collection already holds the same bytes (the SDK's `MediaFingerprints`).
  It keeps its own `SerializationService`: the shared one is not safe across concurrent callers. The
  format and planners are the SDK's `Services/Collections`; the plan is
  `Docs/Plans/WORKSHOP_COLLECTIONS_PLAN_COMPLETED.md`.
- `Services/ResourceLibrary.cs` + `ThemeLibraryService` / `EffectLibraryService` / `ShapeLibraryService` /
  `PrefabLibraryService` - ONE generic library per data kind. An entry (`LibraryEntry<T>`) is a model
  plus where it came from: the personal library (`persistentData/resources/<kind>/<Id>.json|bson`,
  root id `library`, writable) or a collection (writable only when the collection is). The personal
  library is treated as a one-resource collection everywhere downstream, which is what gives
  `Services.GameEditor` ONE import path (`CollectionImportService`: closure, conflicts, one undo step)
  instead of the two contradictory ones it had. `ById` answers first-wins; `Entries` keeps every copy,
  so a browser can show the same prefab from two sources. The list rebuilds on
  `CollectionsService.EntriesUpdated`. `Save` still refuses an existing id - no silent overwrite, it is
  the export-from-a-level gesture - while `Put` is the Library editor's write-back: over the personal
  file (keeping its format) or into the player's own collection. `Folder` names the personal folder. And
  `Fetch` skips a file whose payload id disagrees with its file name. A shape is also a COLLIDER: one
  library feeds both of `ShapeObject`'s ids, and there is no collider library of its own.
- `Services/LocalizationTextService.cs` - **the one path from a key NAME to localized text in
  C#**. It lives here because this is the layer that already reaches `UnityEngine.Localization`
  (`SettingsApplier` mirrors the language into it), it outlives every screen swap, and all three
  screen assemblies reference the interface it implements. UXML binds by numeric entry id and needs
  nothing from here; everything a screen builds in CODE does - a generator's `NameKey`, an
  operation's `OperationNameKey`, a rule's message, an enum dropdown's choices. `HintService` was
  this path for hints alone and is now one caller among many. It consults `BuildSpecService` first
  and the string table second, which is how a build answers a key no other build may contain (`Docs/Architecture/BUILD_SPECIFICATIONS.md`).
- `Services/LevelProtectionService.cs` - the passphrase cache for protected levels, and it never
  touches a disk. A protected level would otherwise ask on every open: once for the menu and once
  more for the editor, and again every time autosave fires. **What is NOT here is the point** -
  nothing serializes it (no settings file, no save), nothing logs it (no bug report, no console),
  and it is a `char[]` rather than a `string` so it can be ZEROED. Session-lifetime only. See
  `Docs/Issues/ARCHIVE_HISTORY.md`.
- `Services/InframeCursorService.cs` - the cursor is **a real inframe object in world space**,
  exactly like the avatar, not a UI overlay: it is drawn by the same renderer as the level, so it
  letterboxes with the level, scales with the camera, sits at a layer relative to level content, and
  cannot drift away from the thing it is steering the moment the camera zooms. It exists only while
  the leading device is in a cursor mode - a `Direction`-mode device has no cursor by definition,
  and drawing one there would be a dot that never moves independently.
- `Services/WorldCoverService.cs` - **turns the world camera off while a `covers-world` element is
  displayed** (Settings, the error screen, the editor's settings screens and its generator and beat
  windows). Candidates are found in the panel TREE once per screen swap (`ScopeManager.OnLoad` /
  `OnUnloaded` mark them stale), not in the ViewManager stack - two of them are unmanaged views.
  The world drawn behind Settings was most of what Settings cost a phone's GPU (`Docs/Issues/UI_FILL_HISTORY.md`). The component is disabled and
  nothing else touched, so simulation, audio and effects run on - effects are stepped by the level's
  clock, never by visibility. Something still has to present the UI: in the game
  `GameCameraService`'s presenter does (stale level frame + UI), everywhere else this owns a
  presenter that clears and composites. Exactly one of the two, decided every frame off
  `OverlayUICompositeFeature.LevelFrame`, or the UI is composited twice.
- `Services/CameraColorService.cs` - keeps the real `Camera`'s background in step with whichever
  screen is up, off `ScopeManager` + `GameResources`. `Services.Game`'s `GameCameraService` takes
  the same field over while a level plays; this is what answers for every screen that has no level.
- `Services/InframeAvatarService.cs` - `CreateAvatar()`/`DestroyAvatar(id)`/`GetAvatar(id)`/
  `SetAvatar(id, data)`, owns a `Dictionary<int, AvatarData>` keyed by an incrementing counter.
  **`AvatarData` is a struct, so `GetAvatar` returns a COPY and every mutation must be stored back
  with `SetAvatar`** - the avatar writes per-frame bookkeeping into itself (`_moveCurveScales`/
  `_dashCurveScales`, the "what did I last write the scale curves with" guard), and dropping that
  write made `SyncScaleCurves` rebuild the curves and bump the effect's `StateVersion` every single
  frame, which made `EffectsProvider` `Reinit` and replay the graph at frame rate - the avatar's move
  trail could never outlive one frame of simulation. A ref-returning getter would remove the round
  trip, but `CollectionsMarshal.GetValueRefOrNullRef` is not in Unity's .NET profile. each avatar's `AvatarData`
  (`Services.Shared.Avatars`) takes/returns ids from `InframeObjectIdPool`/`InframeEffectIdPool` and
  is added/removed against `GameData.LevelState` via `LevelStateBuilder`. Registered as a true
  app-wide singleton (unlike the old per-scope `Services.Game`-local `AvatarService`) so both
  `Services.Game` and `Services.GameEditor` can share it.
- `Services/PlayerService.cs` - the frame-simulation driver, `ITickable`. Two lifecycles layered on
  top of each other: **game** (`InitGame`/`DisposeGame`, once per app session - registers/unregisters
  game-defined resources, creates/disposes `GameData.LevelState`) and **level**
  (`InitLevel`/`DisposeLevel`, once per level load - loads level resources, adds/removes the level
  into `LevelState`, resets `PlayData` loop-range fields). Also owns level *playback* state machine
  (`Restart`/`Resume`/`Pause`/`Exit`/`Stop`, plus `RestartFrom(frame)`/`SeekFrame(frame)` - the two
  ways back to a checkpoint, and which one a caller wants is decided by whether the run ENDED:
  `RestartFrom` goes through `Stop`/`Resume` so everything rebuilt per run is rebuilt, `SeekFrame`
  moves the playhead of a run that is still going and fires nothing) and exposes it as UniRx `Subject`s
  (`LevelInitialized`/`LevelDisposed`/`LevelStarted`/`LevelStopped`/`LevelSimulated`/
  `LevelTimeSimulated`) that `BaseLevelInframeService` and screen-level code subscribe to instead of
  polling `IsInitialized`/`IsStarted`. `Tick()` always simulates the player every frame (even before
  a level is loaded, with an empty `FrameData`) so time-driven UI (menu background, etc.) keeps
  animating; loop-range wrapping/pausing (`ApplyLoop`) only applies once `_data.loopRangeActive` is
  set (only `GameEditor.EditorPanelsService` sets it - see that folder's CLAUDE.md).
  `InitLevel` also preallocates the player's per-frame buffers for the level being loaded
  (`LevelCapacityUtils.GetPeakUsage` + the level's own advisory `LevelHints.Limits` hint + an
  inframe reserve → `LevelPlayer.EnsureCapacity`), and `DisposeLevel` drops them back
  (`ResetCapacity`) - see `GamePlayer`'s CLAUDE.md "Frame capacities". This service is also what
  surfaces `LevelPlayer.CapacityLimitReached` to the player through `UserLogger`, since `GamePlayer`
  sits below it and can't reach that. The order of the load/tick steps and why: `Docs/Architecture/LEVEL_PLAYBACK.md`.
  `ResumeExistingLevel(LevelPlayerInfo)` is the Editor→Game round-trip fast path - skips
  `InitLevel`'s disk/registry reload when the level is already loaded, ties into
  `GameData.IsEditorRoundTrip` (`Services.Game`'s `GameEntryPoint` is the caller).
  **Both paths resolve the random seed**, and it is the one thing the fast path cannot skip:
  `InitLevel` passes `PlayerInfo.Seed` into `LevelStateBuilder.AddLevel` as the highest-priority
  override, `ResumeExistingLevel` re-resolves `LevelState.Settings.Seed` through
  `SettingsGroup.ResolveSeed` (the editor session already resolved a different one). See
  `Core/Models/CLAUDE.md` "Determinism" for the three tiers. `CurrentSeed`/`RegenerateSeed` expose that resolved
  value to UI (the editor's Core tab shows it read-only): `RegenerateSeed` ignores **both** authored
  tiers on purpose - it is "roll another one", which would do nothing on a seeded level otherwise -
  writes only `LevelState`, and is not undoable, since a runtime seed is playback state rather than
  level content.
- `Services/Bots/` - the bot layer. `IBotDriver` is the whole contract (`Invalidate` +
  `bool TryGetInput`), `BotService` is the dispatcher and the ONLY thing that knows there is more
  than one bot, `ReflexBotDriver` is Reflex Bot v1's host half, `WarmBotDriver` is a kind that
  declines. **`false` is a legal answer** - the player keeps their own device for that frame - which
  is what lets a kind ship before its implementation does. Registered `AsSelf()` only, deliberately:
  an interface sweep would construct it eagerly and a session that never autoplays must allocate no
  lookahead. `BotService` owns the per-frame cache (keyed on frame AND kind, since an Editor → Game
  round trip has two avatar services asking within one frame), every invalidation subscription, and
  the lazy per-kind construction; `CreateDriver` is static over a `BotDependencies` value so the
  mapping is checkable without a loaded level. `Docs/Bots/` is the record for all of it.
- `Services/ScopeManager.cs` - swaps the active child scope by string key, driven off
  `ScopeManagerSettings` (`BootKey` + `Key → LifetimeScope prefab` map). `Load(key)` always
  `Unload()`s first (only one child scope alive at a time), then
  `_rootScope.CreateChildFromPrefab(scopePrefab)`. This is the *only* way Menu/Game/Editor screens
  are switched - never instantiate a screen scope prefab directly.
  **A screen swap no longer touches the panel at all**, which is what closed the black frame between
  two screens: `Load` used to destroy the outgoing screen's `PanelRenderer` and wait frames for the
  incoming one's, and in that gap the loading indicator had nowhere to draw however loud the loading
  service was. One app-wide panel, and a screen is a `ViewLayer` inside it.
  **`Load` is asynchronous for a second reason**: it raises the loading screen on the OUTGOING screen
  and waits `FramesToPaintLoadingScreen` (2) for that frame to be drawn before unloading anything.
  Raising an element's `display` does not paint it - the next frame does - so tearing the screen down
  in the same call ran the whole swap behind a frame that still showed the old screen, and the
  indicator surfaced for the tail of it. A second `Load` while one is in flight is DROPPED rather than
  queued (the swap the player asked for is already running, under a screen that covers the button),
  and the wait is cancelled on quit so nothing is built into a container that is going away.
  **`Boot` bypasses all of it** and calls `Open` directly: there is no outgoing screen, so there is
  nothing to cover and no reason to spend the frames.
  **A load can now be ABANDONED** - `LoadToken`/`CancelLoad`/`LoadCancelled`, one
  `CancellationTokenSource` per swap, offered to the player through
  `LoadingScreenService.BeginScreenLoad(stage, cancel)`. Two things about it are decisions:
  **cancelling only cancels the token**, because where to go afterwards genuinely differs per caller
  (a game screen whose level never loaded has to leave; the editor abandoning an open stays where it
  is) - the one case this class answers itself is a cancel arriving during the two painting frames,
  where nothing has been torn down and staying on the live screen is free. And the source is
  **replaced rather than disposed** per load: a load's token outlives `Swap`, since the incoming
  entry point links to it for the whole of Reading/Resources/Building.
  **The active screen is still unloaded on `Application.quitting` as well as from `Dispose`, and both
  are correctness requirements rather than tidiness.** The visual tree belongs to that one
  `PanelRenderer` fed by the shared `PanelSettings`, and `OverlayUIPanelService.Dispose` clears the
  asset's `targetTexture`, which makes UI Toolkit release every element of the panel. VContainer
  disposes in reverse registration order, so `ScopeManager` goes first - either the screen unloads
  there, while the tree is alive, or its views are disposed against a released one ("You can't modify
  a VisualElement after its resources are released", thrown once per view whose teardown touches its
  own elements, e.g. `SourcesEditorView.ClearRows`).
  On the way OUT of the app, `Dispose` alone is too late for a different reason: it runs from
  `LifetimeScope.OnDestroy`, by which point Unity may already have destroyed the screen's own
  `PanelRenderer` object, so the ordering above has nothing left to order. `Application.quitting`
  fires before any `OnDisable`/`OnDestroy`, so the screen unloads against a live tree there;
  `Unload` is idempotent, so the `Dispose` that follows finds nothing to do.
  **It does NOT fire before `OnApplicationQuit` - that one runs FIRST**, which this file claimed the
  other way round until a build was instrumented and measured it (`OnApplicationQuit` at .122,
  `Application.quitting` at .126 of the same second). Nothing here depended on the wrong half, but
  something else did: `QuitProcessTerminator` was placed in `OnApplicationQuit` precisely to run
  after the disk writes and would have run before them. `Application.quitting` is the LAST hook
  before teardown, which is exactly why `StatisticsStore.FlushBlocking` belongs there. `ErrorView`
  additionally ignores a report whose panel is already gone - reports keep arriving from the log
  callback during teardown, and writing to a released element raised a second exception inside the
  handler for the first.
- `Services/UserLogger.cs` - in-game (player-facing) log ring buffer (`CircularBuffer<Entry>`,
  capacity from `UserLoggerSettings`), separate from `BH.Shared.Logging.BHLogger` (which is the
  dev/Editor-facing logger - `UserLogger.Entry.GetNotifyText` internally calls `BHLogger.Log` too,
  so logging through `UserLogger` still reaches the Editor console). `OnLogged` (UniRx `Subject`)
  drives toast/notification UI; `GetEnumerator(startLimit)` gives a reverse (newest-first)
  enumerator for a "recent log" panel. `Type` severities (Debug/Info/Warn/Error/Fatal/Trace) map to
  `_settings.Colors`/`_settings.Textures` by enum index - keep the two arrays in sync with the enum
  if it ever changes.
- `Services/StatisticsStore.cs` + `Services/StatisticsService.cs` - the player's own statistics,
  split the way `LevelBackupService` and `AutosaveService` are: one owns FILES, the other owns WHEN.
  Root-lifetime for `ControlService`'s reason - three of the things measured (time in the app, time
  per screen, which control device is leading) are precisely what no single screen can measure about
  itself. `RootEntryPoint` reads the device-wide file after the settings and before the first screen,
  since the menu draws level cards with progress on them.
  - **The flow of data is strictly upwards.** This assembly cannot see `Services.Game` or
    `Services.GameEditor`, so the screens call `Submit*`; what goes back down is
    `ILevelProgressSource` (`Services.Shared`), which the level browser reads without naming this
    type at all - and which the EDITOR is simply never handed, so it opens no statistics file.
  - **It does not use `FileLoaderService.DebounceSave`.** That method holds one process-wide
    `CancellationTokenSource` and cancels it before writing, reaching the token a DIFFERENT caller's
    write is already running under; with statistics writing every thirty seconds it would eventually
    truncate `settings.json` mid-write. Every write here goes through `SaveAtomic` (temp file plus
    `File.Replace`, since losing this file loses the player's whole history) on its own token.
  - **`FlushBlocking` on `Application.quitting` is not tidiness.** That event fires before any
    `OnDestroy`, and an awaited write started there never resumes - the editor tears the domain down
    and a build exits the process. It is the only moment a synchronous write is both possible and
    necessary, which is what `FileLoaderService.SaveBlocking` exists for.
- `Services/LevelDeleteService.cs` - deleting a level the player is NOT editing, which is a
  different operation from `EditorService.Delete`: there is no open level to dispose, only a row, a
  folder and whatever the player ticked to take with it. Busy slot, `LoadingStage.Deleting`, the
  folder FIRST (a process that dies midway then leaves orphans the Settings cleanup sweeps, rather
  than a level that plays and has silently lost its history), then the optional statistics and
  backups, then `LevelsCache.Clear()` **plus** `LevelsExplorer.Fetch` - `Fetch` only ADDS, so the
  row for a level that is gone would otherwise stay listed.
- `Services/LevelCacheCleanupService.cs` + `ViewsUnmanaged/CacheCleanupView.cs` - the four buttons
  on **Settings > Other**. Statistics and backups live outside the level folder on purpose, so they
  outlive it and nothing ever collected what was left behind. **The plan is resolved BEFORE the
  confirmation and applied after it**: the question names a count, and counting again on confirm
  would name a different moment. An orphan sweep rescans every source and REFUSES on an empty
  result (`Services.Shared`'s `LevelCacheOrphans`) - an empty scan means "the folder is not there
  yet" or "the walk was cancelled" at least as often as it means "this device owns no levels", and
  treated as an answer it deletes the whole history of the device. All four ask through
  `DangerousActionView`, the orphan sweeps included.
- **`StatisticsStore` and `LevelBackupService` gained the deletion half they never had**:
  `ListStoredLevels`/`ListBackedUpLevels` (a directory listing, which is what "one file per level"
  was for), `DeleteLevelAsync`/`DeleteBackups` and `ClearAllAsync`/`ClearAllBackups`. Dropping the
  in-memory cache is not tidiness there but the operation itself - `_levels` holds the second copy,
  `TryGetBadge` answers a browser out of it, and `FlushAsync` would write it straight back over the
  file that was just removed. `StatisticsService` wraps them only to announce `BadgeUpdated`, and
  `Global` is `Reset()`, never reassigned, for the reason `LoadAsync` already records.
- `Services/ProfileTransfer/` + `ViewsUnmanaged/ProfileTransferView.cs`/`ProfileTransferWindowView.cs`
  - the whole profile as one zip and back (Settings > Other). `ProfileTransferService` orchestrates;
  the format and the pure halves (layout, manifest, reader/writer, merge planner, `StatisticsMerge`)
  are the SDK's `Services/Profile`. **An import never writes into the profile until the end**: it
  unpacks into `profile-backups/staging/`, refuses the whole archive if any document is newer than
  this build, builds the final trees there, writes the ONE backup
  (`profile-backups/profile-backup.zip`) and only then swaps by rename (`ProfileSwap`, journalled,
  rolled back on failure and again at boot by `RootEntryPoint` BEFORE settings are read). Every file
  the feature writes on the device lives under `profile-backups/` - never `temporaryCachePath`, which
  is another drive on a desktop and would turn the swap's renames into copies; the SAF transport's own
  staged copies (`Specifics.Android`) are the one exception. **Settings are not swapped**: they arrive
  through `GameData.PullSettings` and a save, keeping the local controls and graphics when the archive
  came from the other platform class. **Statistics are suspended** (`StatisticsStore.SuspendWrites`)
  across the swap and reloaded inside it. Import and restore are main-menu only; export is not. A merge
  asks a second, risk-naming question between two loading sessions, since the loading screen draws
  above every modal. The reasons: `Docs/Architecture/PROFILE_TRANSFER.md`; the plan is `Docs/Plans/PROFILE_TRANSFER_PLAN*.md`.
- `Services/DiscordPresenceService.cs` - the game half of Discord Rich Presence: on every
  `ScopeManager.OnLoad` and `ILocalizedText.LanguageChanged` it reads `GameData`, `LevelsCache.SourceOf`
  and the spec's `discord` community link, and publishes `DiscordPresenceComposer`'s text into the
  `DiscordPresence` seam. Subscribes to nothing when the seam is empty, i.e. in every non-Steam build.
  Screen changes only, never restarts, since Discord rate-limits updates; the timer is the SESSION's,
  taken once in `Initialize`, so no screen change moves it. The rest is `Assets/Code/Specifics/CLAUDE.md`, "`Steam/Discord/`".
- `Services/LevelsCache.cs` / `Services/LevelsExplorer.cs` - level browser data source pair.
  `LevelsExplorer.IsWritable(info)` is the one answer to "may this level be written to" - edited in
  place, or deleted - and it lives here because this is the type holding both halves of it: the
  source list, and (through the cache) which source each level came from. The rule itself is
  `Services.Shared`'s `LevelWritability`.
  `LevelsExplorer.Fetch` walks every registered `ILevelSource` and calls `LevelsCache.RegisterLoad`
  per entry - a folder for the player's own levels, an address for the ones the game ships.
  `LevelsCache` keys on the level's RESOLVED BASE (a folder's full path, or the URI a builtin level
  hangs off), caches `LevelMetaInfo` per level, and exposes `List` + `EntriesUpdated` (UniRx
  `Subject<Unit>`) for UI to rebuild off. **That key is also the dedup, and it did not work before**:
  one folder reached through two configured sources was loaded once and then LISTED TWICE, because a
  cache hit fell through to the same `_list.Add` a miss did. It returns early now, which also settles
  which source owns a shared folder - the FIRST that offered it, matching the order `RootScope`
  composes them in. `Clear(metaInfo)` is the special case used right after loading a level into the
  editor: it keeps only that one entry cached (so re-opening the level browser doesn't need to
  re-scan disk) while unloading every other cached entry's resources.
- `Services/SettingsApplier.cs` - the only consumer of `GameData.OnSettingsChanged` for
  engine-level (non-gameplay) settings: `GraphicsSettings`' target framerate (vsync is NOT written
  here - `DisplayApplier` owns it, from `UserSettings.Graphics.Display`), the effect switches, the
  language, the display group (render scale, window mode, resolution, vsync) through `DisplayApplier`,
  the audio through `AudioApplier`, and the anti-aliasing group through `AntiAliasingApplier` below.
  Add new engine-level settings reactions here, not by having UI code poke
  `Application`/`QualitySettings` directly. Its `Initialize` runs BEFORE `settings.json` is read, so
  what it pushes at boot (anti-aliasing, audio, language) is the model's defaults, corrected a step
  later by the `OnSettingsChanged` that `PullSettings` raises; the display is deliberately NOT pushed
  at boot (`ApplyDisplay` - a queued boot `Screen.SetResolution` would win over the real settings).
- `Services/AntiAliasingApplier.cs` - writes `GraphicsSettings.AntiAliasing` out to the three places
  it actually lands: the MSAA sample count and the HDR switch on the shared
  `UniversalRenderPipelineAsset` (through `GamePlayer`'s `AntiAliasingUtils`, same
  mutate-and-restore contract as `RenderScaleUtils`), and the method itself on the game camera.
  Registered as a plain singleton with **no** interfaces - `SettingsApplier` owns when it applies
  and restores, and a second `Initialize`/`Dispose` on top of that would fight it.
  **MSAA is the default** because every shape in this game is real geometry, so multisampling
  resolves exactly the edges that alias, at full sharpness, on every platform; FXAA is offered
  because its cost is one full-screen pass regardless of overdraw, which is the trade a weak phone
  running a 1000-shape menu faces. TAA/STP are deliberately absent - a bullet-hell's fast movement
  makes their ghosting a readability problem, not a look preference.
  The one non-obvious coupling: **FXAA rides in URP's post-processing pass**, which
  `PostProcessingProvider` mirrors off the level's own `Active` data every frame - so the applier
  also sets `LevelPlayer.PostProcessingCameraPassRequired`, which keeps that pass scheduled while
  the stack itself is off. Without it the player's anti-aliasing would vanish on exactly the levels
  and devices that turn post-processing off.
