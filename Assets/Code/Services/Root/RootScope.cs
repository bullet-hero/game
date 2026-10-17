using System;
using System.Collections.Generic;
using System.IO;
using BH.Core;
using BH.Core.Models.Collections;
using BH.Core.Models.Levels;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.GamePlayer;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Warm;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Serialization;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Root.Views;
using BH.Services.Root.Views.Controls;
using BH.Services.Root.Views.Keybindings;
using BH.Services.Root.Views.Statistics;
using BH.Services.Root.ViewsUnmanaged;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using BH.Services.Root.Services.Bots;
using BH.Services.Root.Services.Cloud;
using BH.Services.Root.Services.ProfileTransfer;
using BH.Services.Shared;
using BH.Services.Shared.Achievements;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Audio;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Build;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Elements;
using BH.Services.Shared.Levels;
using BH.Services.Shared.Performance;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Steam;
using BH.Services.Shared.Storage;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Services.Shared.Tutorial;
using BH.Shared.Localization;
using SimpleUITK;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace BH.Services.Root
{
    public class RootScope : LifetimeScope
    {
        [SerializeField] private PlayData _playData;
        [SerializeField] private SerializationSettings _serializationSettings;
        [SerializeField] private ViewManagerConfig _viewManagerConfig;
        [Space] [SerializeField] private Camera _camera;
        [SerializeField] private Volume _volume;
        [SerializeField] private PanelSettings _panelSettings;
        [Space] [SerializeField] private UserLoggerSettings _loggerSettings;
        [SerializeField] private LevelPlayerSettings _playerSettings;
        [SerializeField] private ScopeManagerSettings _scopeManagerSettings;
        [SerializeField] private ResourceSettings _resourceSettings;
        [SerializeField] private GameResources _gameResources;

        // Registered at the root because the warm bot's verifier needs the hit rule (a hit blocks damage for
        // DamageTimeout); a replay without it counts every frame of an overlap. GameScope resolves the same
        // instance.
        [SerializeField] private AvatarSettings _avatarSettings;

        [FormerlySerializedAs("_botSettings")] [SerializeField]
        private ReflexBotSettings _reflexBotSettings;

        [SerializeField] private WarmBotSettings _warmBotSettings;

        [SerializeField] private AchievementIconSet _achievementIcons;

        // Written by the build, never an author: EMPTY in the scene on disk. BuildSpecSceneProcessor rewrites
        // it on the temporary scene copy and the Editor asks BuildSpecResolver; a saved value would be a
        // second answer that travels through git. Hidden but still serialized, which is all the build needs.
        [HideInInspector] [SerializeField] private BuildSpec _buildSpec;
        [SerializeField] private VisualTreeAsset _rootAsset;

        private ScreenPanel _panel;
        private OverlayUIPanelService _overlayPanel;

        // ONE PANEL FOR THE WHOLE APP, built first; a screen is a ViewLayer subtree. PanelRenderer builds its
        // tree on UI Toolkit's dirty flag, so Awake waits for the root once per session. Order is
        // load-bearing: OverlayUIPanelService is built by hand first (Docs/Architecture/COMPOSITION.md).

        /// <summary> A budget, not a timeout: a panel that has no tree after this many frames is broken
        /// rather than slow, and one error line is better than a game that never boots. </summary>
        private const int PanelReadyFrameBudget = 600;

        protected override void Awake()
        {
            autoRun = false;
            base.Awake();

            BuildWhenPanelReady().Forget();
        }

        private async UniTaskVoid BuildWhenPanelReady()
        {
            _overlayPanel = new OverlayUIPanelService(_panelSettings);
            _overlayPanel.Initialize();

            _panel = CreatePanel();

            try
            {
                for (var frame = 0; _panel.Root == null; frame++)
                {
                    if (frame > PanelReadyFrameBudget)
                    {
                        BHLogger.LogError("The root panel never received its visual tree, so no screen " +
                                          "can be built. Check that RootScope's root asset and panel settings " +
                                          "are both assigned.", this, nameof(RootScope));
                        return;
                    }

                    await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate, destroyCancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }

            // Back before the container queries them; SettingsView detaches its own again in Initialize.
            _panel.RestoreDeferred();
            Build();

            _panel.MarkBuilt();
        }

        private ScreenPanel CreatePanel()
        {
            var go = new GameObject(nameof(PanelRenderer));
            go.transform.SetParent(transform, false);

            var renderer = go.AddComponent<PanelRenderer>();

            // Asset first, settings second, and the order is not cosmetic: the asset's setter only marks
            // the component dirty, while the panel-settings setter is what builds the tree - so assigning
            // them the other way round builds an empty tree first and rebuilds it on the next update.
            renderer.visualTreeAsset = _rootAsset;
            renderer.panelSettings = _panelSettings;

            return new ScreenPanel(renderer);
        }

        protected override void Configure(IContainerBuilder builder)
        {
            // Resolved once, used twice: BuildSpecService and the level source list below must read the same
            // spec, and the list does not go through a service. In a player this is _buildSpec; in the Editor
            // the build target picks it.
            var buildSpec = BuildSpecResolver.Resolve(_buildSpec);

            // Registered first and eagerly (IInitializable) so its exception hooks are wired
            // before anything else in this container gets a chance to initialize/start and throw.
            builder.Register<ErrorReportService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Beside the error hooks and for the same reason: both answer something the OS says
            // rather than something the game does, so neither may depend on a screen existing. Its
            // event reaches upward to whoever is open at the time - see the service's own header.
            builder.Register<LowMemoryService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            builder.RegisterInstance(_playData);
            builder.RegisterInstance(_serializationSettings);
            builder.RegisterInstance(_viewManagerConfig);

            builder.RegisterInstance(_camera);
            builder.RegisterInstance(_volume);
            builder.RegisterInstance(_panelSettings);

            builder.RegisterInstance(_loggerSettings);
            builder.RegisterInstance(_playerSettings);
            builder.RegisterInstance(_scopeManagerSettings);
            builder.RegisterInstance(_resourceSettings);
            builder.RegisterInstance(_gameResources);
            builder.RegisterInstance(_avatarSettings);
            builder.RegisterInstance(_reflexBotSettings);
            builder.RegisterInstance(_warmBotSettings);
            builder.RegisterInstance(_achievementIcons);

            builder.Register<SerializationService>(Lifetime.Singleton).AsSelf();

            // Registered early so reverse-order disposal tears them down LAST. ILoadingProgress (the half
            // Core can see) resolves off the same registration.
            builder.Register<LoadingScreenService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<BusyGateService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            builder.Register<FileLoaderService>(Lifetime.Singleton).AsSelf();
            builder.Register<PendingSaveFlushService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            builder.Register<LevelLoaderService>(Lifetime.Singleton).AsSelf();
            builder.Register<InframeObjectIdPool>(Lifetime.Singleton).AsSelf();
            builder.Register<InframeEffectIdPool>(Lifetime.Singleton).AsSelf();
            builder.Register<PrefabMaterializer>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<ResourceManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<RegistryManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameResourceMetaRegistry>(Lifetime.Singleton).AsSelf();
            builder.Register<LocalizationService>(Lifetime.Singleton).AsSelf();
            builder.Register<BuildSpecService>(Lifetime.Singleton).WithParameter(buildSpec).AsSelf();

            var gameData = new GameData();

            // The LIVE texture settings object: Core services (LevelLoaderService) read it without GameData
            // and a change reaches the next load, so nothing applies it the way AntiAliasingApplier applies
            // its own.
            builder.RegisterInstance(gameData.Settings.Graphics.Textures).AsSelf();

            // Same arrangement: resource concurrency and fetch timeout, read by Core's
            // RegistryManager/ResourceManager (Docs/Issues/EDITOR_SETTINGS_HISTORY.md).
            builder.RegisterInstance(gameData.Settings.General).AsSelf();

            // And once more for the editor's own group, which GameEditor-layer types take (they see
            // the SDK but not Services.Shared, so GameData is out of reach there by design).
            builder.RegisterInstance(gameData.Settings.GameEditor).AsSelf();

            builder.Register<LevelStateBuilder>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<LevelPlayer>(Lifetime.Singleton).WithParameter(gameData.Settings).AsSelf()
                .AsImplementedInterfaces();
            builder.Register<PlayerService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // AsSelf only, like BotService: its frame buffers are allocated on the first measurement.
            builder.Register<LevelDemandAnalyzer>(Lifetime.Singleton).AsSelf();
            builder.Register<DeviceProfileService>(Lifetime.Singleton).AsSelf();
            builder.Register<DeviceBenchmarkService>(Lifetime.Singleton).AsSelf();

            // AsSelf only: no lifecycle to tick, and an interface sweep must not construct it. Built on first
            // request, so a session that never autoplays never allocates the lookahead.
            builder.Register<BotService>(Lifetime.Singleton).AsSelf();
            builder.Register<AvatarSkinService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<InframeAvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // The control core is root-lifetime on purpose: last-used device and gyro calibration have
            // to survive a screen swap (see ControlService's own comment).
            builder.Register<ControlService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<InframeCursorService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Root lifetime like ControlService: time in app, per screen and the leading device are things no
            // screen can measure. The store is plain (it owns files); the service takes the interfaces (tick,
            // ILevelProgressSource).
            builder.Register<StatisticsStore>(Lifetime.Singleton).AsSelf();
            builder.Register<StatisticsService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<AchievementsService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // SuppressGameSaves: the state (Services.Shared, so every screen can read it) and the
            // flow that leaves it (here, beside the statistics it discards).
            builder.Register<GameSavesService>(Lifetime.Singleton).AsSelf();
            builder.Register<GameSavesFlow>(Lifetime.Singleton).AsSelf();

            builder.Register<LevelsCache>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // Rich Presence; subscribes to nothing in a build without Discord (DiscordPresence).
            builder.Register<DiscordPresenceService>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<LevelProtectionService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            // The level browsers' filters for the session - see LevelBrowserStates.
            builder.Register<LevelBrowserStates>(Lifetime.Singleton);
            // A ready INSTANCE, never a factory: VContainer resolves IReadOnlyList<T> as "every T registered
            // here", so a child scope got an empty list (Docs/Architecture/COMPOSITION.md). Decided at boot
            // from the BuildSpec; the player's own folder is always a source.
            builder.RegisterInstance<IReadOnlyList<ILevelSource>>(
                BuildLevelSources(gameData.Settings.General, buildSpec));
            builder.Register<LevelsExplorer>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // App-wide: one view with two hosts in assemblies that cannot see each other. The cleanup service
            // sweeps what outlives a level folder on purpose (statistics, backups).
            builder.Register<LevelDeleteService>(Lifetime.Singleton).AsSelf();
            builder.Register<LevelCacheCleanupService>(Lifetime.Singleton).AsSelf();

            // The pickers live here rather than in the editor's scope since Settings exports and
            // imports a whole profile; EditorScope resolves this same instance from its parent.
            builder.Register<FileSystemService>(Lifetime.Singleton).AsSelf();
            builder.Register<LocalSettingsService>(Lifetime.Singleton).AsSelf();
            // Cloud saves; idle in a build without a store (CloudStoreProvider).
            builder.Register<CloudSyncService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // The MCP bridge: one registry of method handlers, the listener that feeds it, and the handlers
            // every screen answers. The editor scope adds its own on top (Docs/Plans/LEVEL_MCP_PLAN_COMPLETED.md).
            builder.Register<AgentHandlerRegistry>(Lifetime.Singleton).AsSelf();
            builder.Register<AgentBridgeService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<AppNavigationService>(Lifetime.Singleton).AsSelf();
            builder.Register<RootAgentHandlers>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<ProfileTransferService>(Lifetime.Singleton).AsSelf();

            builder.Register<ThemeLibraryService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<EffectLibraryService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<ShapeLibraryService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<PrefabLibraryService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // Collections compose like levels do, and for the same reason as an instance: the sources
            // are decided at boot from the spec, and a child scope must see the root's list.
            builder.RegisterInstance(
                new CollectionSources(BuildCollectionSources(gameData.Settings.General, buildSpec)));
            builder.Register<CollectionsService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            builder.Register<ViewManager>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<UserLogger>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            builder.RegisterInstance(gameData).AsSelf();

            // Already constructed and initialized in Awake, before the PanelRenderer existed - handed
            // over rather than built here, since the container is what runs after the panel, not
            // before it (see the note on Awake).
            builder.RegisterInstance(_overlayPanel).AsSelf().AsImplementedInterfaces();
            builder.RegisterInstance(_panel).AsSelf();

            // Root-lifetime because there is one panel: it registers that panel's root once, and every
            // screen added into it inherits the walk (see RootViewsService).
            builder.Register<SafeAreaService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Beside SafeAreaService: both mark the one panel root. Registered before ScopeManager so its
            // Restore (the phone's rotation lock) runs while ControlService and GameData are alive.
            builder.Register<OrientationService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // The third service marking that same element, and for the third form of the same
            // reason: one panel means one tree, and which part of it owns focus navigation is a
            // question about the whole tree rather than about any screen in it.
            builder.Register<UINavigationService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

#if UNITY_EDITOR || BH_PROFILING
            // The only reader that is not shipped: it counts what the panel holds, to explain UI Toolkit's
            // own per-frame walk. Registered behind the gate, so a release build has no service at all.
            builder.Register<PanelCensusService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
#endif

            // Marks no element and therefore stands slightly apart from the three above, but is
            // root-lifetime for the same reason they are: which device the player is holding is a
            // fact about the session, not about a screen, and the mouse cursor it hides is a global.
            builder.Register<InterfaceDeviceService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            ConfigureSharedUI(builder, _panel.Root);

            // AsSelf only, and no interfaces to pick up: it reads the command line in its
            // constructor and answers questions afterwards, so an Initialize would be a second
            // moment at which the arguments could be read.
            builder.Register<LaunchArgsService>(Lifetime.Singleton).AsSelf();

            builder.Register<ScopeManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<CameraColorService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Stops the world camera while an opaque full-screen view (`covers-world`) hides it -
            // rendering only; the level keeps simulating underneath. See the service's header.
            builder.Register<WorldCoverService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Plain singleton, no interfaces: SettingsApplier owns when it is applied and restored,
            // so this must not get an Initialize/Dispose of its own on top of that.
            builder.Register<AntiAliasingApplier>(Lifetime.Singleton).AsSelf();

            // SettingsApplier owns when this applies and restores, so no Initialize/Dispose of its own. The
            // ONLY writer of the URP render scale; LevelPlayerSettings' per-device value and the player's own
            // compose inside it.
            builder.Register<DisplayApplier>(Lifetime.Singleton).AsSelf();

            // The reader to that writer, and it needs its interfaces: it ticks. It records the size
            // of a window the player dragged so DisplayApplier stops putting the stored one back -
            // and it writes the SETTING, never Screen, so the two never fight over the window.
            builder.Register<WindowSizeRecorder>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Beside it because it is the other ticker that writes a global on `Screen` rather than
            // a setting - and like OrientationService's rotation lock, the thing it writes outlives
            // the process's own idea of itself, so it has to be handed back on the way out.
            builder.Register<ScreenWakeService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Third of the same shape. It owns the two volumes that reach an engine API at all -
            // AudioListener.volume and the level tracks' multiplier - which is what UserSettings
            // .Audio never had: the sliders wrote the file and nothing read it back.
            builder.Register<AudioApplier>(Lifetime.Singleton).AsSelf();

            // Before SettingsApplier, which pushes the language change into it. ILocalizedText is what screen
            // assemblies resolve (they do not reference UnityEngine.Localization); the binder holds elements
            // weakly.
            builder.Register<LocalizationTextService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<LocalizedBinder>(Lifetime.Singleton).AsSelf();

            builder.Register<UiFallbackFontService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<SettingsApplier>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // F11: here and not in a screen, because the window outlives every screen. Own
            // Initialize/Dispose, since it owns a SUBSCRIPTION (none on a platform with no window to toggle).
            builder.Register<FullscreenToggleService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Plain singleton, no lifecycle: it answers a question. App-wide so a missing-key warning is once
            // per key per session. The two hint surfaces and HintRouter are registered in ConfigureSharedUI.
            builder.Register<HintService>(Lifetime.Singleton).AsSelf();

            builder.Register<RootEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }

        // Where levels come from, composed once at boot in the browser's order: the writable player folder
        // first. A source the spec asks for but that cannot be resolved is SKIPPED WITH A WARNING - a spec
        // authored ahead of the code is legitimate in development, and refusing to boot would be worse.
        private static List<ILevelSource> BuildLevelSources(GeneralSettings generalSettings, BuildSpec spec)
        {
            var sources = new List<ILevelSource> { LevelsExplorer.CreateLocalSource() };

            // After the local one (browser order), registered unconditionally: a build without levels has no
            // index.json, read as an empty catalogue, and the browser hides its source chips at one source.
            sources.Add(new StreamingAssetsLevelSource(generalSettings));

            if (spec == null) return sources;

            foreach (var asset in spec.LevelSources)
            {
                if (asset == null) continue;

                var source = CreateLevelSource(asset, spec, generalSettings);
                if (source != null) sources.Add(source); // CreateLevelSource said why when it did not.
            }

            return sources;
        }

        // EVERY FAILURE HERE IS A WARNING AND A SKIPPED SOURCE, never a throw: this runs inside Configure, so
        // an escape takes the whole container down, and none of the causes is the player's problem.

        /// <summary> The source a level source asset describes, or null when this build cannot build
        /// one - having said so exactly once. </summary>
        private static ILevelSource CreateLevelSource(LevelSourceAsset asset, BuildSpec spec,
            GeneralSettings generalSettings)
        {
            switch (asset.Kind)
            {
                // Never createIfMissing: this folder belongs to somebody else, and its absence means
                // the store is not installed or nothing is subscribed - not that the game should
                // invent a directory in their tree.
                case LevelSourceKind.AbsolutePath:
                    if (!string.IsNullOrWhiteSpace(asset.Path))
                        return new DirectoryLevelSource(asset.Id, new DirectoryInfo(asset.Path),
                            isWritable: false, createIfMissing: false);

                    BHLogger.LogWarning<RootScope>(
                        $"Level source '{asset.Id}' has no path - it contributes no levels");
                    return null;

                // Null means this build ships no Steam assembly - the only thing decided here. Steam running,
                // online, subscribed: the source answers when a browser asks.
                case LevelSourceKind.SteamWorkshop:
                    var workshop = SteamWorkshopSourceProvider.Create(asset.Id, spec.SteamAppId,
                        generalSettings);
                    if (workshop != null) return workshop;

                    BHLogger.LogWarning<RootScope>(
                        $"Level source '{asset.Id}' wants the Steam workshop, which this build has " +
                        "no Steam integration for - it contributes no levels");
                    return null;

                default:
                    BHLogger.LogWarning<RootScope>(
                        $"Level source '{asset.Id}' asks for {asset.Kind}, which is not " +
                        "implemented yet - it contributes no levels");
                    return null;
            }
        }

        // The player's folder first, then the workshop - only when the spec already asks for it as a LEVEL
        // source: one Workshop item kind carries both, so a spec entry of its own would be a second switch
        // for one fact.
        private static List<ICollectionSource> BuildCollectionSources(GeneralSettings generalSettings, BuildSpec spec)
        {
            var sources = new List<ICollectionSource>
            {
                new DirectoryCollectionSource(CollectionSourceIds.Local,
                    Core.Utils.PathUtils.GetCollectionsDirectoryInfo(),
                    isWritable: true, createIfMissing: true),
            };

            if (spec == null) return sources;

            foreach (var asset in spec.LevelSources)
            {
                if (asset == null || asset.Kind != LevelSourceKind.SteamWorkshop) continue;

                var workshop = SteamWorkshopSourceProvider.CreateCollections(CollectionSourceIds.Workshop,
                    spec.SteamAppId, generalSettings);
                if (workshop != null) sources.Add(workshop);
                break;
            }

            return sources;
        }

        private static void ConfigureSharedUI(IContainerBuilder builder, VisualElement root)
        {
            // App-wide now that the panel is: the screen it answers for is state it is told about
            // (`SetContext`), pushed by each screen's own `RootChildService` as it loads. `Global` is
            // what it resolves at rest, which is also what it is between two screens.
            builder.Register<KeybindingsService>(Lifetime.Singleton)
                .WithParameter(ShortcutContext.Global)
                .WithParameter(root)
                .AsImplementedInterfaces().AsSelf();

            // The Controls tab's panels: each is its own .uxml and its own unmanaged view, adopted by
            // SettingsView (and the device panel adopts the four device ones, one foldout each).
            builder.RegisterViewUnmanaged<ControlsActiveView>(root, "controls-active-summary");
            builder.RegisterViewUnmanaged<ControlsCommonView>(root, "controls-common");
            builder.RegisterViewUnmanaged<ControlsKeyboardMouseView>(root, "controls-keyboard-mouse-group");
            builder.RegisterViewUnmanaged<ControlsTouchscreenView>(root, "controls-touchscreen-group");
            builder.RegisterViewUnmanaged<ControlsGamepadView>(root, "controls-gamepad-group");
            builder.RegisterViewUnmanaged<ControlsDeviceGyroView>(root, "controls-device-gyro-group");
            builder.RegisterViewUnmanaged<ControlsDeviceView>(root, "controls-device-panel");

            // Its rows are built from ShortcutCatalog, so the .uxml carries the containers only - and
            // the catalog is the whole catalog, not this screen's slice of it, which is what makes one
            // instance for the session correct.
            builder.RegisterViewUnmanaged<KeybindingsView>(root, "keybindings-panel");
            builder.RegisterViewUnmanaged<ProfileView>(root, "profile-panel");

            // The Other tab's storage rows, adopted by SettingsView exactly as the two above are.
            builder.RegisterViewUnmanaged<CacheCleanupView>(root, "cache-cleanup-panel");
            builder.RegisterViewUnmanaged<ProfileTransferView>(root, "profile-transfer-panel");
            builder.RegisterViewUnmanaged<CloudStatusView>(root, "cloud-status-panel");

            // The Game Editor tab's MCP foldout, adopted by SettingsView the same way.
            builder.RegisterViewUnmanaged<McpSettingsView>(root, "mcp-settings-panel");

            // The second half of explicit permission on Android (StorageConsentView explains the ask first).
            // App-wide: Settings is shared by all three screens.
            builder.RegisterViewUnmanaged<StorageAccessView>(root, "storage-access-panel");

            builder.RegisterView<SettingsView>(root, "settings-screen");

            // Beside Settings for the same reason Settings is here: the menu opens it, and so does
            // the first launch before any screen of its own exists.
            builder.RegisterView<QuickSetupView>(root, "quick-setup-view");
            builder.RegisterView<ErrorView>(root, "error-screen");

            // Diagnostics, loading and help must not be missing from the screen being diagnosed, loaded or
            // learned, so they live in the panel every screen draws into. HintRouter listens on the panel
            // root, so a `?` works anywhere.
            builder.RegisterViewUnmanaged<StatsOverlayView>(root, "stats-overlay");
            builder.RegisterViewUnmanaged<BenchmarkOverlayView>(root, "benchmark-overlay");
            builder.RegisterViewUnmanaged<LoadingScreenView>(root, "loading-screen");
            builder.RegisterViewUnmanaged<SaveIndicatorView>(root, "save-indicator");
            builder.RegisterViewUnmanaged<AchievementToastView>(root, "achievement-toast");

            // Moved up from the editor: the level browser is one view hosted by two screens, and the editor's
            // copy drew UNDER the settings screens over it. Both are IInitializable; nothing may AddChild
            // them as well.
            builder.RegisterViewUnmanaged<DangerousActionView>(root, "dangerous-action-view");
            builder.RegisterViewUnmanaged<ContextMenuView>(root, "context-menu-view");

            // The one delete window in the game. It replaced a hand-rolled one declared inside
            // LevelSettingsScreen.uxml, which meant the level currently open was deleted by a
            // different question - and a different set of consequences - than every other level.
            builder.RegisterViewUnmanaged<LevelDeleteView>(root, "level-delete-view");

            // The level browsers' Filters window, one for both of them, beside the delete window and
            // for the same reason: the menu cannot see Services.GameEditor, and the editor's browser is
            // drawn inside a panel a screen-local window would sit underneath.
            builder.RegisterViewUnmanaged<LevelFiltersView>(root, "level-filters-view");
            builder.RegisterViewUnmanaged<ProfileTransferWindowView>(root, "profile-transfer-view");
            builder.RegisterViewUnmanaged<BenchmarkWindowView>(root, "benchmark-window-view");
            builder.RegisterViewUnmanaged<StorageConsentView>(root, "storage-consent-view");
            builder.RegisterViewUnmanaged<TutorialOfferView>(root, "tutorial-offer-view");

            // One update window for the whole game - see UpdateRequiredView's header.
            builder.RegisterViewUnmanaged<UpdateRequiredView>(root, "update-required-view");
            builder.RegisterViewUnmanaged<HintWindowView>(root, "hint-window-view");
            builder.RegisterViewUnmanaged<HintTooltipView>(root, "hint-tooltip-view");
            builder.Register<HintRouter>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // Same arrangement for the `tooltip` every control carries, which UI Toolkit draws nowhere in a
            // player. One router on the panel root covers every screen, modal and pooled row; the registry
            // adds the shortcut line.
            builder.Register<TooltipShortcutRegistry>(Lifetime.Singleton).AsSelf();
            builder.RegisterViewUnmanaged<TooltipView>(root, "tooltip-view");
            builder.Register<TooltipRouter>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // Same trick as HintRouter, for sound: every button audible with no view opting in. Here and not
            // in a screen, because a screen-owned pool dies with it and cuts off the sound of leaving that
            // screen.
            builder.Register<AppAudioService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<UiSoundSilence>(Lifetime.Singleton).AsSelf();
            builder.Register<UiSoundRouter>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // The phone's text and number input, app-wide for HintRouter's reason. On desktop it ignores the
            // mouse pointer, so FieldMouseDragger keeps every drag.
            builder.RegisterViewUnmanaged<FieldInputWindowView>(root, "field-input-view");
            builder.Register<PointerScrubService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            builder.Register<RootViewsService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }
    }
}