using Core;
using Core.Services;
using VContainer;
using VContainer.Unity;

namespace Content.Scopes
{
    public class RootScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<FileLoaderService>(Lifetime.Singleton).AsSelf();
            builder.Register<Game>(Lifetime.Singleton).AsSelf();
            
            builder.Register<RootEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }
    }
}