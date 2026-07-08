using System;
using SimpleUITK;
using UnityEngine.UIElements;
using VContainer;

namespace BH.Services.Shared.Utils
{
    public static class ScopeExtensions
    {
        public static void RegisterView<TView>(this IContainerBuilder builder,
            VisualElement root, string name) where TView : View
        {
            var element = root.Q(name);
            if (element == null) throw new ArgumentNullException(name);
            
            builder.Register<View, TView>(Lifetime.Singleton)
                .WithParameter(element).AsSelf().AsImplementedInterfaces();
        }
        public static void RegisterViewUnmanaged<TView>(this IContainerBuilder builder,
            VisualElement root, string name) where TView : View
        {
            var element = root.Q(name);
            if (element == null) throw new ArgumentNullException(name);
            
            builder.Register<TView>(Lifetime.Singleton)
                .WithParameter(element).AsSelf().AsImplementedInterfaces();
        }
    }
}