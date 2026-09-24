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

        // A VIRTUAL PROPERTY RATHER THAN A [SerializeField], unlike the shortcut context above, and
        // the difference is that there is exactly one correct value per scope CLASS - the editor is
        // the editor. A serialized field would be a way to get that wrong: an unset enum is 0, so
        // whichever member sits there would be applied silently to whichever prefab someone forgot,
        // and it would make this an asset edit on three prefabs that buys nothing. Overridden, it is
        // compile-checked and greppable, and the value is still STATE pushed at load and reset at
        // unload rather than a constant anything reads directly.

        /// <summary> Whose orientation preference decides while this screen is loaded. </summary>
        protected virtual OrientationContext OrientationContext => OrientationContext.Shell;

        // The third thing pushed this way, and a virtual property for the same reason as the one
        // above it: there is one correct value per scope CLASS. Two members rather than that
        // enum's three, because a running level's HUD is the shell's interface drawn over a level
        // and answers exactly as the menu does - see UiSoundScale's own header.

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