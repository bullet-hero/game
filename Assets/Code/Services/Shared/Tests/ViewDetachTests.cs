using NUnit.Framework;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // WHAT THESE PIN IS THAT HIDING A VIEW CAN TAKE ITS SUBTREE OUT OF THE PANEL AND STILL BEHAVE
    // LIKE HIDING. `display: none` leaves a subtree in the panel, and UI Toolkit's per-frame walk
    // visits every element in it - measured on the editor screen as 18 211 of 18 318 elements and
    // 4.6 ms of main thread (Docs/Plans/UI_PANEL_COST_PLAN.md). Detaching removes that cost and breaks
    // three things if done naively; the first of them is what most of this fixture is about.
    //
    // THE REGRESSION WORTH NAMING: `IsVisible` used to be read back off `Root.style.display`, which
    // a detached element keeps at `Flex`. `ViewManager.ShowForce` opens with
    // `if (view.IsVisible) return;`, so a detached view answered "already visible" and could never
    // be shown again - a window that opens once and then never opens, with nothing logged.
    [TestFixture]
    public class ViewDetachTests
    {
        private class PlainProbeView : View
        {
            public int ShowCount { get; private set; }
            public int HideCount { get; private set; }

            /// <summary> Whether the subtree was still parented when this view was last torn down -
            /// the teardown contract `ViewLayer` states. </summary>
            public bool WasParentedOnDispose { get; private set; }

            public PlainProbeView(VisualElement root) : base(root, ManagedMode.Window)
            {
            }

            protected override void ShowImpl()
            {
                base.ShowImpl();
                ShowCount++;
            }

            protected override void HideImpl()
            {
                base.HideImpl();
                HideCount++;
            }

            protected override void DisposeImpl()
            {
                base.DisposeImpl();
                WasParentedOnDispose = Root.hierarchy.parent != null;
            }
        }

        private sealed class DetachingProbeView : PlainProbeView
        {
            public DetachingProbeView(VisualElement root) : base(root)
            {
            }

            protected override bool DetachWhenHidden => true;
        }

        /// <summary> A base screen: detaches when hidden and claims the back of the stack. </summary>
        private sealed class ScreenProbeView : PlainProbeView
        {
            public ScreenProbeView(VisualElement root) : base(root)
            {
            }

            protected override bool DetachWhenHidden => true;
            protected override ViewStackOrder StackOrderOnShow => ViewStackOrder.Back;
        }

        /// <summary> A modal declared beside the screens: detaches when hidden and claims the
        /// front. </summary>
        private sealed class ModalProbeView : PlainProbeView
        {
            public ModalProbeView(VisualElement root) : base(root)
            {
            }

            protected override bool DetachWhenHidden => true;
            protected override ViewStackOrder StackOrderOnShow => ViewStackOrder.Front;
        }

        private static VisualElement Host(params VisualElement[] children)
        {
            var host = new VisualElement { name = "host" };
            foreach (var child in children) host.Add(child);
            return host;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Hide_WithDetachWhenHidden_TakesTheSubtreeOutOfTheTree()
        {
            var element = new VisualElement();
            var host = Host(element);
            var view = new DetachingProbeView(element);
            view.Initialize();

            view.Hide();

            Assert.IsNull(element.hierarchy.parent, "the subtree is still in the tree");
            Assert.AreEqual(0, host.hierarchy.childCount);
            Assert.IsTrue(view.IsDetached);
            Assert.IsFalse(view.IsVisible);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Hide_WithoutDetachWhenHidden_LeavesTheSubtreeWhereItWas()
        {
            var element = new VisualElement();
            var host = Host(element);
            var view = new PlainProbeView(element);
            view.Initialize();

            view.Hide();

            Assert.AreSame(host, element.hierarchy.parent, "the default must not detach anything");
            Assert.IsFalse(view.IsDetached);
            Assert.IsFalse(view.IsVisible);
            Assert.AreEqual(DisplayStyle.None, element.style.display.value);
        }

        // The regression the fixture header describes: this is the assertion that fails if IsVisible
        // ever goes back to being derived from the style.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Show_AfterDetach_PutsItBackAndRunsShowImpl()
        {
            var element = new VisualElement();
            var host = Host(element);
            var view = new DetachingProbeView(element);
            view.Initialize();

            view.Hide();
            view.Show();

            Assert.AreSame(host, element.hierarchy.parent, "the subtree never came back");
            Assert.IsFalse(view.IsDetached);
            Assert.IsTrue(view.IsVisible);
            Assert.AreEqual(1, view.ShowCount, "ShowImpl did not run on the way back");
            Assert.AreEqual(DisplayStyle.Flex, element.style.display.value);
        }

        // Sibling order is load-bearing - ScreenPanel's hosts are ordered so a screen cannot rise
        // above the loading indicator or the error window.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Show_AfterDetach_RestoresTheOriginalSiblingIndex()
        {
            var before = new VisualElement { name = "before" };
            var element = new VisualElement { name = "middle" };
            var after = new VisualElement { name = "after" };
            var host = Host(before, element, after);

            var view = new DetachingProbeView(element);
            view.Initialize();

            view.Hide();
            view.Show();

            Assert.AreEqual(3, host.hierarchy.childCount);
            Assert.AreEqual(1, host.hierarchy.IndexOf(element), "it came back in the wrong place");
        }

        // Siblings can come and go while a window is closed, so the recorded index can be past the
        // end by the time it is used - landing at the end is correct, throwing is not.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Show_AfterSiblingsWereRemoved_LandsAtTheEndInsteadOfThrowing()
        {
            var before = new VisualElement();
            var element = new VisualElement();
            var host = Host(before, element);

            var view = new DetachingProbeView(element);
            view.Initialize();

            view.Hide();
            before.RemoveFromHierarchy();

            Assert.DoesNotThrow(() => view.Show());
            Assert.AreSame(host, element.hierarchy.parent);
            Assert.AreEqual(0, host.hierarchy.IndexOf(element));
        }

        // A view authored hidden in UXML never receives a Hide to detach on: ViewManager's
        // HideViewOnRegistry pass declines the moment it reads IsVisible as false. Initialize is the
        // only detach it will ever get.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Initialize_OnAViewAuthoredHidden_DetachesItRightAway()
        {
            var element = new VisualElement();
            element.style.display = DisplayStyle.None;
            var host = Host(element);

            var view = new DetachingProbeView(element);

            Assert.IsFalse(view.IsVisible, "a hidden element must not start out visible");

            view.Initialize();

            Assert.IsNull(element.hierarchy.parent);
            Assert.AreEqual(0, host.hierarchy.childCount);
            Assert.IsTrue(view.IsDetached);
        }

        // ViewLayer's header: "the views are unregistered while their elements are still in the
        // tree... detaching first hands every one of them a subtree that is no longer parented to a
        // panel". A detached window is exactly that case, so Dispose has to reattach first.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Dispose_WhileDetached_ReattachesBeforeDisposeImplRuns()
        {
            var element = new VisualElement();
            Host(element);
            var view = new DetachingProbeView(element);
            view.Initialize();

            view.Hide();
            Assert.IsTrue(view.IsDetached, "precondition: the view is out of the tree");

            view.Dispose();

            Assert.IsTrue(view.WasParentedOnDispose, "DisposeImpl ran against an unparented subtree");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void HideThenShow_Repeatedly_StaysInTheSamePlace()
        {
            var element = new VisualElement();
            var host = Host(new VisualElement(), element, new VisualElement());
            var view = new DetachingProbeView(element);
            view.Initialize();

            for (var i = 0; i < 5; i++)
            {
                view.Hide();
                view.Show();
            }

            Assert.AreEqual(3, host.hierarchy.childCount);
            Assert.AreEqual(1, host.hierarchy.IndexOf(element));
            Assert.AreEqual(5, view.ShowCount);
            Assert.AreEqual(5, view.HideCount);
        }

        // Managed views go through ViewManager, which reads IsVisible to decide whether a show or a
        // hide is needed at all - the path the old style-derived property broke.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ManagedView_ShowAfterHide_ComesBack()
        {
            var manager = new ViewManager(new ViewManagerConfig());

            var element = new VisualElement();
            var host = Host(element);

            var view = new DetachingProbeView(element);
            manager.RegisterView(view);

            manager.Show<DetachingProbeView>();
            Assert.AreSame(host, element.hierarchy.parent, "the managed show did not reattach");
            Assert.IsTrue(view.IsVisible);

            manager.Hide<DetachingProbeView>();
            Assert.IsNull(element.hierarchy.parent, "the managed hide did not detach");

            manager.Show<DetachingProbeView>();
            Assert.AreSame(host, element.hierarchy.parent, "the second managed show was a no-op");
            Assert.IsTrue(view.IsVisible);
        }

        // THE FAILURE ViewStackOrder EXISTS FOR, reproduced on two plain detaching views: the modal
        // is declared AFTER the screen and still comes back underneath it. Nothing here is unusual -
        // the modal merely happened to detach while the screen was out, so the index it remembered
        // was the screen's own, and Attach trusts it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Attach_WithAStaleIndex_PutsALaterSiblingUnderAnEarlierOne()
        {
            var screen = new VisualElement { name = "screen" };
            var modal = new VisualElement { name = "modal" };
            var host = Host(screen, modal);

            var screenView = new DetachingProbeView(screen);
            var modalView = new DetachingProbeView(modal);
            screenView.Initialize();
            modalView.Initialize();

            screenView.Hide();
            modalView.Hide();
            screenView.Show();
            modalView.Show();

            Assert.AreEqual(0, host.hierarchy.IndexOf(modal),
                "the index restore was expected to land the modal first - if this changed, the fix below is measuring nothing");
            Assert.AreEqual(1, host.hierarchy.IndexOf(screen));
        }

        // The same sequence with the two ends declared: the modal opens over the screen however the
        // indices drifted.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Show_WithStackOrder_KeepsAModalOverAScreenShownFirst()
        {
            var screen = new VisualElement { name = "screen" };
            var modal = new VisualElement { name = "modal" };
            var host = Host(screen, modal);

            var screenView = new ScreenProbeView(screen);
            var modalView = new ModalProbeView(modal);
            screenView.Initialize();
            modalView.Initialize();

            screenView.Hide();
            modalView.Hide();
            screenView.Show();
            modalView.Show();

            Assert.Less(host.hierarchy.IndexOf(screen), host.hierarchy.IndexOf(modal),
                "the modal opened behind the screen");
        }

        // The other order, which `Back` answers and `Front` cannot: the modal is already open and a
        // screen is shown underneath it - a screen switch while the unsaved-changes question is up.
        // Two screens, because that is what it takes for one of them to remember an index past the
        // modal's: with a single screen it can only ever remember zero.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Show_WithStackOrder_KeepsAScreenUnderAModalAlreadyOpen()
        {
            var first = new VisualElement { name = "first-screen" };
            var second = new VisualElement { name = "second-screen" };
            var modal = new VisualElement { name = "modal" };
            var host = Host(first, second, modal);

            var firstView = new ScreenProbeView(first);
            var secondView = new ScreenProbeView(second);
            var modalView = new ModalProbeView(modal);
            firstView.Initialize();
            secondView.Initialize();
            modalView.Initialize();

            // Outside in, so the second screen remembers index 1 rather than 0 - the drift that puts
            // it above a modal attached while the tree was empty.
            modalView.Hide();
            secondView.Hide();
            firstView.Hide();

            modalView.Show();
            secondView.Show();

            Assert.Less(host.hierarchy.IndexOf(second), host.hierarchy.IndexOf(modal),
                "showing the screen covered the modal that was already open");
        }

        // ErrorView asks for a panel before it opens, and a detached window's own Root has none -
        // so HostPanel answers through the parent it was taken from. Both sides are null here (no
        // panel in EditMode); what this pins is that the detached root is never the one read.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void HostPanel_WhileDetached_AnswersForTheParentItWasTakenFrom()
        {
            var element = new VisualElement();
            var host = Host(element);
            var view = new DetachingProbeView(element);
            view.Initialize();

            view.Hide();

            Assert.IsTrue(view.IsDetached, "precondition: the view is out of the tree");
            Assert.AreSame(host.panel, view.HostPanel);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void HostPanel_WhileAttached_IsTheRootsOwnPanel()
        {
            var element = new VisualElement();
            Host(element);
            var view = new DetachingProbeView(element);
            view.Initialize();

            view.Show();

            Assert.IsFalse(view.IsDetached);
            Assert.AreSame(view.Root.panel, view.HostPanel);
        }
    }
}