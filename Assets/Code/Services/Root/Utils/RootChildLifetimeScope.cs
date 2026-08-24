using System;
using BH.Services.Root.Services;
using BH.Services.Root.ViewsUnmanaged;
using BH.Services.Shared.Utils;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;
using VContainer.Unity;

namespace BH.Services.Root.Utils
{
    // A screen's container is built ONE FRAME LATE, and that is a property of `PanelRenderer` rather
    // than a choice. `UIDocument` (deprecated in Unity 6.5) built and attached its tree inside its own
    // `OnEnable`, so the root was there the moment the component existed and `Configure` could register
    // every view against it in the same call. `PanelRenderer` does not:
    //
    // - `visualTreeAsset`'s setter only stores the asset and marks the component dirty;
    // - the tree itself is built by `InitRootVisualElement`, from the panel-settings setter and Awake;
    // - the reload callbacks - the ONLY public way to the root, since `rootVisualElement` is internal -
    //   are invoked from `AddRootVisualElementToTree`, which runs when UI Toolkit processes that dirty
    //   flag in its own update, not while we are still inside `Awake`.
    //
    // So the scope stops auto-running, waits for the root, and builds itself. `ScopeManager` and every
    // caller of it are unchanged: `Load` still returns immediately, the screen simply appears a frame
    // later. Anything that needs the screen's services must resolve them from the container, which does
    // not exist until this build completes - it must never assume `Load` finished the job.

    public abstract class RootChildLifetimeScope : LifetimeScope
    {
        // A budget, not a timeout in seconds: the wait is per-frame, and a screen that has not loaded
        // its tree in this many frames is broken rather than slow. Failing loudly here is the difference
        // between one error line and a screen that is silently never built.
        private const int PanelReadyFrameBudget = 600;

        [SerializeField] private VisualTreeAsset _rootAsset;
        [SerializeField] private PanelSettings _panelSettings;

        private ScreenPanel _panel;

        protected override void Awake()
        {
            autoRun = false;
            base.Awake();

            BuildWhenPanelReady().Forget();
        }

        private void Reset()
        {
            autoRun = false;
        }

        protected override void Configure(IContainerBuilder builder)
        {
            base.Configure(builder);

            builder.RegisterInstance(_panel).AsSelf();

            builder.Register<RootChildService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            // Registered here rather than per screen on purpose: a diagnostics readout missing from
            // the one screen being diagnosed is worse than not having it. The cost is that every
            // screen's root asset MUST carry a "stats-overlay" element - RegisterViewUnmanaged throws
            // if it doesn't, which is the loud failure this deserves.
            builder.RegisterViewUnmanaged<StatsOverlayView>(_panel.Root, "stats-overlay");

            // Same call as the overlay above, and for a sharper reason: this one covers a SCREEN SWAP,
            // so it has to exist on the screen being left and on the screen being entered alike. A
            // screen missing it is a screen that goes blank for the whole of a level load - so every
            // root asset MUST carry a "loading-screen" element, and the throw is what says so.
            builder.RegisterViewUnmanaged<LoadingScreenView>(_panel.Root, "loading-screen");

            // The hint surfaces follow StatsOverlayView's reasoning exactly, and pay the same price:
            // a help affordance missing from the one screen someone is trying to learn is the worst
            // place for it to be missing, so both are registered once here and every screen root
            // asset MUST carry "hint-window-view" and "hint-tooltip-view".
            //
            // HintRouter is what makes a `?` work anywhere on the screen without any view opting in
            // - it listens on the panel root, which every screen and every modal is a sibling under.
            builder.RegisterViewUnmanaged<HintWindowView>(_panel.Root, "hint-window-view");
            builder.RegisterViewUnmanaged<HintTooltipView>(_panel.Root, "hint-tooltip-view");
            builder.Register<HintRouter>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();

            ConfigureChild(builder, _panel);
        }

        protected abstract void ConfigureChild(IContainerBuilder builder, ScreenPanel panel);

        private async UniTaskVoid BuildWhenPanelReady()
        {
            _panel = CreatePanel();

            try
            {
                for (var frame = 0; _panel.Root == null; frame++)
                {
                    if (frame > PanelReadyFrameBudget)
                    {
                        BHLogger.LogError($"'{name}' never received its visual tree, so this screen was " +
                                          "never built. Check that the scope's root asset and panel settings are both " +
                                          "assigned.", this, nameof(RootChildLifetimeScope));
                        return;
                    }

                    await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate, destroyCancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }

            Build();

            // Only now is a further reload a problem worth reporting - see ScreenPanel.
            _panel.MarkBuilt();
        }

        // The GameObject is parented to the scope so that a screen unloaded before its container was
        // ever built takes the panel with it - `RootChildService`, which is what normally destroys it,
        // only exists once the build has happened.
        private ScreenPanel CreatePanel()
        {
            var go = new GameObject(nameof(PanelRenderer));

            var renderer = go.AddComponent<PanelRenderer>();

            // Asset first, settings second, and the order is not cosmetic: the asset's setter only marks
            // the component dirty, while the panel-settings setter is what builds the tree - so assigning
            // them the other way round builds an empty tree first and rebuilds it on the next update.
            renderer.visualTreeAsset = _rootAsset;
            renderer.panelSettings = _panelSettings;

            return new ScreenPanel(renderer);
        }
    }
}