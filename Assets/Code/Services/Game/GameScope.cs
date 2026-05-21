using BH.Player;
using BH.Services.Root;
using Core;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace BH.Services.Game
{
    public class GameScope : RootChildLifetimeScope
    {
        [SerializeField] private LevelPlayerData _playerData;
        
        [SerializeField] private LevelFrameStateSettings _frameStateSettings;
        [SerializeField] private LevelPlayerSettings _playerSettings;
        
        protected override void ConfigureChild(IContainerBuilder builder, UIDocument document)
        {
            builder.RegisterInstance(_playerData);
            
            builder.RegisterInstance(_frameStateSettings).AsSelf();
            builder.RegisterInstance(_playerSettings).AsSelf();
            
            builder.Register<LevelStateBuilder>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<LevelPlayer>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            builder.Register<GameEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }
    }
}