# Composition root (VContainer)

How the game is assembled and how a screen swap works. Genuinely cross-assembly: `Services.Root`
owns the machinery, and every screen assembly plugs into it, so no single folder's `AGENTS.md` can
be the record. Each scope's own `## Composition root` section describes what that scope registers.

## `RootScope` is the persistent root `LifetimeScope`

`Services/Root/RootScope.cs`. It registers the app-wide singletons: resource and level loading
(`ResourceManager`, `FileLoaderService`, `LevelLoaderService`, `LevelStateBuilder`, `LevelPlayer`),
`ScopeManager`, `UserLogger`, `RootEntryPoint`. It is not a `RootChildLifetimeScope` - it is the scope
every child scope is created *from*. `Services.Root` depends on `Core`, `GamePlayer`,
`Services.Shared`, `Shared`, plus `BH.SDK` (`BH.SDK.*`) for serialization/level models.

### Registration order

`ErrorReportService` is registered **first**, deliberately - its exception hooks must be wired before
any other container member's `Initialize`/`Start` gets a chance to throw
(`Docs/Architecture/ERROR_REPORTING.md`). After that, roughly in this order:

- **the serialized asset refs**, `RegisterInstance`d for everything downstream to inject:
  `PlayData`, `SerializationSettings`, `ViewManagerConfig`, `Camera`, `Volume`, `PanelSettings`,
  `UserLoggerSettings`, `LevelPlayerSettings`, `ScopeManagerSettings`, `ResourceSettings`,
  `GameResources`, `AvatarSettings`, `ReflexBotSettings`, `WarmBotSettings`. The single `BuildSpec`
  is NOT registered as an instance: it is resolved once (`BuildSpecResolver.Resolve`) and handed to
  `BuildSpecService` and the level/collection source lists - not a convenience, it is the whole
  asset-exclusion mechanism (`Docs/Architecture/BUILD_SPECIFICATIONS.md`). `AvatarSettings` is
  registered here rather than per-scope in `Services.Game`, so every screen shares one instance.
- **loading/serialization**: `SerializationService`, `LoadingScreenService`, `BusyGateService`
  (both `Services.Shared.Progress`), `FileLoaderService`/`LevelLoaderService`/`LevelStateBuilder`/
  `PrefabMaterializer`/`ResourceManager`/`RegistryManager`/`GameResourceMetaRegistry`
  (all `BH.Core.Services`, except `LevelStateBuilder` in `BH.Core`), `InframeObjectIdPool`/
  `InframeEffectIdPool` (`BH.Core.Services.Pools` - they replaced the old single
  `LevelStateInframePool`), `LocalizationService` (the LEVEL's own inline strings, not the UI's) and
  `BuildSpecService`.
- **simulation and control**: `LevelPlayer`/`PlayerService`, `BotService` (`AsSelf()` only,
  `Docs/Bots/README.md`), `InframeAvatarService`, `ControlService` and `InframeCursorService`.
- **content and browsing**: `LevelsCache`/`LevelsExplorer`, `LevelProtectionService`, and the
  device-wide libraries `CollectionsService` and the per-kind libraries
  `ThemeLibraryService`/`EffectLibraryService`/`ShapeLibraryService`/`PrefabLibraryService`
  (`Docs/Architecture/COLLECTIONS.md`).
- **presentation and app state**: `ViewManager`/`UserLogger`, the single `GameData` instance
  (`RegisterInstance`, shared app-wide mutable state - namespace `BH.Services.Shared`),
  `OverlayUIPanelService`, `SafeAreaService`, `ScopeManager`, `CameraColorService`,
  `AntiAliasingApplier`, `LocalizationTextService`/`LocalizedBinder`, `UiFallbackFontService`
  (`Docs/Architecture/CJK_FONTS.md`), `SettingsApplier`,
  `HintService`, and `RootEntryPoint` last.
- **a few `UserSettings` sub-objects are `RegisterInstance`d by reference** -
  `Settings.Graphics.Textures`, `Settings.General`, `Settings.GameEditor` - so a consumer reads
  the live group rather than a copy taken at boot.

`RootEntryPoint.cs` is the `IAsyncStartable`: on boot, it loads `UserSettings` from disk (creating a
default file if missing) into `GameData.PullSettings`, calls `PlayerService.InitGame()`, sets
`GameData.RootEnabled = true`, then `ScopeManager.Boot()` to load the first screen. `Dispose` mirrors
this in reverse (`RootEnabled = false`, `PlayerService.DisposeGame()`).

### Lifetime: everything here is a singleton for the whole session

- Every top-level service registered in `RootScope` is a **true singleton for the whole app
  session** - it outlives every `ScopeManager.Load`/`Unload` screen swap. Do not assume a
  `Services.Root` service gets reset between screens; if a screen needs fresh per-load state, that
  belongs in the screen's own scope or is driven off `PlayerService`'s `LevelStarted`/`LevelStopped`
  events (see `BaseLevelInframeService`, `Docs/Architecture/INFRAME_SERVICES.md`).
- `GameData` (registered here, `BH.Services.Shared`) is the one piece of app-wide mutable state
  everything else reads/writes through - screen scopes never construct their own; they inject the
  instance `RootScope` created.

### Registration traps

Each of these fails silently:

- **The level source list is a ready INSTANCE, never a factory.** VContainer also resolves
  `IReadOnlyList<T>` as "every `T` registered here", and a CHILD scope building that collection found
  no `ILevelSource` of its own, so a factory in the root was answered with an empty list in `MenuScope`
  and `EditorScope`. The browser still listed levels (`LevelsExplorer` resolves in the root and got the
  real list) while its source filter row was empty. The list is decided at boot from the `BuildSpec`.
- **The `BuildSpec` is resolved once and reaches the game by two roads**: `BuildSpecService`, and the
  level/collection source lists, which do not go through a service. Resolving only inside the service
  would leave the sources reading whichever spec the scene carried. The serialized field is written by
  the build alone (`BuildSpecSceneProcessor` on the temporary scene copy) and is empty on disk: a saved
  value is a second answer that travels through git (the scene once carried `Spec_ANDROID_FREE` while
  every desktop session ran as Windows/Independent).
- **`AvatarSettings` is registered at the root**, not per screen, because the warm bot's verifier needs
  the hit rule (a hit costs a life, then blocks damage for `DamageTimeout`); a replay without it counts
  every frame of an overlap and reports an order of magnitude too many hits.
- **Boot order.** `RootEntryPoint` logs the version line first (the same formatter the Settings screen
  shows, so a screenshot and a log never name two builds), then starts the Steam handshake without
  awaiting it. Steam decides what a session IS within a second of launch (its log runs `LaunchApp` ->
  `Game process added` -> `WaitingGameWindow` -> `Completed` before the menu exists), so a game that
  identifies itself later is a process the client launched and never heard from. It runs on the main
  thread: the Steam pipe belongs to the thread that opened it. The command line only picks the first
  screen (`BootScopeKey`); that screen resolves the level and autoplay.
- **Every level-source failure is a warning and a skipped source**, never a throw: it runs inside
  `Configure`, so an escape takes the container down, and none of the causes (client not running,
  nothing subscribed, no app id) is the player's problem. A source the spec names but the code cannot
  resolve yet is skipped the same way - a spec authored ahead of the code is a legitimate state.

## There is exactly ONE `PanelRenderer` in the game, and it belongs to `RootScope`

Each screen used to build its own from its own `VisualTreeAsset`, which meant `ScopeManager.Load`
destroyed the outgoing panel and waited frames for the incoming one - and in that gap there was no
panel for the loading screen to draw into, so a screen swap flashed black no matter what the loading
service said.

`RootScope` builds the panel from `Assets/UI Toolkit/UXML/Root.uxml` once per session, waiting for
the tree exactly as every screen used to: `PanelRenderer` - which replaced the deprecated
`UIDocument` in Unity 6.5 - keeps `rootVisualElement` internal, and only a `RegisterUIReloadCallback`
reaches it. `ScreenPanel` is what captures it.

For the Unity 6.5 migration, the public tree-asset property was `visualTreeAsset`; `sourceAsset`
was the serialized field name and appeared in a misleading migration snippet. Check the installed
API rather than copying that snippet. Live Reload can call the registration again with a new root,
invalidating views already built against the old tree; `ScreenPanel.OnUIReload` owns that warning.
Native `PanelRenderer` serialization is not interchangeable with the old UIDocument MonoBehaviour
block, so scene/prefab migration uses the authorized Unity workflow.

**`ScreenPanel`** (`Services.Root/Utils/`) is the app's one `PanelRenderer` plus the root element of
its loaded tree, and the container is handed that rather than the component because the tree is
reachable only through `RegisterUIReloadCallback`. `ScreenPanel` captures it once, `RootScope.Awake`
is its only builder, and its two `*HostName` constants name the halves of `Root.uxml` that everything
else addresses. Its `DeferredUntilBuilt` names subtrees kept out of the panel's first frame (today the
settings screen, most of the tree and not open yet): `OnUIReload` takes them out of the fresh tree, and
`RootScope.BuildWhenPanelReady` calls `RestoreDeferred` right before `Build()`, so the container finds
the tree it always found and the view detaches its own again in `Initialize`. The cost moves to the
first open, which builds the property bags of the element types only that screen binds
(`Docs/Issues/BOOT_TIME_HISTORY.md`).

**`RootScope.Awake` builds the panel and waits for its tree before calling `Build()`** - which is why
`RootEntryPoint` (and with it `ScopeManager.Boot`) starts a frame or two into the run. Order inside
`Awake` is load-bearing: `OverlayUIPanelService` is constructed and initialized BY HAND first, because
the panel must have a target texture before the component exists (or the panel spends its first
frames rendering into nothing), and only then handed to the container as an instance (its
`Initialize` is idempotent for exactly that second call). Why the UI renders into a texture at all:
`Docs/Issues/UI_OVERLAY_HISTORY.md`.

`Root.uxml` is two sibling hosts in a fixed order:

- **`screen-host`** - where a screen's subtree goes.
- **`overlay-host`**, after it - what must stay above every screen: the loading indicator, the error
  window, the hint surfaces, the stats overlay.

**`LoadingScreenView` (`ViewsUnmanaged/LoadingScreenView.cs`) is the reason the one-panel
arrangement exists at all**: it has to be up WHILE
a screen is being swapped, so it can belong to neither screen. Registered once in `RootScope`, in
`overlay-host`, and not a managed `View` - nothing but the service shows or hides it, and a Back press
must never reach it. It still reads `LoadingScreenService.IsActive` back on build rather than being
pushed at, which is what covers the boot, before any screen exists.

## A screen is a `ViewLayer`, not a panel

`SimpleUITK`'s `ViewLayer` instantiates a screen's `.uxml` into `screen-host`, registers that
screen's views in the app-wide `ViewManager` **under itself as owner**, and on `Dispose` unregisters
exactly those (`ClearOwner`) before detaching the subtree - in that order, because a view releases
what it claimed by touching its own elements.

`Services/Root/Utils/RootChildLifetimeScope.cs` is the abstract base that builds one per screen,
registers `RootChildService`, then delegates to `ConfigureChild(builder, layer)`. A screen resolves
its elements from `layer.Root` exactly as it used to from the panel root. It builds no panel: the
layer is the screen's own `VisualTreeAsset` instantiated into `screen-host`. The layer is marked
`safe-area-bleed`, since the safe-area walk stops at the first element it insets and a layer taking
the inset itself would move every screen inside it twice.

### The per-screen half and the app-wide half

- **`RootChildService`** (`Services/RootChildService.cs`) - the `IInitializable`/`IDisposable` companion `RootChildLifetimeScope`
  always registers, and it owns only what is genuinely per-screen: on `Initialize` it points
  `KeybindingsService` at this screen's `ShortcutContext` (before the views, so a view subscribing to
  its own shortcut finds the dispatcher already pointed here) and registers this screen's views
  through `ViewLayer.Register`; on `Dispose` it disposes the layer and puts the context back to
  `Global`. **`ViewLayer.Register` skips a view that already has a manager** - VContainer merges the
  parent container's collection into the child's, so the list a screen is handed includes every
  app-wide view registered before it.
- **`RootViewsService`** (`Services/RootViewsService.cs`) - the screen-INDEPENDENT half, done once: it hands the panel root to
  `SafeAreaService`, `OrientationService` and `UINavigationService`, and registers the app-wide views
  with NO owner, which is what keeps `ViewLayer.Dispose` (`ClearOwner`) from taking Settings or the
  loading screen down with a screen. Its own `Dispose` is a full `ViewManager.Clear()`, correct
  because by then the app itself is going away.

## A screen swap is asynchronous, and the wait is the point

`ScopeManager.Load` raises the loading screen on the screen being **LEFT**, waits two frames for it
to be painted, and only then tears that screen down and builds the next one.

Raising it after the teardown - as it did while each screen owned a panel - ran the whole swap (on
the way out of a run, a whole level being disposed) inside a frame that had not drawn the indicator
yet, so it appeared for the 40-50 ms left at the end. The clock starts there too, which is what makes
the reported total cover the teardown; `LoadingStage.Unloading` names it, so a level's disposal is no
longer charged to `Reading`.

**Boot is the one transition with no loading screen**: nothing is being left, and the indicator would
only stand in for the menu that is about to appear. `Boot` calls `Open` directly: there is nothing
to cover and no reason to spend the frames.

The rest of `ScopeManager`'s contract:

- **`Load(key)` always `Unload()`s first** (only one child scope alive at a time), then
  `_rootScope.CreateChildFromPrefab(scopePrefab)`. This is the *only* way Menu/Game/Editor screens
  are switched - never instantiate a screen scope prefab directly.
- **A screen swap does not touch the panel at all**, which is what closed the black frame between
  two screens: one app-wide panel, and a screen is a `ViewLayer` inside it.
- **The wait is `FramesToPaintLoadingScreen` (2).** Raising an element's `display` does not paint it -
  the next frame does - so tearing the screen down in the same call ran the whole swap behind a frame
  that still showed the old screen. A second `Load` while one is in flight is DROPPED rather than
  queued (the swap the player asked for is already running, under a screen that covers the button),
  and the wait is cancelled on quit so nothing is built into a container that is going away.
- **A load can be ABANDONED** - `LoadToken`/`CancelLoad`/`LoadCancelled`, one
  `CancellationTokenSource` per swap, offered to the player through
  `LoadingScreenService.BeginScreenLoad(stage, cancel)`. Two things about it are decisions:
  **cancelling only cancels the token**, because where to go afterwards genuinely differs per caller
  (a game screen whose level never loaded has to leave; the editor abandoning an open stays where it
  is) - the one case this class answers itself is a cancel arriving during the two painting frames,
  where nothing has been torn down and staying on the live screen is free. And the source is
  **replaced rather than disposed** per load: a load's token outlives `Swap`, since the incoming
  entry point links to it for the whole of Reading/Resources/Building. The record:
  `Docs/Issues/LOADING_HISTORY.md`.
- **The active screen is unloaded on `Application.quitting` as well as from `Dispose`**, and both are
  correctness requirements - `Docs/Architecture/APP_QUIT.md`.

## What every screen shares is registered once, in `RootScope.ConfigureSharedUI`

Settings (with all seven Controls panels, the Keybindings tab and the Other tab's storage cleanup),
the error window, the loading screen, the hint surfaces, the stats overlay, and the game's ONE
context menu plus its two confirmation windows - `ContextMenuView`, `DangerousActionView`,
`LevelDeleteView`.

Those last three moved up from the editor when the level browser needed them: declared in
`EditorScreen.uxml` they rendered UNDER the settings screens drawn over it, and `Services.Menu`
cannot see `Services.GameEditor` at all.

The full list: `KeybindingsService`, the seven `Controls*View` panels, `KeybindingsView`,
`ProfileView`, `CacheCleanupView`, `ProfileTransferView`, `McpSettingsView` (the Game Editor tab's
MCP foldout), `StorageAccessView`, `SettingsView`, `QuickSetupView`, `ErrorView`, `StatsOverlayView`,
`LoadingScreenView`, the shared popups (`DangerousActionView`, `ContextMenuView`, `LevelDeleteView`,
`ProfileTransferWindowView`, `StorageConsentView`, `TutorialOfferView`, `UpdateRequiredView`), the two
hint surfaces and `HintRouter`, and `TooltipShortcutRegistry`/`TooltipView`. Much of it was once
registered three times over, once per screen scope, against three copies of the same markup in
`MenuRoot`/`GameRoot`/`EditorRoot.uxml`.

**Every unmanaged view registered here implements `IInitializable`** - `RegisterViewUnmanaged` does
not register one AS a `View`, so nothing else runs its `InitializeImpl`, and nothing may `AddChild`
it as well. They were previously registered three times over against three copies of the same markup.

`KeybindingsService` moved with them and is app-wide now: which screen is live is state it is told
(`SetContext`, pushed by each screen's `RootChildService` and reset to `Global` on unload), not a
constructor argument.

## The five screens

Each derives from `RootChildLifetimeScope` and is its own asmdef: `Services/Menu/MenuScope.cs`,
`Services/Game/GameScope.cs`, `Services/GameEditor/EditorScope.cs`, `Services/Sandbox/SandboxScope.cs`,
`Services/AvatarHub/AvatarHubScope.cs`. Each registers its own services
and UI Toolkit views via `builder.RegisterView<T>(root, "element-name")` /
`RegisterViewUnmanaged<T>(...)`, from the vendored `SimpleUITK` plugin.

`Services/Root/Services/ScopeManager.cs` swaps the active child scope at runtime by key, using prefab
bindings defined on a `ScopeManagerSettings` asset (`BootKey` plus a `Key -> LifetimeScope prefab`
map). This is how the game transitions between Menu / Game / in-game Editor / Sandbox / Avatar Hub.

## Where shared code lives

- `Services/Shared` - cross-screen singletons and views used by more than one scope: `GameData`,
  `GameCycleService`, `KeybindingsService`. The shared `SettingsView` lives in `Services/Root`.
  **Most of its types are registered per scope, not as root singletons** - unlike `Services.Root`'s
  types (true app-wide singletons registered once in `RootScope`), each consuming screen's own scope
  registers them and gets its own instance: `GameCycleService` is registered via
  `builder.Register<T>(Lifetime.Singleton)` independently in `GameScope`, `MenuScope`, `EditorScope`,
  `SandboxScope` and `AvatarHubScope`, so injecting it in one screen never gives the instance another screen sees.
  Treat `Services.Shared` as "shared *code*, per-screen *instance*", with named exceptions that are
  registered once in `RootScope`: `GameData` (`new GameData()`, the actual cross-screen state),
  `KeybindingsService`, `ControlService`, `AvatarSettings` and the unmanaged views of
  `ConfigureSharedUI`. Nothing in it owns a `RootChildLifetimeScope` of its own.
- `Services/Editor` - genuine **Unity Editor** tooling (`StyleGenerator`, `PlayerPrefsViewer`,
  `ThemeMatrixPresetScriptableEditor`, `HintKeyValidator`, and the whole `Localization/` folder),
  unrelated to the in-game level editor. Its own `Services.Editor.asmdef` is
  `includePlatforms: ["Editor"]`, which is what lets it reference `Unity.Localization.Editor` and
  open the string table; read `Assets/Addressables/AGENTS.md` before touching anything under
  `Localization/`. Two of its checks are also asserted by `Services.Shared.Tests` (`Audit Keys`,
  `Validate Hint Keys`) - the tests CALL these tools rather than restating their rules.

The one exception to "Editor tooling lives in `Services/Editor`" is `Assets/Code/Core/Editor`
(`Shapes/ShapePresetGenerator` + `ShapeIdCodeEmitter` + the settings asset that drives them), which
needs `Core`'s own types and therefore has a real `Core.Editor.asmdef`.

## New features

Register in the relevant `*Scope.cs` rather than resolving services manually. New asmdef reference
changes go through the AssemblyBuilder assets in `Assets/Code/Architecture/` (a Unity Editor menu
tool) rather than hand-editing generated `.asmdef` GUID lists, to keep the two in sync.
