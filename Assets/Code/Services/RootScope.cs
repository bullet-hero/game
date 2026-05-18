using Core.Services;
using Services.Root;
using VContainer;
using VContainer.Unity;

namespace Services
{
    public class RootScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<FileLoaderService>(Lifetime.Singleton).AsSelf();
            builder.Register<Core.GameData>(Lifetime.Singleton).AsSelf();
            
            builder.Register<RootEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }
    }
}