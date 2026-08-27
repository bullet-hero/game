using BH.Services.Root.Services;
using BH.Services.Shared.Keybindings;
using SimpleUITK;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace BH.Services.Root.Utils
{
    // A SCREEN NO LONGER OWNS A PANEL, and that is what closed the black frame between two screens.
    // Each screen used to build its own `PanelRenderer`, which meant `ScopeManager.Load` destroyed the
    // outgoing screen's panel and waited one or more frames for the incoming one's - and for those
    // frames there was no panel for the loading screen to draw into either, whatever the loading
    // service said. One app-wide panel lives on `RootScope` now; a screen is a SUBTREE inside it
    // (`ViewLayer`), added on load and removed on unload, so the panel never goes away.
    //
    // Which also removes the wait: `VisualTreeAsset.Instantiate` is synchronous, so this scope builds
    // in its own `Awake` again rather than yielding until a reload callback fires. The one thing that
    // still has to wait for a tree is `RootScope` itself, and it waits once per session.
    //
    // `autoRun` stays off and `Build()` is called explicitly: the prefabs already carry it off from
    // when the wait lived here, and an explicit build is the ordering this needs anyway - the layer
    // has to exist before `Configure` resolves a single view against it.

    public abstract class RootChildLifetimeScope : LifetimeScope
    {
        [SerializeField] private VisualTreeAsset _rootAsset;

        /// <summary> Which shortcuts this screen answers to, pushed into the app-wide
        /// <see cref="KeybindingsService"/> for as long as the screen is loaded. </summary>
        [SerializeField] private ShortcutContext _shortcutContext;

        private ViewLayer _layer;

        protected override void Awake()
        {
            autoRun = false;
            base.Awake();

            Build();
        }

        private void Reset()
        {
            autoRun = false;
        }

        protected override void Configure(IContainerBuilder builder)
        {
            base.Configure(builder);

            // The panel and the manager belong to the root container - this scope is a guest in both.
            var parent = Parent.Container;
            var panel = parent.Resolve<ScreenPanel>();
            var manager = parent.Resolve<ViewManager>();

            var host = panel.Root.Q(ScreenPanel.ScreenHostName);

            // Bleed, because the safe-area walk stops at the first element it insets: a layer that
            // took the inset itself would move every screen inside it a second time.
            _layer = new ViewLayer(manager, host, _rootAsset, name, SafeAreaService.BleedClass);

            builder.RegisterInstance(_layer).AsSelf();

            builder.Register<RootChildService>(Lifetime.Singleton)
                .WithParameter(_shortcutContext)
                .AsImplementedInterfaces().AsSelf();

            ConfigureChild(builder, _layer);
        }

        protected abstract void ConfigureChild(IContainerBuilder builder, ViewLayer layer);
    }
}