using BH.Core;
using BH.Core.Services;
using BH.SDK.Serialization;
using BH.Services.Root.Services;
using BH.Services.Shared;
using SimpleUITK;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace BH.Services.Root
{
    public class RootScope : LifetimeScope
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private ScopeManagerSettings _scopeManagerSettings;
        [SerializeField] private ResourceSettings _resourceSettings;
        [SerializeField] private GameResources _gameResources;
        [SerializeField] private SerializationSettings _serializationSettings;
        [SerializeField] private ViewManagerConfig _viewManagerConfig;
        
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance(_camera);
            builder.RegisterInstance(_scopeManagerSettings);
            builder.RegisterInstance(_resourceSettings);
            builder.RegisterInstance(_gameResources);
            builder.RegisterInstance(_serializationSettings);
            builder.RegisterInstance(_viewManagerConfig);
            
            builder.Register<CompatibilityService>(Lifetime.Singleton).AsSelf();
            builder.Register<SerializationService>(Lifetime.Singleton).AsSelf();
            
            builder.Register<FileLoaderService>(Lifetime.Singleton).AsSelf();
            builder.Register<LevelLoaderService>(Lifetime.Singleton).AsSelf();
            builder.Register<LevelStateInframePool>(Lifetime.Singleton).AsSelf();
            builder.Register<PrefabsResolver>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<ResourceManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<RegistryManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<FontCharacterCache>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            builder.Register<ViewManager>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            
            builder.Register<GameData>(Lifetime.Singleton).AsSelf();
            builder.Register<StaticGameUpdater>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<ScopeManager>(Lifetime.Singleton).AsSelf();
            builder.Register<SettingsApplier>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<RootEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }
    }
}