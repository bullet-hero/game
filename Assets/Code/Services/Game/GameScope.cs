using BH.Core;
using BH.GamePlayer;
using BH.Services.Game.Inframes;
using BH.Services.Game.Models;
using BH.Services.Game.Views;
using BH.Services.Root;
using BH.Services.Shared;
using BH.Services.Shared.Utils;
using BH.Services.Shared.Views;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace BH.Services.Game
{
    public class GameScope : RootChildLifetimeScope
    {
        [SerializeField] private PlayData _playData;
        [SerializeField] private GameSettings _gameSettings;
        [SerializeField] private AvatarSettings _avatarSettings;
        [SerializeField] private LevelFrameStateSettings _stateSettings;
        
        protected override void ConfigureChild(IContainerBuilder builder, UIDocument document)
        {
            builder.RegisterInstance(_gameSettings).AsSelf();
            builder.RegisterInstance(_avatarSettings).AsSelf();
            builder.RegisterInstance(_stateSettings).AsSelf();

            var gameData = Parent.Container.Resolve<GameData>();
            builder.Register<LevelStateBuilder>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<LevelPlayer>(Lifetime.Singleton)
                .WithParameter(gameData.Settings).AsSelf().AsImplementedInterfaces();
            
            builder.Register<InframeCameraBordersService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<InframeAvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            builder.Register<GameService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            builder.Register<AvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<PlayerService>(Lifetime.Singleton)
                .WithParameter(_playData).AsSelf().AsImplementedInterfaces();
            
            ConfigureUI(builder, document);
            
            builder.Register<GameEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }

        private static void ConfigureUI(IContainerBuilder builder, UIDocument document)
        {
            var root = document.rootVisualElement;
            builder.RegisterView<GameView>(root, "game-screen");
            builder.RegisterView<GamePauseView>(root, "game-pause-view");
            builder.RegisterView<GameResultView>(root, "game-result-screen");
            builder.RegisterView<SettingsView>(root, "settings-screen");
        }
    }
}