using System.Collections.Generic;
using NUnit.Framework;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // ONE MANAGER, SEVERAL LIFETIMES is what these pin. The app owns one UI Toolkit panel and one
    // `ViewManager`; a screen is a subtree added into that panel and removed again, so unloading a
    // screen may take down that screen's views and nothing else. Before that, unloading a screen
    // meant `ViewManager.Clear()`, which was correct only because there was nothing else in the
    // registry - the moment Settings and the loading screen moved to the root container, the same
    // call would have taken them with it.
    //
    // The other half is teardown ORDER: a view releases what it claimed by touching its own
    // elements, so the views have to be unregistered while their subtree is still parented.
    //
    // The registry is keyed by TYPE, which is why every probe below is its own class rather than
    // three instances of one.
    [TestFixture]
    public class ViewLayerTests
    {
        private abstract class ProbeView : View
        {
            public int HideCount { get; private set; }
            public int DisposeCount { get; private set; }

            /// <summary> Whether the element was still in a hierarchy the last time this view was
            /// asked to tear itself down. </summary>
            public bool WasParentedOnTeardown { get; private set; }

            protected ProbeView(VisualElement root, ManagedMode mode) : base(root, mode)
            {
            }

            protected override void HideImpl()
            {
                base.HideImpl();
                HideCount++;
                WasParentedOnTeardown = Root.parent != null;
            }

            protected override void DisposeImpl()
            {
                base.DisposeImpl();
                DisposeCount++;
                WasParentedOnTeardown = Root.parent != null;
            }

            /// <summary> Drops what setting the test up cost, so a count asserted afterwards is the
            /// teardown's alone - registering a view hides it (`HideViewOnRegistry`), and a fresh
            /// VisualElement starts visible, so that first hide is real and would be counted. </summary>
            public void ForgetCounts()
            {
                HideCount = 0;
                DisposeCount = 0;
            }
        }

        private sealed class RootProbeView : ProbeView
        {
            public RootProbeView() : base(new VisualElement(), ManagedMode.Window)
            {
            }
        }

        private sealed class ScreenProbeView : ProbeView
        {
            public ScreenProbeView() : base(new VisualElement(), ManagedMode.Window)
            {
            }
        }

        private sealed class OverlayProbeView : ProbeView
        {
            public OverlayProbeView() : base(new VisualElement(), ManagedMode.Window)
            {
            }
        }

        private static ViewManager Manager() => new(new ViewManagerConfig());

        private static VisualElement Host() => new() { name = "screen-host" };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ClearOwner_TakesItsOwnViewsAndLeavesEveryOtherOne()
        {
            var manager = Manager();

            var rootView = new RootProbeView();
            manager.RegisterView(rootView);

            var layer = new ViewLayer(manager, Host(), new VisualElement());
            var screenView = new ScreenProbeView();
            layer.Register(new List<View> { screenView });

            Assert.AreEqual(2, manager.RegistryCount);

            layer.Dispose();

            Assert.AreEqual(1, manager.RegistryCount, "the root view must survive a screen unload");
            Assert.AreEqual(1, screenView.DisposeCount);
            Assert.AreEqual(0, rootView.DisposeCount);
            Assert.IsNull(screenView.Manager);
            Assert.IsNull(screenView.Owner);
            Assert.AreSame(manager, rootView.Manager);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Dispose_UnregistersBeforeTheSubtreeLeavesTheTree()
        {
            var manager = Manager();
            var host = Host();

            var layerRoot = new VisualElement();
            var layer = new ViewLayer(manager, host, layerRoot);

            var view = new ScreenProbeView();
            layerRoot.Add(view.Root);
            layer.Register(new List<View> { view });

            manager.Show<ScreenProbeView>();
            Assert.IsTrue(view.IsVisible);

            view.ForgetCounts();

            layer.Dispose();

            Assert.IsTrue(view.WasParentedOnTeardown,
                "a view must be torn down while its element is still under the panel");
            Assert.IsNull(layerRoot.parent, "the layer's subtree must leave the host");
            Assert.AreEqual(1, view.HideCount);
            Assert.AreEqual(1, view.DisposeCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Register_SkipsViewsSomebodyElseAlreadyOwns()
        {
            var manager = Manager();

            // What a nested DI container hands a screen: its own views plus every view the parent
            // container registered before it.
            var rootView = new RootProbeView();
            manager.RegisterView(rootView);

            var layer = new ViewLayer(manager, Host(), new VisualElement());
            var screenView = new ScreenProbeView();

            Assert.DoesNotThrow(() => layer.Register(new List<View> { rootView, screenView }));

            Assert.IsNull(rootView.Owner, "an already-registered view keeps its original owner");
            Assert.AreSame(layer, screenView.Owner);
            Assert.AreEqual(2, manager.RegistryCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ClearOwner_LeavesTheStackUsableForWhatRemains()
        {
            var manager = Manager();

            var rootView = new RootProbeView();
            manager.RegisterView(rootView);
            manager.Show<RootProbeView>();

            var layer = new ViewLayer(manager, Host(), new VisualElement());
            var overlay = new OverlayProbeView();
            layer.Register(new List<View> { overlay });
            manager.Show<OverlayProbeView>();

            // A Window hides everything under it, so the root view is down while the overlay is up.
            Assert.IsFalse(rootView.IsVisible);

            layer.Dispose();

            Assert.AreEqual(1, manager.StackCount);
            Assert.IsTrue(rootView.IsVisible, "the view under the unloaded screen must come back up");
        }
    }
}