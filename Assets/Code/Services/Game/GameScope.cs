using BH.Services.Game.Inframes;
using BH.Services.Game.Models;
using BH.Services.Game.Views;
using BH.Services.Root.Utils;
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
        [SerializeField] private GameSettings _gameSettings;
        [SerializeField] private AvatarSettings _avatarSettings;
        
        protected override void ConfigureChild(IContainerBuilder builder, UIDocument document)
        {
            builder.RegisterInstance(_gameSettings).AsSelf();
            builder.RegisterInstance(_avatarSettings).AsSelf();
            
            builder.Register<LevelInframeCameraBordersService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<InframeAvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            builder.Register<KeybindingsService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<GameCameraService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameCycleService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            builder.Register<AvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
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