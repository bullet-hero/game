using BH.Core;
using BH.Player;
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
        [SerializeField] private InframeCameraBordersService.Settings _settings = new();
        [SerializeField] private PlayData _playData;
        // [SerializeField] private AvatarData _avatarData;
        [SerializeField] private LevelFrameStateSettings _stateSettings;
        
        protected override void ConfigureChild(IContainerBuilder builder, UIDocument document)
        {
            builder.RegisterInstance(_settings).AsSelf();
            builder.RegisterInstance(_stateSettings).AsSelf();

            var gameData = Parent.Container.Resolve<GameData>();
            builder.Register<LevelStateBuilder>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<LevelPlayer>(Lifetime.Singleton)
                .WithParameter(gameData.Settings).AsSelf().AsImplementedInterfaces();
            
            builder.Register<IInframeService, InframeCameraBordersService>(Lifetime.Singleton).AsSelf();

            // builder.Register<AvatarController>(Lifetime.Singleton)
                // .WithParameter(_avatarData).AsSelf().AsImplementedInterfaces();
            builder.Register<PlayerController>(Lifetime.Singleton)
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