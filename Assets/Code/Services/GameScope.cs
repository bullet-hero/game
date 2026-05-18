using BH.Player;
using Core;
using Core.Services;
using Services.Game;
using Services.Utils;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace Services
{
    public class GameScope : LifetimeStartScope
    {
        [SerializeField] private LevelPlayerData _playerData;
        [SerializeField] private Camera _camera;
        [SerializeField] private UIDocument _document;
        
        [SerializeField] private LevelStateSettings _stateSettings;
        [SerializeField] private LevelFrameStateSettings _frameStateSettings;
        [SerializeField] private LevelPlayerSettings _playerSettings;
        
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance(_playerData).AsSelf();
            builder.RegisterInstance(_camera).AsSelf();
            
            builder.RegisterInstance(_stateSettings).AsSelf();
            builder.RegisterInstance(_frameStateSettings).AsSelf();
            builder.RegisterInstance(_playerSettings).AsSelf();
            
            builder.Register<PrefabsResolver>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<ResourceManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<RegistryManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<FontCharacterCache>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<LevelStateBuilder>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<LevelPlayer>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            builder.Register<GameEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }
    }
}