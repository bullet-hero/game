using BH.Services.Root.Services;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace BH.Services.Root.Utils
{
    public abstract class RootChildLifetimeScope : LifetimeScope
    {
        [SerializeField] private VisualTreeAsset _rootAsset;
        [SerializeField] private PanelSettings _panelSettings;
        
        protected override void Configure(IContainerBuilder builder)
        {
            base.Configure(builder);
            
            var document = Create(_rootAsset, "UIDocument");
            builder.RegisterInstance(document).AsSelf();
            
            builder.Register<RootChildService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            
            ConfigureChild(builder, document);
        }

        protected abstract void ConfigureChild(IContainerBuilder builder, UIDocument document);
        
        private UIDocument Create(VisualTreeAsset rootAsset, string documentName)
        {
            var go = new GameObject(documentName);
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = _panelSettings;
            document.visualTreeAsset = rootAsset;
            return document;
        }
    }
}