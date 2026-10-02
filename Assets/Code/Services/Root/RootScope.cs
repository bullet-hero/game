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
using BH.Services.Root.Services.ProfileTransfer;
using BH.Services.Shared;
using BH.Services.Shared.Audio;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Build;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Elements;
using BH.Services.Shared.Levels;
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

        // REGISTERED HERE RATHER THAN IN GameScope, WHERE IT USED TO LIVE ALONE, because the warm
        // bot's verifier needs the one rule on it: a hit costs a life and then blocks damage for
        // DamageTimeout, so the game counts at most one hit per second however long the avatar sits
        // inside something. A replay without that rule counts every frame of an overlap and reports
        // an order of magnitude too many. The asset was already in Settings/Root; GameScope keeps its
        // own reference and resolves the same instance.
        [SerializeField] private AvatarSettings _avatarSettings;

        [FormerlySerializedAs("_botSettings")] [SerializeField]
        private ReflexBotSettings _reflexBotSettings;

        [SerializeField] private WarmBotSettings _warmBotSettings;

        // WRITTEN BY THE BUILD, NEVER BY AN AUTHOR, so it is EMPTY in the scene on disk and hidden
        // from the inspector. BuildSpecSceneProcessor rewrites it on the temporary scene copy from
        // the build's own symbols, and the Editor answers the same question from the active build
        // target instead (BuildSpecResolver) - a value saved here would be a second answer that
        // travels through git and outlives the question, which is exactly what it did: the scene
        // carried Spec_ANDROID_FREE while every desktop session ran as Windows/Independent.
        // Hiding it keeps it SERIALIZED, which is all the build needs - SerializedObject reaches a
        // hidden field exactly as before.
        [HideInInspector] [SerializeField] private BuildSpec _buildSpec;
        [SerializeField] private VisualTreeAsset _rootAsset;

        private ScreenPanel _panel;
        private OverlayUIPanelService _overlayPanel;

        // ONE PANEL FOR THE WHOLE APP, BUILT BEFORE ANYTHING ELSE IS. Every screen used to own a
        // `PanelRenderer` and wait for UI Toolkit to hand it a tree; a screen swap therefore destroyed
        // one panel and waited frames for the next, and in that gap there was nowhere to draw a loading
        // indicator - a black screen no service could cover. The panel is built here instead, once, and
        // a screen is a subtree inside it (`SimpleUITK`'s `ViewLayer`).
        //
        // The wait did not disappear, it moved: `PanelRenderer` (which replaced the deprecated
        // `UIDocument` in Unity 6.5) builds its tree when UI Toolkit processes the component's dirty
        // flag, not inside `Awake`, and `rootVisualElement` is internal - a reload callback is the only
        // way in. So this scope stops auto-running, waits for the root ONCE PER SESSION and builds
        // itself, which is why `RootEntryPoint` (and with it `ScopeManager.Boot`) starts a frame or two
        // into the run.
        //
        // ORDER INSIDE `Awake` IS LOAD-BEARING: the panel's target texture must exist before the
        // component does, or the panel spends its first frames rendering into nothing. That is why
        // `OverlayUIPanelService` is constructed and initialized by hand here rather than being left to
        // the container, and handed over as an instance afterwards (its `Initialize` is idempotent).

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
            // RESOLVED ONCE AND USED TWICE, and the two uses are the reason it is a local. The spec
            // reaches the game by two different roads - BuildSpecService, and the level source list
            // built below - and only the first goes through a service. Resolving inside the service
            // alone would leave the sources reading whichever spec the scene happened to carry, which
            // is a divergence nothing on screen could explain.
            //
            // In a player this IS `_buildSpec`, rewritten on the temporary scene copy by
            // BuildSpecSceneProcessor; in the Editor it is whichever spec the active build target
            // selects. See BuildSpecResolver.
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

            builder.Register<SerializationService>(Lifetime.Singleton).AsSelf();

            // Registered before everything that reports into them, and early enough that VContainer's
            // reverse-order disposal tears them down LAST - every screen and every level operation that
            // could still be holding a session is already gone by then. `ILoadingProgress` (the half
            // `Core` can see, since it cannot reference this layer) resolves off the same registration.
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

            // The player's texture settings, registered as the LIVE object that lives on
            // UserSettings: Core-layer services load a level's images under them (LevelLoaderService
            // does it for every level logo in the list) and must not have to see GameData to do it.
            // Live rather than copied, so a settings change is picked up by the next load with
            // nothing to push - which is also why nothing applies these the way AntiAliasingApplier
            // applies its own.
            builder.RegisterInstance(gameData.Settings.Graphics.Textures).AsSelf();

            // The same arrangement for the same reason, one group over: how many resources load at
            // once and how long a fetch waits are the player's, and RegistryManager/ResourceManager
            // are Core-layer services that must not see GameData to read them. Both used to take
            // those two numbers off ResourceSettings while the settings screen wrote this copy and
            // nothing read it - see docs/issues/EDITOR_SETTINGS_HISTORY.md.
            builder.RegisterInstance(gameData.Settings.General).AsSelf();

            // And once more for the editor's own group, which GameEditor-layer types take (they see
            // the SDK but not Services.Shared, so GameData is out of reach there by design).
            builder.RegisterInstance(gameData.Settings.GameEditor).AsSelf();

            builder.Register<LevelStateBuilder>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<LevelPlayer>(Lifetime.Singleton).WithParameter(gameData.Settings).AsSelf()
                .AsImplementedInterfaces();
            builder.Register<PlayerService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // AsSelf only, deliberately: the bot has no lifecycle of its own to tick and must
            // not be constructed by an interface sweep. It is built on the first frame a screen
            // actually asks it for input, which is what keeps a session that never autoplays
            // from allocating the lookahead at all.
            builder.Register<BotService>(Lifetime.Singleton).AsSelf();
            builder.Register<InframeAvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // The control core is root-lifetime on purpose: last-used device and gyro calibration have
            // to survive a screen swap (see ControlService's own comment).
            builder.Register<ControlService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<InframeCursorService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // The player's own statistics. Root-lifetime for the reason ControlService is: three of
            // the things it measures - time in the app, time per screen, and which device is
            // leading - are precisely the things no single screen can measure about itself. The
            // store is registered plainly (it only owns files); the service takes its interfaces,
            // which is what makes it tick and what gives the level browser its ILevelProgressSource.
            builder.Register<StatisticsStore>(Lifetime.Singleton).AsSelf();
            builder.Register<StatisticsService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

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
            // WHERE LEVELS ARE READ FROM, as a list rather than as a hard-coded folder. Every
            // build has the player's own directory; a store build adds its subscribed-content
            // folder through its BuildSpec, and this is the only place that composition happens.
            // REGISTERED AS A READY INSTANCE, and it has to be one rather than a factory. VContainer
            // also resolves IReadOnlyList<T> as "every T registered here", and a CHILD scope building
            // that collection finds no ILevelSource of its own - so a factory registered in the root
            // was answered with an empty list in MenuScope and EditorScope. The symptom was precise
            // and misleading: the browser still listed levels (LevelsExplorer resolves in this scope
            // and got the real list) while its source filter row had nothing in it at all.
            //
            // The list is decided at boot from the spec and never changes afterwards, so an instance
            // costs nothing; the one source that needs the player's fetch timeout takes it from the
            // settings object this scope already holds.
            builder.RegisterInstance<IReadOnlyList<ILevelSource>>(
                BuildLevelSources(gameData.Settings.General, buildSpec));
            builder.Register<LevelsExplorer>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // App-wide for the browser's reason: it is ONE view with two hosts, in two assemblies
            // that cannot see each other, and both of them delete levels the same way. The cleanup
            // service is beside it because it answers the other half of the same fact - statistics
            // and backups outlive the level folder on purpose, so something has to sweep them.
            builder.Register<LevelDeleteService>(Lifetime.Singleton).AsSelf();
            builder.Register<LevelCacheCleanupService>(Lifetime.Singleton).AsSelf();

            // The pickers live here rather than in the editor's scope since Settings exports and
            // imports a whole profile; EditorScope resolves this same instance from its parent.
            builder.Register<FileSystemService>(Lifetime.Singleton).AsSelf();
            builder.Register<LocalSettingsService>(Lifetime.Singleton).AsSelf();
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

            // Beside it, and for the same reason: one panel means one element that describes the
            // whole screen, and both services mark that element. This one also writes Screen's own
            // rotation lock on a phone, which is why it is registered before ScopeManager - VContainer
            // disposes in reverse, so its Restore runs while ControlService and GameData are alive.
            builder.Register<OrientationService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // The third service marking that same element, and for the third form of the same
            // reason: one panel means one tree, and which part of it owns focus navigation is a
            // question about the whole tree rather than about any screen in it.
            builder.Register<UINavigationService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

#if UNITY_EDITOR || BH_PROFILING
            // A fourth reader of that one tree, and the only one that is not shipped: it counts what
            // the panel holds, which is what explains UI Toolkit's own per-frame walk - a cost that
            // happens inside the engine and that no marker of ours can wrap. Registered behind the
            // gate rather than switched off by a flag, so a release build has no service at all.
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

            // Same shape and the same reason: SettingsApplier owns when it is applied and restored,
            // so this must not get an Initialize/Dispose of its own on top of that. It is the ONLY
            // writer of the URP asset's render scale - LevelPlayerSettings' per-device value and the
            // player's own compose inside it.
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

            // Registered before SettingsApplier, which pushes the language change into it, and as
            // ILocalizedText besides itself: the interface is what every screen assembly resolves,
            // since none of them reference UnityEngine.Localization and none of them should. The
            // binder is app-wide for the same reason the service is - it holds its elements weakly
            // and prunes them, so a screen swap needs no teardown of its own.
            builder.Register<LocalizationTextService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<LocalizedBinder>(Lifetime.Singleton).AsSelf();

            builder.Register<SettingsApplier>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // F11, and it is registered HERE rather than in a screen for the reason KeybindingsService
            // itself is: the window is what it acts on, and the window outlives every screen swap. It
            // needs its own Initialize/Dispose (unlike the three appliers above) because what it owns
            // is a SUBSCRIPTION rather than a moment - and it subscribes to nothing at all on a
            // platform with no window to toggle.
            builder.Register<FullscreenToggleService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Plain singleton, no interfaces, same call as AntiAliasingApplier above: it owns no
            // lifecycle, it answers a question. App-wide rather than per screen because the answer
            // does not change with the screen and the missing-key warnings it dedupes should be one
            // per key per session, not one per key per screen swap. The per-screen half of the hint
            // system (the two surfaces and HintRouter) is registered in RootChildLifetimeScope.
            builder.Register<HintService>(Lifetime.Singleton).AsSelf();

            builder.Register<RootEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }

        // EVERY SCREEN'S UI THAT IS NOT ANY ONE SCREEN'S. All of this used to be registered three times
        // over - once per screen scope - against three copies of the same markup in `MenuRoot.uxml`,
        // `GameRoot.uxml` and `EditorRoot.uxml`. One panel means one copy, and one copy means the
        // Settings the pause menu opens is the very same object the main menu opens.
        //
        // The loading screen is the reason the arrangement is worth having at all: it is the one surface
        // that must be up WHILE a screen is being swapped, so it cannot belong to either screen.
        // WHERE LEVELS COME FROM, composed once at boot. The order is the order the browser
        // lists them in, and the writable one is first because it is the one a player is
        // looking for - their own work, above whatever a store handed them.
        //
        // A source the spec asks for but that cannot be resolved yet is SKIPPED WITH A WARNING
        // rather than dropped silently or thrown on: an unimplemented kind is a spec authored
        // ahead of the code, which is a legitimate state to be in during development, and a
        // build that refused to boot over it would be worse than one that lists fewer levels.
        private static List<ILevelSource> BuildLevelSources(GeneralSettings generalSettings, BuildSpec spec)
        {
            var sources = new List<ILevelSource> { LevelsExplorer.CreateLocalSource() };

            // AFTER the local one, and the order is the browser's: a player is looking for their own
            // work first, and what the game handed them second. It is registered unconditionally -
            // a build that ships no levels has no index.json, which the source reads as an empty
            // catalogue rather than as a fault, and the browser hides the chips at one source.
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

        // EVERY FAILURE HERE IS A WARNING AND A SKIPPED SOURCE, never a throw. This runs inside
        // Configure, so anything that escapes takes the whole container with it - and none of the
        // reasons a store folder cannot be found is the game's fault or the player's problem: the
        // client is not running, nothing is subscribed, the build was made without an app id. The
        // browser simply lists one source fewer, and hides its filter chips at one source.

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

                // Null means this build ships no Steam assembly at all - the ONLY thing decided here.
                // Whether Steam is running, whether the player is online and whether they have
                // subscribed to anything are all the source's own business, answered when a browser
                // asks it rather than while the container is being built.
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

        // THE PLAYER'S OWN FOLDER FIRST, THEN THE WORKSHOP - and the workshop only when the spec already
        // asks for it as a LEVEL source. One Workshop item kind carries both, so a build that reads
        // levels from the Workshop reads collections from it too, under the same app id; a spec entry
        // of its own would be a second switch for one fact.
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

            // The second half of "explicit permission" on Android: `StorageConsentView`
            // explains the ask before the system picker opens, this gives the answer back.
            // Both are app-wide for `ContextMenuView`'s reason - the editor is not the only
            // screen that can reach a picker, and Settings is shared by all three.
            builder.RegisterViewUnmanaged<StorageAccessView>(root, "storage-access-panel");

            builder.RegisterView<SettingsView>(root, "settings-screen");

            // Beside Settings for the same reason Settings is here: the menu opens it, and so does
            // the first launch before any screen of its own exists.
            builder.RegisterView<QuickSetupView>(root, "quick-setup-view");
            builder.RegisterView<ErrorView>(root, "error-screen");

            // A diagnostics readout, a loading indicator and a help affordance missing from the one
            // screen being diagnosed, loaded or learned is the worst place for them to be missing - so
            // they live in the panel every screen is drawn into rather than in any screen.
            //
            // HintRouter is what makes a `?` work anywhere without any view opting in: it listens on the
            // panel root, which every screen and every modal is a descendant of.
            builder.RegisterViewUnmanaged<StatsOverlayView>(root, "stats-overlay");
            builder.RegisterViewUnmanaged<LoadingScreenView>(root, "loading-screen");
            builder.RegisterViewUnmanaged<SaveIndicatorView>(root, "save-indicator");

            // BOTH MOVED UP FROM THE EDITOR, and the level browser is why: it is one view hosted by
            // two screens, and the editor's copy of it lives in EditorSettingsScreen.uxml, which is
            // drawn OVER the EditorScreen.uxml these two used to be declared in - so a menu or a
            // confirmation opened from a level card rendered underneath the panel that asked for it.
            // Registered here they are also reachable from the menu, which cannot see Services.GameEditor
            // at all. Both implement IInitializable rather than being adopted by a ViewParent; nothing
            // may AddChild them as well (see ContextMenuView's own header).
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
            builder.RegisterViewUnmanaged<StorageConsentView>(root, "storage-consent-view");
            builder.RegisterViewUnmanaged<TutorialOfferView>(root, "tutorial-offer-view");

            // One update window for the whole game - see UpdateRequiredView's header.
            builder.RegisterViewUnmanaged<UpdateRequiredView>(root, "update-required-view");
            builder.RegisterViewUnmanaged<HintWindowView>(root, "hint-window-view");
            builder.RegisterViewUnmanaged<HintTooltipView>(root, "hint-tooltip-view");
            builder.Register<HintRouter>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // The same arrangement once more, for the `tooltip` every control already carries and
            // UI Toolkit draws nowhere in a player build (TooltipView's own header). One router on
            // the panel root covers every screen, every modal and every pooled row at once, and the
            // registry is what lets a tooltip end in the shortcut that runs the same thing - filled
            // by whichever screen owns those controls, empty everywhere else.
            builder.Register<TooltipShortcutRegistry>(Lifetime.Singleton).AsSelf();
            builder.RegisterViewUnmanaged<TooltipView>(root, "tooltip-view");
            builder.Register<TooltipRouter>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // THE SAME TRICK AS HintRouter, FOR SOUND: one registration on the panel root, and every
            // button in the game is audible without a single view opting in. AppAudioService is what
            // it plays through - the editor's audio-preview pool promoted to the root, so the one
            // thing in the project that owned an AudioSource outside a level now owns every
            // non-level sound. It has to be here rather than in a screen: a pool owned by a screen
            // dies with it, cutting off the sound of leaving that screen.
            builder.Register<AppAudioService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<UiSoundRouter>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // The phone's text and number input, app-wide for HintRouter's reason: one
            // registration on the panel root reaches every field on every screen, the ones
            // declared in .uxml and the ones built at runtime alike. On desktop it does
            // nothing - it ignores the mouse pointer, so FieldMouseDragger keeps every drag.
            builder.RegisterViewUnmanaged<FieldInputWindowView>(root, "field-input-view");
            builder.Register<PointerScrubService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            builder.Register<RootViewsService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }
    }
}