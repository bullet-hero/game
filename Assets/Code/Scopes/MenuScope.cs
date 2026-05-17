using Core;
using Core.Services;
using UI.Managers;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace Scopes
{
    public class MenuScope : LifetimeScope
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private UIDocument _document;
        
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance(_camera).AsSelf();
            builder.RegisterInstance(_document).AsSelf();
            
            builder.Register<MenuManager>(Lifetime.Singleton).AsSelf();
            builder.Register<MenuEntryPoint>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }
    }
}