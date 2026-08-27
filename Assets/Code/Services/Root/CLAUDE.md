# CLAUDE.md — Assets/Code/Services/Root

This file is scoped to `Services.Root` (asmdef), the **persistent root composition layer**: the
`LifetimeScope` that lives for the whole app session, app-wide singletons (resource/level loading,
the frame-simulation driver, logging, screen switching), and the shared base classes every other
`Services.*` scope's "inframe" per-frame services derive from. It depends on `Core`, `GamePlayer`,
`Services.Shared`, `Shared`, plus `BulletHeroSDK` (`BH.SDK.*`) for serialization/level models.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, UIToolkit `.uxml` yes/`.uss` no,
empty keyframe collections are valid data, etc.) — this file only adds folder-local context.

## Composition root

- `RootScope.cs` — the actual persistent root `LifetimeScope` (not a `RootChildLifetimeScope` — this
  is the scope every child scope is created *from*). Registers `ErrorReportService` **first**,
  deliberately — its exception hooks must be wired before any other container member's
  `Initialize`/`Start` gets a chance to throw (see "Error reporting" below). Then every other
  app-wide singleton via `builder.Register<T>(Lifetime.Singleton)`: `SerializationService`,
  `FileLoaderService`/`LevelLoaderService`/`LevelStateBuilder`/`PrefabMaterializer`/
  `ResourceManager`/`RegistryManager`/`FontCharacterCache` (all `BH.Core.Services`),
  `InframeObjectIdPool`/`InframeEffectIdPool` (`BH.Core.Services.Pools` — replaced the old single
  `LevelStateInframePool` class), `LevelPlayer`/`PlayerService` (the simulation driver),
  `LevelsCache`/`LevelsExplorer`, `ThemeLibraryService`/`EffectLibraryService`/
  `ColliderLibraryService`/`PrefabLibraryService` (device-wide resource libraries, see below),
  `InframeAvatarService`, `ViewManager`/`UserLogger`, the single `GameData` instance
  (`RegisterInstance`, shared app-wide mutable state — namespace `BH.Services.Shared`), `ScopeManager`,
  `SettingsApplier`, `RootEntryPoint`. Also holds the serialized refs (`PlayData`,
  `SerializationSettings`, `ViewManagerConfig`, `Camera`, `Volume`, `PanelSettings`,
  `UserLoggerSettings`, `LevelPlayerSettings`, `ScopeManagerSettings`, `ResourceSettings`,
  `GameResources`, `AvatarSettings`) that get `RegisterInstance`d for everything downstream to
  inject — `AvatarSettings` moved here from being registered per-scope in `Services.Game`, so every
  screen now shares one instance.
- `RootEntryPoint.cs` — `IAsyncStartable`: on boot, loads `UserSettings` from disk (creating a
  default file if missing) into `GameData.PullSettings`, calls `PlayerService.InitGame()`, sets
  `GameData.RootEnabled = true`, then `ScopeManager.Boot()` to load the first screen. `Dispose`
  mirrors this in reverse (`RootEnabled = false`, `PlayerService.DisposeGame()`).
- `Utils/RootChildLifetimeScope.cs` — the abstract base every screen scope (`MenuScope`,
  `GameScope`, `EditorScope` in their own `Services.*` assemblies) derives from. Builds a
  `PanelRenderer` GameObject from the scope's own `VisualTreeAsset`/`PanelSettings`, registers
  `RootChildService`, then hands off to the subclass's `ConfigureChild(builder, document)`. This is
  the file to read to understand how a screen's UI root gets created — it's not visible from inside
  any individual screen's own `*Scope.cs`.
- `Services/OverlayUIPanelService.cs` — **the UI is not a screen-space overlay panel; it renders into a
  render texture this service owns**, and `Shared`'s `OverlayUICompositeFeature` composites that texture
  over the finished frame. Registered **before `ScopeManager`** deliberately: the first screen is created
  from its `Boot()` and the panel must already have a target. Read the service's header for the reason
  it exists at all — UI Toolkit's rendering is broken in the presence of URP post-processing (Bloom most
  sharply) and *no* overlay-panel configuration survives it. Three things here are requirements, not
  choices: the texture carries a **depth-stencil** buffer (the stencil is what a `ScrollView` clips
  with), it is exactly screen-sized (so the screen-to-panel input mapping stays the identity and text
  stays crisp), and the panel is switched to **clearing** it (`clearColor` is off in
  `PanelSettings.asset`, correct for an overlay panel, but in a texture it would accumulate every past
  frame). `PanelSettings` is one shared asset, so `Dispose` restores every field this service touched.
- `Services/SafeAreaService.cs` — insets **every** screen from `Screen.safeArea`, so a new screen
  cannot be written that lays out under a cutout. `RootChildService` registers/unregisters the panel
  root, which is why no screen scope mentions it. **Every inset is a margin, never a padding** — Yoga
  lays an absolutely positioned child out against the parent's border box and ignores its padding,
  and every direct child of a screen root here is absolute, so a root padding is a silent no-op. The
  service walks down from the root making one three-way decision per element: unmarked → inset by
  margin and stop; `safe-area-bleed` → do not inset, recurse into its children (a background, or a
  transparent `TemplateContainer` passing the inset through); `safe-area-ignore` → leave the subtree
  alone (a coordinate surface like `input-camera` or the context-menu backdrop). Re-applies every
  frame behind `ApplyEveryFrame`, and prints one diagnostic line per screen behind `LogFirstApply`.
  Every edge is floored at `SafeAreaInsets.MinInset` (12 panel points) as a MAXIMUM against the
  cutout, never a sum — which is what gives PC, where no cutout is ever reported, a base safe zone
  from the same code path. Math lives in `Services.Shared`'s `SafeAreaInsets`. See root `CLAUDE.md`,
  "Safe area".
- **UI clipping is not a UI-layer problem, and no sweep belongs here.** `Utils/PanelClipFix.cs` used to
  clear `UsageHints.GroupTransform` off every `ScrollView`, per screen and again per popup click; it is
  deleted along with `Shared`'s `ClearGroupTransform*` helpers. The hint was never the cause, and such a
  pass cannot win: the hint is re-applied by controls this project does not own, and a rounded corner
  picks the stencil path regardless of any hint — which is why the same dropdown worked or broke
  seemingly at random.
- `Services/RootChildService.cs` — `IInitializable`/`IDisposable` companion `RootChildLifetimeScope`
  always registers: on `Initialize`, hands the document root to `ControlService` (the one place that
  knows which screen is up), then registers every `View` in the child scope's container with
  `ViewManager`; on `Dispose`, clears the `ViewManager` and destroys the `PanelRenderer` GameObject.
  This is what makes tearing down a screen (e.g. `ScopeManager.Unload()`) clean up its whole UI tree
  without each screen having to do it manually.

## Hints (the `?` buttons)

A help affordance that reaches every screen, including the shared Settings screen. Three pieces,
split across two assemblies for one reason each:

- **`Services.Shared`'s `Elements/`** owns the two UXML controls, `HintTooltipButton` and
  `HintWindowButton` (`[UxmlElement]`, one `key` attribute holding the FULL localization key), the
  bubbling `HintRequestEvent` they raise, and `LongHoverGesture`. They live there rather than here
  because both this assembly and every screen's uxml must reach them, and `Services.Shared` is what
  everything already references - no new asmdef, no asmdef edit.
- **`Services/HintService.cs`** (registered in `RootScope`, app-wide) resolves a key to text.
- **`Services/HintRouter.cs`** + **`ViewsUnmanaged/HintTooltipView.cs`/`HintWindowView.cs`**
  (registered in `RootChildLifetimeScope`, per screen) show it.

**The window navigates, and the body is selectable.** `HintWindowView` listens for
`PointerUpLinkTagEvent`, so a `<link="key">` inside a body opens that key - which is what makes the
author's guide (`Services.GameEditor`'s `GuideCatalog`) 26 cross-referenced articles rather than 26
dead ends. The open is deferred by one frame on purpose: the click arrives while the text element is
still laid out around the link that produced it. Selection is on because a hint is reference text and
has to be copyable, and the selection colour is set from code (`--color-btn-background-focused` at a
third of its strength) - UI Toolkit exposes no USS property for it, and its stock blue swallows the
text under it on the first click.

**Body text is written to `Assets/Addressables/TEXT-STYLE.md`**, which owns the five labelled
paragraph kinds, the eight colours and the measured list of rich-text tags that actually work.
`<font>` is not one of them.

**Two element types rather than one with a `kind` attribute**, because the two surfaces were asked
for as two things that never turn into each other. The split also makes which surface a `?` opens
readable in the UXML tag, and lets each type carry its own icon through its own USS class.

**The request BUBBLES; the service never queries the tree.** The editor is full of pooled and
per-opening-cloned subtrees (`RawFieldFactory` rows, `RawAddView`'s regenerated fields, every
`UXML/Utils/*Item.uxml` row, the timeline drawers' pools, `ContextMenuView`'s rented buttons, every
search cell). A one-shot `root.Query<...>()` at `Initialize` sees none of them, and re-querying per
rebind would push hint wiring into every view's bind path. A button registers one handler on ITSELF
in its own constructor, so it works the instant it exists; the event then reaches the panel root,
where ONE registration covers every screen and all 22+ modals, since they are all siblings there.

**`GetTableEntry`, never `GetLocalizedString`** - this is the project's first key-name-to-string
path in C# at all, every other UI string being bound in UXML by numeric entry id.
`LocalizedStringDatabase` substitutes its `NoTranslationFoundMessage` for a missing key and NEVER
returns null, so an `IsNullOrEmpty` check would ship "No translation found for '...'" as if it were
the hint. `result.Entry == null` is the only honest miss. `GetTableEntry` is synchronous and returns
a `TableEntryResult` rather than an `AsyncOperationHandle`, which is what keeps it compiling without
the `Unity.ResourceManager` reference this assembly deliberately lacks - the same constraint
`SettingsApplier.ApplyUnityLocale` documents. Missing keys warn once per key and show
`missing hint: <key>` rather than an empty surface.

**Nothing is cached.** A cache would need invalidating whenever `SettingsApplier` moves
`SelectedLocale`, and the language dropdown sits on the very screen a hint can be open over. The
visible consequence: change language with a hint window open and its text stays stale until it is
reopened.

**Registered in `RootChildLifetimeScope`, so every screen root asset MUST carry the hint elements**
- exactly `StatsOverlayView`'s bargain, and the same loud failure if one doesn't.
`UXML/Root/HintWindow.uxml` and `HintTooltip.uxml` are instanced in `EditorRoot`/`MenuRoot`/
`GameRoot` as `hint-window-container`/`hint-tooltip-container`. The containers are named `*-container`
on purpose: `<ui:Instance name="x">` names the TemplateContainer, and `Q("x")` would then hand each
view the container instead of the backdrop inside it, breaking every `evt.target == Root` dismissal
check. They sit above every screen and modal but BELOW `error-screen`.

**The tooltip's backdrop does not pick, and the window's does.** That is the whole difference between
a menu and a tooltip: a modal earns the right to swallow the press that closes it, a tooltip does
not - hovering a `?` on the way to a button must not cost that button its click. `HintRouter` watches
presses and pointer moves on the panel root instead, in TrickleDown, consuming nothing.

Placement is `Services.Shared`'s `AnchoredPopupLayoutMath` (moved out of `Services.GameEditor` when
this needed it, since Root sits below that assembly). It flips at a screen edge rather than sliding;
`HintTooltipView` then lifts a vertical flip by the anchor's own height, because the shared math
flips around a POINT and a tooltip is anchored to a RECT.

Keys follow `LocalizationKeyFormat` (`BH.Shared.Utils`): `<scope>_<domain>_<key>`, at least three
segments, single `_`, kebab-case inside one. A window derives `_header`/`_body` from its base key; a
tooltip is the key itself. `Services.Editor`'s `HintKeyValidator` (`Tools/Localization/Validate Hint
Keys`) checks every authored key and catches a key used as both kinds.

## Views/

New folder, `Assets/Code/Services/Root/Views/` — two screens shared by every `Services.*` scope,
moved here from `Services.Shared` (`SettingsView`) or introduced fresh (`ErrorView`):

- `Views/SettingsView.cs` — the shared full-screen Settings UI. Registered per-screen exactly as
  before (`builder.RegisterView<SettingsView>(root, "settings-screen")` in `GameScope`/`MenuScope`/
  `EditorScope`), just relocated out of `Services.Shared` — its actual `UserSettings` field-binding
  logic (`Utils/SettingsValues.cs`) still lives in `Services.Shared`.
- `Views/ErrorView.cs` — crash/error overlay, shown via `ErrorReportService.OnError`; lets the player
  copy/save a report or open the reports folder. Registered per-scope the same way as `SettingsView`
  (one instance per screen, all fed by the single app-wide `ErrorReportService`).

## ViewsUnmanaged/

- `ViewsUnmanaged/StatsOverlayView.cs` — the diagnostics readout (frame timings, per-frame buffer
  usage, level size, process memory) drawn over *every* screen. Registered **in
  `RootChildLifetimeScope` itself**, not per scope (`RegisterViewUnmanaged`, so it belongs to no
  navigation stack and a Back press can never reach it) — which means every screen's root asset MUST
  carry a `stats-overlay` element or the registration throws and that screen never builds. It is
  driven purely by `UserSettings.Interface` (`StatsActive` + the alignment pair) through
  `GameData.OnSettingsChanged`; `Core`'s `UIMath.AlignmentToUIAnchor` is what turns the level-space
  alignment into UI Toolkit's own Y-down space, and `Shared`'s `FrameTimeSampler` owns the rolling
  window. Three cadences on purpose: sample every tick, rebuild the text at 10 Hz, walk the level
  (`BH.SDK.Utils.LevelStatsUtils`) once a second — a per-frame text rebuild makes the overlay show up
  in the numbers it is measuring, and the level walk is O(objects).

## Central services (read these first)

- `Services/ErrorReportService.cs` — app-wide crash/error catcher, registered **first** in
  `RootScope` for eager exception-hook wiring (see Composition root above). Hooks three sources:
  `Application.logMessageReceived` (`LogType.Exception`), `AppDomain.CurrentDomain
  .UnhandledException` (marshalled onto the captured `SynchronizationContext` since it isn't
  guaranteed main-thread), and `UniTaskScheduler.UnobservedTaskException`. Keeps its own rolling
  `CircularBuffer<string>` of every log line since launch (capped by `UserLoggerSettings
  .MaxReportEntries`) — separate from `UserLogger`'s buffer, which only fills from explicit
  `Debug`/`Info`/`Warn`/... calls and stays empty outside `GameEditor`. Publishes `Models/
  ErrorReport.cs` (`ErrorSource` enum: Exception/UnhandledException/UnobservedTaskException, plus
  `Message`/`StackTrace`/`Time`/`FullText`) via `OnError` (UniRx `Subject`) for `ErrorView` to show.
- `Services/ThemeLibraryService.cs` / `EffectLibraryService.cs` / `ColliderLibraryService.cs` /
  `PrefabLibraryService.cs` — device-wide (not per-level) shared libraries of reusable Themes/
  Effects/Colliders/Prefabs, backed by `PersistentData/resources/<kind>/<Id>.json|bson`. Same shape
  as `LevelsCache`: `Fetch()` scans a folder, dedupes by id, appends to `List` incrementally (firing
  `EntriesUpdated` per entry so a bound `ListView` can grow via `RefreshItems()` without a full
  rebuild, and a large folder doesn't block a frame); plus `Save<X>` (throws on an existing id — no
  silent overwrite) / `Delete<X>`. `PrefabLibraryService`'s own doc comment notes prefabs have no
  game-defined preset tier (unlike Theme/Effect/Collider), so this is the only cross-level sharing
  mechanism for prefabs — consumed by `Services.GameEditor`'s `Level*Service`s'
  `AddFromLibrary`/`ExportToLibrary`.
- `Services/InframeAvatarService.cs` — `CreateAvatar()`/`DestroyAvatar(id)`/`GetAvatar(id)`/
  `SetAvatar(id, data)`, owns a `Dictionary<int, AvatarData>` keyed by an incrementing counter.
  **`AvatarData` is a struct, so `GetAvatar` returns a COPY and every mutation must be stored back
  with `SetAvatar`** — the avatar writes per-frame bookkeeping into itself (`_moveCurveScales`/
  `_dashCurveScales`, the "what did I last write the scale curves with" guard), and dropping that
  write made `SyncScaleCurves` rebuild the curves and bump the effect's `StateVersion` every single
  frame, which made `EffectsProvider` `Reinit` and replay the graph at frame rate — the avatar's move
  trail could never outlive one frame of simulation. A ref-returning getter would remove the round
  trip, but `CollectionsMarshal.GetValueRefOrNullRef` is not in Unity's .NET profile. each avatar's `AvatarData`
  (`Services.Shared.Avatars`) takes/returns ids from `InframeObjectIdPool`/`InframeEffectIdPool` and
  is added/removed against `GameData.LevelState` via `LevelStateBuilder`. Registered as a true
  app-wide singleton (unlike the old per-scope `Services.Game`-local `AvatarService`) so both
  `Services.Game` and `Services.GameEditor` can share it.
- `Services/PlayerService.cs` — the frame-simulation driver, `ITickable`. Two lifecycles layered on
  top of each other: **game** (`InitGame`/`DisposeGame`, once per app session — registers/unregisters
  game-defined resources, creates/disposes `GameData.LevelState`) and **level**
  (`InitLevel`/`DisposeLevel`, once per level load — loads level resources, adds/removes the level
  into `LevelState`, resets `PlayData` loop-range fields). Also owns level *playback* state machine
  (`Restart`/`Resume`/`Pause`/`Exit`/`Stop`) and exposes it as UniRx `Subject`s
  (`LevelInitialized`/`LevelDisposed`/`LevelStarted`/`LevelStopped`/`LevelSimulated`/
  `LevelTimeSimulated`) that `BaseLevelInframeService` and screen-level code subscribe to instead of
  polling `IsInitialized`/`IsStarted`. `Tick()` always simulates the player every frame (even before
  a level is loaded, with an empty `FrameData`) so time-driven UI (menu background, etc.) keeps
  animating; loop-range wrapping/pausing (`ApplyLoop`) only applies once `_data.loopRangeActive` is
  set (only `GameEditor.EditorPanelsService` sets it — see that folder's CLAUDE.md).
  `InitLevel` also preallocates the player's per-frame buffers for the level being loaded
  (`LevelCapacityUtils.GetPeakUsage` + the level's own advisory `LevelHints.Limits` hint + an
  inframe reserve → `LevelPlayer.EnsureCapacity`), and `DisposeLevel` drops them back
  (`ResetCapacity`) — see `GamePlayer`'s CLAUDE.md "Frame capacities". This service is also what
  surfaces `LevelPlayer.CapacityLimitReached` to the player through `UserLogger`, since `GamePlayer`
  sits below it and can't reach that.
  `ResumeExistingLevel(LevelPlayerInfo)` is the Editor→Game round-trip fast path — skips
  `InitLevel`'s disk/registry reload when the level is already loaded, ties into
  `GameData.IsEditorRoundTrip` (`Services.Game`'s `GameEntryPoint` is the caller).
  **Both paths resolve the random seed**, and it is the one thing the fast path cannot skip:
  `InitLevel` passes `PlayerInfo.Seed` into `LevelStateBuilder.AddLevel` as the highest-priority
  override, `ResumeExistingLevel` re-resolves `LevelState.Settings.Seed` through
  `SettingsGroup.ResolveSeed` (the editor session already resolved a different one). See `Core`'s
  CLAUDE.md "Determinism" for the three tiers. `CurrentSeed`/`RegenerateSeed` expose that resolved
  value to UI (the editor's Core tab shows it read-only): `RegenerateSeed` ignores **both** authored
  tiers on purpose — it is "roll another one", which would do nothing on a seeded level otherwise —
  writes only `LevelState`, and is not undoable, since a runtime seed is playback state rather than
  level content.
- `Services/Bots/` — the bot layer. `IBotDriver` is the whole contract (`Invalidate` +
  `bool TryGetInput`), `BotService` is the dispatcher and the ONLY thing that knows there is more
  than one bot, `ReflexBotDriver` is Reflex Bot v1's host half, `WarmBotDriver` is a kind that
  declines. **`false` is a legal answer** — the player keeps their own device for that frame — which
  is what lets a kind ship before its implementation does. Registered `AsSelf()` only, deliberately:
  an interface sweep would construct it eagerly and a session that never autoplays must allocate no
  lookahead. `BotService` owns the per-frame cache (keyed on frame AND kind, since an Editor → Game
  round trip has two avatar services asking within one frame), every invalidation subscription, and
  the lazy per-kind construction; `CreateDriver` is static over a `BotDependencies` value so the
  mapping is checkable without a loaded level. `Docs/Bots/` is the record for all of it.
- `Services/ScopeManager.cs` — swaps the active child scope by string key, driven off
  `ScopeManagerSettings` (`BootKey` + `Key → LifetimeScope prefab` map). `Load(key)` always
  `Unload()`s first (only one child scope alive at a time), then
  `_rootScope.CreateChildFromPrefab(scopePrefab)`. This is the *only* way Menu/Game/Editor screens
  are switched — never instantiate a screen scope prefab directly.
  **The active screen is unloaded on `Application.quitting` as well as from `Dispose`, and both are
  correctness requirements rather than tidiness.** A screen's visual tree belongs to its
  `PanelRenderer`, fed by the one shared `PanelSettings`, and `OverlayUIPanelService.Dispose` clears that asset's `targetTexture`, which
  makes UI Toolkit release every element of the panel. VContainer disposes in reverse registration
  order, so `ScopeManager` goes first — either the screen unloads there, while its tree is alive, or
  it waits for Unity to destroy its own GameObject and `RootChildService.Dispose` then walks a
  released tree ("You can't modify a VisualElement after its resources are released", thrown once per
  view whose teardown touches its own elements, e.g. `SourcesEditorView.ClearRows`). Registering
  `OverlayUIPanelService` after `ScopeManager` instead is not an option — the panel must have a
  target before `Boot()` creates the first screen.
  On the way OUT of the app, `Dispose` alone is too late for a different reason: it runs from
  `LifetimeScope.OnDestroy`, by which point Unity may already have destroyed the screen's own
  `PanelRenderer` object, so the ordering above has nothing left to order. `Application.quitting`
  fires before any `OnApplicationQuit`/`OnDisable`/`OnDestroy`, so the screen unloads against a live
  tree there; `Unload` is idempotent, so the `Dispose` that follows finds nothing to do. `ErrorView`
  additionally ignores a report whose panel is already gone — reports keep arriving from the log
  callback during teardown, and writing to a released element raised a second exception inside the
  handler for the first.
- `Services/UserLogger.cs` — in-game (player-facing) log ring buffer (`CircularBuffer<Entry>`,
  capacity from `UserLoggerSettings`), separate from `BH.Shared.Logging.BHLogger` (which is the
  dev/Editor-facing logger — `UserLogger.Entry.GetNotifyText` internally calls `BHLogger.Log` too,
  so logging through `UserLogger` still reaches the Editor console). `OnLogged` (UniRx `Subject`)
  drives toast/notification UI; `GetEnumerator(startLimit)` gives a reverse (newest-first)
  enumerator for a "recent log" panel. `Type` severities (Debug/Info/Warn/Error/Fatal/Trace) map to
  `_settings.Colors`/`_settings.Textures` by enum index — keep the two arrays in sync with the enum
  if it ever changes.
- `Services/LevelsCache.cs` / `Services/LevelsExplorer.cs` — level browser data source pair.
  `LevelsExplorer.Fetch` walks `PathUtils.GetLevelDirectoryInfo()` (currently a single directory)
  and calls `LevelsCache.RegisterLoad` per subdirectory; `LevelsCache` dedupes by directory path,
  caches `LevelMetaInfo` per level, and exposes `List` + `EntriesUpdated` (UniRx `Subject<Unit>`) for
  UI to rebuild off. `Clear(metaInfo)` is the special case used right after loading a level into the
  editor: it keeps only that one entry cached (so re-opening the level browser doesn't need to
  re-scan disk) while unloading every other cached entry's resources.
- `Services/SettingsApplier.cs` — the only consumer of `GameData.OnSettingsChanged` for
  engine-level (non-gameplay) settings: `GraphicsSettings`' target framerate (and forcing
  `vSyncCount = 0`, since framerate is controlled manually), the effect switches, the language, the
  authored render scale, and the anti-aliasing group through `AntiAliasingApplier` below. Add new
  engine-level settings reactions here, not by having UI code poke `Application`/`QualitySettings`
  directly. Two things it applies at **boot** as well as on change — the render scale and the
  anti-aliasing group — because settings are read from disk before this initializes and never raise
  `OnSettingsChanged` for them.
- `Services/AntiAliasingApplier.cs` — writes `GraphicsSettings.AntiAliasing` out to the three places
  it actually lands: the MSAA sample count and the HDR switch on the shared
  `UniversalRenderPipelineAsset` (through `GamePlayer`'s `AntiAliasingUtils`, same
  mutate-and-restore contract as `RenderScaleUtils`), and the method itself on the game camera.
  Registered as a plain singleton with **no** interfaces — `SettingsApplier` owns when it applies
  and restores, and a second `Initialize`/`Dispose` on top of that would fight it.
  **MSAA is the default** because every shape in this game is real geometry, so multisampling
  resolves exactly the edges that alias, at full sharpness, on every platform; FXAA is offered
  because its cost is one full-screen pass regardless of overdraw, which is the trade a weak phone
  running a 1000-shape menu faces. TAA/STP are deliberately absent — a bullet-hell's fast movement
  makes their ghosting a readability problem, not a look preference.
  The one non-obvious coupling: **FXAA rides in URP's post-processing pass**, which
  `PostProcessingProvider` mirrors off the level's own `Active` data every frame — so the applier
  also sets `LevelPlayer.PostProcessingCameraPassRequired`, which keeps that pass scheduled while
  the stack itself is off. Without it the player's anti-aliasing would vanish on exactly the levels
  and devices that turn post-processing off.

## Utils/ — base classes for other assemblies' per-frame services

These three abstract classes are **used from other `Services.*` assemblies** (e.g.
`Services.GameEditor`'s `InframeSelectionService`, `InframeCameraRectService`) to hook into
`GameData.LevelState`/`LevelPlayer.LevelFrameState` without each subclass reimplementing
create/dispose/tick plumbing. Picking the right one matters:

- `BaseInframeService` — `IInitializable, IDisposable, ITickable`. `Create` runs once at scope
  `Initialize`, `Update(ref levelState, ref levelFrameState)` runs every `Tick()` unconditionally,
  `Destroy` runs on scope `Dispose`. Use for overlays/visuals that must exist and update regardless
  of whether a level is currently playing (e.g. selection outlines, camera-bounds overlay in the
  editor — they need to render even while paused).
- `BaseInframeServiceNoTick` — same `Create`/`Destroy` lifecycle as above but no `Tick`/`Update` at
  all (`IInitializable, IDisposable` only). Use for inframe objects that are created once and never
  need per-frame updates.
- `BaseLevelInframeService` — `IInitializable, IDisposable, ITickable`, but `Create`/`Destroy` are
  wired to `PlayerService.LevelStarted`/`LevelStopped` (not scope `Initialize`/`Dispose`) via a
  `CompositeDisposable` (`Disposables`), and `Update` only runs from `Tick()` while
  `PlayerService.IsStarted`. Use for inframe objects that only make sense while a level is actually
  loaded/playing (they get destroyed and recreated across level loads, not just once per scope).
  Both `Menu`/`Game`/`Editor` scopes can use this — it doesn't assume the editor is active.
- `BaseAvatarService` — `IInitializable, IDisposable`, a 4th base class specifically for driving an
  in-frame player avatar. Wires `PlayerService.LevelStarted`/`LevelStopped`/`LevelSimulated` plus
  `Keybindings.SubscribeInteract`/`SubscribeSpace`/`SubscribeShift` (all gated behind
  `PlayerService.AllowInput`), and exposes `GetDirection()`/`ClampToCameraView(...)` helpers.
  It also subscribes `Keybindings.VirtualSpace` into the same gated `SpaceOnPerformed` (a `TODO`
  temporary line — see `Services.Shared`'s virtual input layer): an on-screen button has no
  `InputAction` behind it, so it passes `default` for the `CallbackContext` every implementation
  ignores anyway.
  `Services.Game`'s `GameAvatarService` and `Services.GameEditor`'s in-editor-preview avatar service
  both subclass this instead of duplicating the wiring.

All three read/write `ref GameData.LevelState` and `ref LevelPlayer.LevelFrameState` directly —
per root CLAUDE.md's note on empty keyframe collections, any `Update` override reading a keyframe
slice off `LevelState` must apply the same `defaults.xxx` fallback as `FrameMath` rather than
assuming a non-empty slice.

- `Utils/PlayerUtils.cs` — two `CreateData` overloads building a `FrameData` from `PlayData` +
  `TimeData` (+ optional `ref LevelState` for level-scoped framerate/settings lookup). Both clamp
  `playData.timeLevel` to `>= 0`. This is the only place `FrameData` gets constructed from
  `PlayData` — `PlayerService.Tick()` is the main caller.

## Models/

- `Models/PlayData.cs` — the single serialized mutable playback-state blob (`[Serializable]`, not a
  `ScriptableObject` — held as a field on `RootScope` and injected via `RegisterInstance`). Mixes
  freely-writable fields (`playLevel`, `timeLevel`, `speedModifier`, ...) with `[ReadOnly]`
  NaughtyAttributes-marked fields that are computed/owned by `PlayerService`
  (`frameLevel`, `levelInitialized`, `initialized`) or by `GameEditor.EditorPanelsService`
  (`loopRangeActive`/`loopWraps`/`loopStartFrame`/`loopEndFrame` — read the comment on
  `loopRangeActive` before touching loop fields; they're reset every `PlayerService.InitLevel()` so
  a stale Editor-session loop range can never leak into Menu/Game playback).
- `Models/ScopeManagerSettings.cs` — `ScriptableObject`, `BootKey` (string) + `Bindings`
  (`ScopeBinding[]` of `Key ↔ LifetimeScope` prefab pairs) consumed by `ScopeManager`.
- `Models/UserLoggerSettings.cs` — `ScriptableObject`, ring-buffer `Capacity` + per-`UserLogger.Type`
  `Colors`/`Textures` arrays (index-aligned to the `Type` enum, see `UserLogger` above), plus
  `MaxReportEntries` (default 200) — caps how many retained log lines `ErrorReportService` embeds in
  a crash report.
- `Models/ErrorReport.cs` — `ErrorSource` enum + `ErrorReport` readonly struct, see
  `ErrorReportService` above.

## Conventions specific to this folder

- Every top-level service registered in `RootScope` is a **true singleton for the whole app
  session** — it outlives every `ScopeManager.Load`/`Unload` screen swap. Don't assume a
  `Services.Root` service gets reset between screens; if a screen needs fresh per-load state, that
  belongs in the screen's own scope or is driven off `PlayerService`'s `LevelStarted`/`LevelStopped`
  events (see `BaseLevelInframeService`).
- `GameData` (registered here, `BH.Services.Shared`) is the one piece of app-wide mutable state
  everything else reads/writes through — screen scopes never construct their own; they inject the
  instance `RootScope` created.
- New per-frame inframe services in *other* `Services.*` assemblies should subclass one of the three
  `Utils/Base*InframeService` classes above rather than hand-rolling `IInitializable`/`ITickable` —
  pick based on whether the service needs to exist without a loaded level (`BaseInframeService`/
  `BaseInframeServiceNoTick`) or only while a level is playing (`BaseLevelInframeService`).
