using BH.Core.Models;
using BH.Services.Root.Services;
using BH.Services.Shared.Audio;
using BH.Services.Shared.Keybindings;
using SimpleUITK;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace BH.Services.Root.Utils
{
    // A screen owns no panel: it is a ViewLayer subtree of the one app-wide panel on RootScope, instantiated
    // synchronously in this Awake. autoRun stays off and Build() is explicit: the layer must exist before
    // Configure resolves a view against it (Docs/Architecture/COMPOSITION.md).

    public abstract class RootChildLifetimeScope : LifetimeScope
    {
        [SerializeField] private VisualTreeAsset _rootAsset;

        /// <summary> Which shortcuts this screen answers to, pushed into the app-wide
        /// <see cref="KeybindingsService"/> for as long as the screen is loaded. </summary>
        [SerializeField] private ShortcutContext _shortcutContext;

        // A virtual property, not a [SerializeField]: one correct value per scope CLASS, and an unset
        // serialized enum is 0, silently applied to any prefab someone forgot. Still state, pushed at load
        // and reset at unload.

        /// <summary> Whose orientation preference decides while this screen is loaded. </summary>
        protected virtual OrientationContext OrientationContext => OrientationContext.Shell;

        // Third value pushed this way, a virtual property for the same reason. Two members, not the enum's
        // three: a running level's HUD is the shell's interface and answers as the menu does.

        /// <summary> Which interface fader this screen's sounds are played at. </summary>
        protected virtual UiSoundScale UiSoundScale => UiSoundScale.Shell;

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
                .WithParameter(OrientationContext)
                .WithParameter(UiSoundScale)
                .AsImplementedInterfaces().AsSelf();

            // Only when asked for: an ordinary launch has no instance at all - see FrameStatsReporter.
            if (parent.Resolve<LaunchArgsService>().Args.FrameStats)
                builder.Register<FrameStatsReporter>(Lifetime.Singleton)
                    .WithParameter("screen", name)
                    .AsImplementedInterfaces();

            ConfigureChild(builder, _layer);
        }

        protected abstract void ConfigureChild(IContainerBuilder builder, ViewLayer layer);
    }
}