using BH.Core;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.GamePlayer;
using BH.GamePlayer.Bots.Reflex;
using BH.SDK.Serialization;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Bots;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Build;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Progress;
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
        [SerializeField] private AvatarSettings _avatarSettings;
        [FormerlySerializedAs("_botSettings")]
        [SerializeField] private ReflexBotSettings _reflexBotSettings;
        [SerializeField] private BuildSpec _buildSpec;

        protected override void Configure(IContainerBuilder builder)
        {
            // Registered first and eagerly (IInitializable) so its exception hooks are wired
            // before anything else in this container gets a chance to initialize/start and throw.
            builder.Register<ErrorReportService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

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

            builder.Register<SerializationService>(Lifetime.Singleton).AsSelf();

            // Registered before everything that reports into them, and early enough that VContainer's
            // reverse-order disposal tears them down LAST - every screen and every level operation that
            // could still be holding a session is already gone by then. `ILoadingProgress` (the half
            // `Core` can see, since it cannot reference this layer) resolves off the same registration.
            builder.Register<LoadingScreenService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<BusyGateService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            builder.Register<FileLoaderService>(Lifetime.Singleton).AsSelf();
            builder.Register<LevelLoaderService>(Lifetime.Singleton).AsSelf();
            builder.Register<InframeObjectIdPool>(Lifetime.Singleton).AsSelf();
            builder.Register<InframeEffectIdPool>(Lifetime.Singleton).AsSelf();
            builder.Register<PrefabMaterializer>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<ResourceManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<RegistryManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameResourceMetaRegistry>(Lifetime.Singleton).AsSelf();
            builder.Register<LocalizationService>(Lifetime.Singleton).AsSelf();
            builder.Register<BuildSpecService>(Lifetime.Singleton).WithParameter(_buildSpec).AsSelf();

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

            builder.Register<LevelsCache>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelProtectionService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<LevelsExplorer>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<ThemeLibraryService>(Lifetime.Singleton).AsSelf();
            builder.Register<EffectLibraryService>(Lifetime.Singleton).AsSelf();
            builder.Register<ShapeLibraryService>(Lifetime.Singleton).AsSelf();
            builder.Register<PrefabLibraryService>(Lifetime.Singleton).AsSelf();

            builder.Register<ViewManager>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<UserLogger>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            builder.RegisterInstance(gameData).AsSelf();

            // Before ScopeManager on purpose: the first screen is created from its Boot(), and the panel
            // it builds must already have a target texture to render into (see OverlayUIPanelService).
            builder.Register<OverlayUIPanelService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Root-lifetime because it outlives every screen: each one registers its own panel root
            // with it on build and unregisters on unload (see RootChildService).
            builder.Register<SafeAreaService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            builder.Register<ScopeManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<CameraColorService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Plain singleton, no interfaces: SettingsApplier owns when it is applied and restored,
            // so this must not get an Initialize/Dispose of its own on top of that.
            builder.Register<AntiAliasingApplier>(Lifetime.Singleton).AsSelf();

            // Registered before SettingsApplier, which pushes the language change into it, and as
            // ILocalizedText besides itself: the interface is what every screen assembly resolves,
            // since none of them reference UnityEngine.Localization and none of them should. The
            // binder is app-wide for the same reason the service is - it holds its elements weakly
            // and prunes them, so a screen swap needs no teardown of its own.
            builder.Register<LocalizationTextService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<LocalizedBinder>(Lifetime.Singleton).AsSelf();

            builder.Register<SettingsApplier>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Plain singleton, no interfaces, same call as AntiAliasingApplier above: it owns no
            // lifecycle, it answers a question. App-wide rather than per screen because the answer
            // does not change with the screen and the missing-key warnings it dedupes should be one
            // per key per session, not one per key per screen swap. The per-screen half of the hint
            // system (the two surfaces and HintRouter) is registered in RootChildLifetimeScope.
            builder.Register<HintService>(Lifetime.Singleton).AsSelf();

            builder.Register<RootEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }
    }
}