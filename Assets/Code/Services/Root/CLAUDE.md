# CLAUDE.md - Assets/Code/Services/Root

This file is scoped to `Services.Root` (asmdef), the **persistent root composition layer**: the
`LifetimeScope` that lives for the whole app session, app-wide singletons (resource/level loading,
the frame-simulation driver, logging, screen switching), and the shared base classes every other
`Services.*` scope's "inframe" per-frame services derive from. It depends on `Core`, `GamePlayer`,
`Services.Shared`, `Shared`, plus `BH.SDK` (`BH.SDK.*`) for serialization/level models.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, UIToolkit `.uxml` and `.uss` both editable (placement decided by scope, root Rule 6),
empty keyframe collections are valid data, etc.) - this file only adds folder-local context.

**This layer's documentation is per-subfolder.** Each file below loads only when you touch a file in
that folder.

## Folder index

| Folder | File |
|---|---|
| `Models/` | `Models/CLAUDE.md` |
| `Services/` | `Services/CLAUDE.md` |
| `Utils/` | `Utils/CLAUDE.md` |
| `Views/` | `Views/CLAUDE.md` |
| `ViewsUnmanaged/` | `ViewsUnmanaged/CLAUDE.md` |

## Composition root

- `RootScope.cs` - the actual persistent root `LifetimeScope` (not a `RootChildLifetimeScope` -
  this is the scope every child scope is created *from*). Registers `ErrorReportService` **first**,
  deliberately - its exception hooks must be wired before any other container member's
  `Initialize`/`Start` gets a chance to throw (see "Error reporting" below). After that, roughly in
  this order:
  - **the serialized asset refs**, `RegisterInstance`d for everything downstream to inject:
    `PlayData`, `SerializationSettings`, `ViewManagerConfig`, `Camera`, `Volume`, `PanelSettings`,
    `UserLoggerSettings`, `LevelPlayerSettings`, `ScopeManagerSettings`, `ResourceSettings`,
    `GameResources`, `AvatarSettings`, `ReflexBotSettings`, `WarmBotSettings`. The single `BuildSpec`
    is NOT registered as an instance: it is resolved once (`BuildSpecResolver.Resolve`) and handed to
    `BuildSpecService` and the level/collection source lists - not a convenience, it is the whole
    asset-exclusion mechanism (`Docs/Architecture/BUILD_SPECIFICATIONS.md`). `AvatarSettings` moved here from being registered per-scope in
    `Services.Game`, so every screen shares one instance.
  - **loading/serialization**: `SerializationService`, `LoadingScreenService`, `BusyGateService`
    (both `Services.Shared.Progress`), `FileLoaderService`/`LevelLoaderService`/`LevelStateBuilder`/
    `PrefabMaterializer`/`ResourceManager`/`RegistryManager`/`GameResourceMetaRegistry`
    (all `BH.Core.Services`, except `LevelStateBuilder` in `BH.Core`), `InframeObjectIdPool`/`InframeEffectIdPool`
    (`BH.Core.Services.Pools` - they replaced the old single `LevelStateInframePool`),
    `LocalizationService` (the LEVEL's own inline strings, not the UI's) and `BuildSpecService`.
  - **simulation and control**: `LevelPlayer`/`PlayerService`, `BotService` (`AsSelf()` only, see
    `Services/Bots/` below), `InframeAvatarService`, `ControlService` and `InframeCursorService`.
  - **content and browsing**: `LevelsCache`/`LevelsExplorer`, `LevelProtectionService`, and the
    device-wide libraries `CollectionsService` and the per-kind libraries
    `ThemeLibraryService`/`EffectLibraryService`/`ShapeLibraryService`/`PrefabLibraryService` (see
    `Services/CLAUDE.md`).
  - **presentation and app state**: `ViewManager`/`UserLogger`, the single `GameData` instance
    (`RegisterInstance`, shared app-wide mutable state - namespace `BH.Services.Shared`),
    `OverlayUIPanelService`, `SafeAreaService`, `ScopeManager`, `CameraColorService`,
    `AntiAliasingApplier`, `LocalizationTextService`/`LocalizedBinder`, `SettingsApplier`,
    `HintService`, and `RootEntryPoint` last.
  - **a few `UserSettings` sub-objects are `RegisterInstance`d by reference** -
    `Settings.Graphics.Textures`, `Settings.General`, `Settings.GameEditor` - so a consumer reads
    the live group rather than a copy taken at boot.
- `RootEntryPoint.cs` - `IAsyncStartable`: on boot, loads `UserSettings` from disk (creating a
  default file if missing) into `GameData.PullSettings`, calls `PlayerService.InitGame()`, sets
  `GameData.RootEnabled = true`, then `ScopeManager.Boot()` to load the first screen. `Dispose`
  mirrors this in reverse (`RootEnabled = false`, `PlayerService.DisposeGame()`).
- **`RootScope.Awake` builds the app's ONE `PanelRenderer`**, from `Assets/UI Toolkit/UXML/Root.uxml`,
  and waits for its tree before calling `Build()` - which is why `RootEntryPoint` (and with it
  `ScopeManager.Boot`) starts a frame or two into the run. Order inside `Awake` is load-bearing:
  `OverlayUIPanelService` is constructed and initialized BY HAND first, because the panel must have a
  target texture before the component exists, and only then handed to the container as an instance
  (its `Initialize` is idempotent for exactly that second call). `Root.uxml` is two sibling hosts in a
  fixed order - `screen-host` (where a screen's subtree goes) and `overlay-host` after it (loading,
  error, hints, stats).
- **`RootScope.ConfigureSharedUI`** registers everything that is every screen's and no screen's:
  `KeybindingsService`, the seven `Controls*View` panels, `KeybindingsView`, `ProfileView`,
  `CacheCleanupView`, `ProfileTransferView`, `McpSettingsView` (the Game Editor tab's MCP foldout), `StorageAccessView`, `SettingsView`, `QuickSetupView`, `ErrorView`,
  `StatsOverlayView`, `LoadingScreenView`, the shared popups (`DangerousActionView`, `ContextMenuView`,
  `LevelDeleteView`, `ProfileTransferWindowView`, `StorageConsentView`, `TutorialOfferView`, `UpdateRequiredView`), the two hint
  surfaces and `HintRouter`, and `TooltipShortcutRegistry`/`TooltipView`. Much of
  it used to be registered three times over, once per screen scope, against three copies of the same
  markup in `MenuRoot`/`GameRoot`/`EditorRoot.uxml`.
- `Utils/RootChildLifetimeScope.cs` - the abstract base every screen scope (`MenuScope`,
  `GameScope`, `EditorScope` in their own `Services.*` assemblies) derives from. It builds no panel
  any more: it creates a `SimpleUITK` `ViewLayer` - the screen's own `VisualTreeAsset` instantiated
  into `screen-host` - registers `RootChildService`, then hands off to the subclass's
  `ConfigureChild(builder, layer)`, which resolves its elements from `layer.Root`. The layer is marked
  `safe-area-bleed`, since the safe-area walk stops at the first element it insets and a layer taking
  the inset itself would move every screen inside it twice.
- `Services/OverlayUIPanelService.cs` - **the UI is not a screen-space overlay panel; it renders into a
  render texture this service owns**, and `Shared`'s `OverlayUICompositeFeature` composites that texture
  over the finished frame. Constructed and initialized in `RootScope.Awake` **before the panel exists**,
  then registered as an instance: the target must be there before the `PanelRenderer` is, or the panel
  spends its first frames rendering into nothing. Read the service's header for the reason
  it exists at all - UI Toolkit's rendering is broken in the presence of URP post-processing (Bloom most
  sharply) and *no* overlay-panel configuration survives it. Three things here are requirements, not
  choices: the texture carries a **depth-stencil** buffer (the stencil is what a `ScrollView` clips
  with), it is exactly screen-sized (so the screen-to-panel input mapping stays the identity and text
  stays crisp), and the panel is switched to **clearing** it (`clearColor` is off in
  `PanelSettings.asset`, correct for an overlay panel, but in a texture it would accumulate every past
  frame). `PanelSettings` is one shared asset, so `Dispose` restores every field this service touched.
- `Assets/UI Toolkit/Text/PanelTextSettings.asset` - **the panel's only source of CJK glyphs.** The UI's
  one face is JetBrains Mono (`:root` in `Style.uss`), which has none; the global fallback list holds
  dynamic `NotoSansSC-Regular SDF` then `NotoSansTC-Regular SDF`, each with its `-Bold SDF` in weight
  slot 700, so a missing glyph is taken from Noto before UI Toolkit's last-resort OS fallback is ever
  reached. That order also decides the Han-unification form of every ideograph both fonts share:
  Simplified wins, and `SettingsApplier` moves TC to the front for a Traditional reader
  (`IsTraditionalChinese`), restoring the authored order in `Dispose`. A fallback `FontAsset` must be
  built from an IMPORTED `Font` - one made from a file path (`CreateFontAsset(string path, ...)`) is not
  drawn at all under the Advanced Text Generator, not even its Latin. Measured in Play mode, Unity
  6000.6.0f1, 2026-09-28.
  - **Every build carries Chinese, cut to the common set of each script** - no per-region build, no
    language pack. `Helpers/Fonts/build_cjk_fonts.py` makes the four TTFs from Google's variable
    originals (kept in `Helpers/Fonts/Sources/`): SC = GB2312, 6763 hanzi, 2.45 MB per face; TC =
    every Big5 hanzi, 13051, 5.05 MB per face; 15 MB for all four instead of 35.5. The faces need not
    each hold the union - both sit in the chain, so one covers the other (15431 hanzi together) - and
    anything rarer is drawn by the OS font, which ends the chain of both text engines (the script's
    PROBE, `U+4E02 丂`, is the check). The weights are STATIC instances (`wght` 400 and 700): the
    variable files default to 100, and UI Toolkit draws a variable font at its default, so the
    ideographs came out hairline next to JetBrains Mono's 400. Rerunning the script is
    `Helpers/Fonts/README.md`.
  - **Level text takes the same fonts a second time, Regular only.** UniText does not read a TTF: a
    `UniTextFont` embeds its own zstd copy, so `Assets/Art/Fonts/Fallback/NotoSans{SC,TC}-Regular.asset`
    ship about 3.8 MB more, and bold level text is UniText's synthetic bold rather than another copy.
    They form `CJKFallbackStack.asset` (SC family tagged `zh-Hans`, TC `zh-Hant`), which is
    `GameText.prefab`'s `fontStack` - the fallback under every preset and every font a level brings,
    since `TextsProvider` only ever sets `.Font`. `GamePlayer`'s `TextCharacterCache` copies the
    stack onto its warm slots. The Han choice there is not a reorder but `UniTextSettings.Language`,
    which `SettingsApplier` sets to `zh-Hans`/`zh-Hant` for a Chinese reader (`HanLanguageTag`) and
    hands back as authored for everyone else and on `Dispose`.
- `Services/OrientationService.cs` - the sibling of `SafeAreaService`, taking its roots the same way
  and marking the same element. It does two jobs deliberately kept apart: on a phone it WRITES the
  axis lock (`Screen.autorotateTo*` + `AutoRotation` - never a concrete member, which would pin a
  handedness), and everywhere it MEASURES the aspect and marks the panel root `.portrait` or
  `.landscape`, so a narrow desktop window gets the portrait layout with nothing actuated. Unlike its
  neighbour it gates every write on a change, because writing `Screen.orientation` on Android can
  force a configuration change and a surface recreation - the header says so, since the file beside
  it says the opposite for the opposite reason. Boot is the first tick rather than an
  `IInitializable`; `Capture`/`Restore` follow `AntiAliasingApplier` so an Editor session never leaves
  the device turned. Which context is live is pushed by `RootChildService`, exactly as
  `ShortcutContext` is.
- `Services/DisplayApplier.cs` - window mode, window resolution and render scale, applied and
  restored by `SettingsApplier` the way `AntiAliasingApplier` is. It is the ONLY writer of the URP
  asset's render scale: that job moved here whole rather than gaining a second owner, and
  `LevelPlayerSettings`' per-device value and the player's own COMPOSE by multiplication. Window mode
  and resolution get no restore - the render scale is a shared project asset that outlives Play mode,
  the window is the player's own. Window, vsync and F11: `Docs/Architecture/WINDOW_AND_DISPLAY.md`;
  `LowMemoryService`: `Docs/Architecture/MEMORY_PRESSURE.md`.
- `Services/AudioApplier.cs` - the third of that shape, and it exists because **nothing read
  `UserSettings.Audio` at all**: the three sliders wrote `settings.json`, the file kept the value
  across sessions, and not one of them reached a decibel. Master goes to `AudioListener.volume`
  (captured and restored, since it survives exiting Play mode); Game goes to
  `LevelPlayer.GameVolume`, which MULTIPLIES into the per-track volume `BuildAudioJob` computes -
  a write there would discard the level's own authored `Volume` keyframes. **UI and Editor UI are not
  applied here**: `Services.Shared`'s `AppAudioService` reads them per sound through its
  `AudioChannel` (`Docs/Architecture/INTERFACE_SOUND.md`).
- `Services/SafeAreaService.cs` - insets **every** screen from `Screen.safeArea`, so a new screen
  cannot be written that lays out under a cutout. `RootViewsService` registers the one panel root
  once per session, which is why no screen scope mentions it. **Every inset is a margin, never a padding** - Yoga
  lays an absolutely positioned child out against the parent's border box and ignores its padding,
  and every direct child of a screen root here is absolute, so a root padding is a silent no-op. The
  service walks down from the root making one three-way decision per element: unmarked → inset by
  margin and stop; `safe-area-bleed` → do not inset, recurse into its children (a background, or a
  transparent `TemplateContainer` passing the inset through); `safe-area-ignore` → leave the subtree
  alone (a coordinate surface like `input-camera` or the context-menu backdrop). Re-applies every
  frame behind `ApplyEveryFrame`, and prints one diagnostic line per screen behind `LogFirstApply`.
  Every edge is floored at `SafeAreaInsets.MinInset` (12 panel points) as a MAXIMUM against the
  cutout, never a sum - which is what gives PC, where no cutout is ever reported, a base safe zone
  from the same code path. Math lives in `Services.Shared`'s `SafeAreaInsets`. See
  `Docs/Architecture/UI_LAYOUT.md`.
- **UI clipping is not a UI-layer problem, and no sweep belongs here.** `Utils/PanelClipFix.cs` used to
  clear `UsageHints.GroupTransform` off every `ScrollView`, per screen and again per popup click; it is
  deleted along with `Shared`'s `ClearGroupTransform*` helpers. The hint was never the cause, and such a
  pass cannot win: the hint is re-applied by controls this project does not own, and a rounded corner
  picks the stencil path regardless of any hint - which is why the same dropdown worked or broke
  seemingly at random.
- `Services/RootChildService.cs` - `IInitializable`/`IDisposable` companion `RootChildLifetimeScope`
  always registers, and it now owns only what is genuinely per-screen: on `Initialize` it points
  `KeybindingsService` at this screen's `ShortcutContext` (before the views, so a view subscribing to
  its own shortcut finds the dispatcher already pointed here) and registers this screen's views
  through `ViewLayer.Register`; on `Dispose` it disposes the layer and puts the context back to
  `Global`. **`ViewLayer.Register` skips a view that already has a manager** - VContainer merges the
  parent container's collection into the child's, so the list a screen is handed includes every
  app-wide view registered before it.
- `Services/RootViewsService.cs` - the screen-INDEPENDENT half of the above, done once: it hands the
  panel root to `SafeAreaService`, `OrientationService` and `UINavigationService`, and registers the app-wide views with NO
  owner, which is what keeps `ViewLayer.Dispose` (`ClearOwner`) from taking Settings or the loading
  screen down with a screen. Its own `Dispose` is a full `ViewManager.Clear()`, correct because by
  then the app itself is going away.

## Conventions specific to this folder

- Every top-level service registered in `RootScope` is a **true singleton for the whole app
  session** - it outlives every `ScopeManager.Load`/`Unload` screen swap. Don't assume a
  `Services.Root` service gets reset between screens; if a screen needs fresh per-load state, that
  belongs in the screen's own scope or is driven off `PlayerService`'s `LevelStarted`/`LevelStopped`
  events (see `BaseLevelInframeService`).
- `GameData` (registered here, `BH.Services.Shared`) is the one piece of app-wide mutable state
  everything else reads/writes through - screen scopes never construct their own; they inject the
  instance `RootScope` created.
- New per-frame inframe services in *other* `Services.*` assemblies should subclass one of the three
  `Utils/Base*InframeService` classes above rather than hand-rolling `IInitializable`/`ITickable` -
  pick based on whether the service needs to exist without a loaded level (`BaseInframeService`/
  `BaseInframeServiceNoTick`) or only while a level is playing (`BaseLevelInframeService`).
