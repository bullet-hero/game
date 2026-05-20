using BHSDK.Serialization;
using Core;
using Core.Services;
using Services.Root;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Services
{
    public class RootScope : LifetimeScope
    {
        [SerializeField] private ResourceSettings _resourceSettings;
        [SerializeField] private GameResources _gameResources;
        [SerializeField] private SerializationSettings _serializationSettings;
        
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance(_resourceSettings);
            builder.RegisterInstance(_gameResources);
            builder.RegisterInstance(_serializationSettings);
            
            builder.Register<CompatibilityService>(Lifetime.Singleton).AsSelf();
            builder.Register<SerializationService>(Lifetime.Singleton).AsSelf();
            
            builder.Register<FileLoaderService>(Lifetime.Singleton).AsSelf();
            builder.Register<PrefabsResolver>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<ResourceManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<RegistryManager>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<FontCharacterCache>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            builder.Register<GameData>(Lifetime.Singleton).AsSelf();
            builder.Register<RootEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }
    }
}