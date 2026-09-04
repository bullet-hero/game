using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class PanelSwipeStateTests
    {
        private const float Tolerance = 1e-3f;
        private const float Frame = 1000f; // a 1000px frame, so 1% of the screen is 10px

        private static readonly PanelRange Right = new(10f, 25f, 50f);

        /// <summary> Runs the animation to completion, or fails the test if it never settles. </summary>
        private static void Settle(ref PanelSwipeState state)
        {
            for (var i = 0; i < 600 && state.Step(1f / 60f); i++)
            {
            }

            Assert.AreEqual(state.Target, state.Percent, 0f, "the animation never reached its target");
        }

        // ==================== The click ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PressThenClick_OpensThePanel()
        {
            // The whole press/click sequence as the handle delivers it: a press arrives for EVERY
            // gesture, and a click is a press that produced no movement and no release.
            var state = new PanelSwipeState();

            state.Press();
            state.SetOpen(true, Right, animated: true);
            Settle(ref state);

            Assert.AreEqual(25f, state.Percent, Tolerance);
            Assert.IsTrue(state.IsOpen);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Press_DoesNotRaiseDragging()
        {
            // The regression this type exists for: `Dragging` raised on the press stayed up for
            // good after a click (only a swipe is ever released), and `Step` refuses to move a
            // panel the finger is holding - so the click set a target nothing ever walked toward.
            var state = new PanelSwipeState();

            state.Press();

            Assert.IsFalse(state.Dragging);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Drag_RaisesDraggingAndReleaseClearsIt()
        {
            var state = new PanelSwipeState();

            state.Press();
            state.Drag(-150f, Frame, PanelEdge.Right, Right);
            Assert.IsTrue(state.Dragging);

            state.Release(Right);
            Assert.IsFalse(state.Dragging);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Step_MovesNothingWhileTheFingerHoldsThePanel()
        {
            var state = new PanelSwipeState();
            state.Press();
            state.Drag(-150f, Frame, PanelEdge.Right, Right);

            Assert.IsFalse(state.Step(1f / 60f));
            Assert.AreEqual(15f, state.Percent, Tolerance);
        }

        // ==================== The swipe ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Swipe_KeepsTheWidthItWasLetGoAt()
        {
            var state = new PanelSwipeState();
            state.SetOpen(true, Right, animated: false);

            state.Press();
            state.Drag(-150f, Frame, PanelEdge.Right, Right); // 25% + 15% = 40%
            state.Release(Right);
            Settle(ref state);

            Assert.AreEqual(40f, state.Percent, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AClickAfterASwipe_ReopensToTheSwipedWidth()
        {
            var state = new PanelSwipeState();
            state.SetOpen(true, Right, animated: false);

            state.Press();
            state.Drag(-150f, Frame, PanelEdge.Right, Right);
            state.Release(Right);
            Settle(ref state);

            state.Press();
            state.SetOpen(false, Right, animated: true);
            Settle(ref state);
            Assert.IsFalse(state.IsOpen);

            state.Press();
            state.SetOpen(true, Right, animated: true);
            Settle(ref state);

            Assert.AreEqual(40f, state.Percent, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ASwipeThatClosedThePanel_RemembersTheWidthItWasOpenAtBefore()
        {
            var state = new PanelSwipeState();
            state.SetOpen(true, Right, animated: false);

            state.Press();
            state.Drag(-150f, Frame, PanelEdge.Right, Right);
            state.Release(Right); // remembered: 40%
            Settle(ref state);

            state.Press();
            state.Drag(400f, Frame, PanelEdge.Right, Right); // pulled shut
            state.Release(Right);
            Settle(ref state);
            Assert.IsFalse(state.IsOpen);

            state.Press();
            state.SetOpen(true, Right, animated: true);
            Settle(ref state);

            Assert.AreEqual(40f, state.Percent, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ASwipeMeasuresTravelFromThePressedWidth()
        {
            // Travel is absolute, so a drag that ran past a limit and came back lands where the
            // finger is rather than where an accumulated delta would have left it.
            var state = new PanelSwipeState();
            state.SetOpen(true, Right, animated: false);

            state.Press();
            state.Drag(-400f, Frame, PanelEdge.Right, Right); // asks for 65%, clamped to 50%
            Assert.AreEqual(50f, state.Percent, Tolerance);

            state.Drag(-50f, Frame, PanelEdge.Right, Right); // back to 30%
            Assert.AreEqual(30f, state.Percent, Tolerance);
        }

        // ==================== SetOpen ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SetOpen_UnanimatedLandsAtOnce()
        {
            // Everything that is not a gesture on the handle - a keybinding, Minimize All, a tab
            // opening its own panel - takes this path and must not need a frame to take effect.
            var state = new PanelSwipeState();

            state.SetOpen(true, Right, animated: false);

            Assert.AreEqual(25f, state.Percent, Tolerance);
            Assert.AreEqual(state.Target, state.Percent, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Reset_ClosesAndCancelsTheGesture()
        {
            var state = new PanelSwipeState();
            state.SetOpen(true, Right, animated: false);
            state.Press();
            state.Drag(-150f, Frame, PanelEdge.Right, Right);

            state.Reset();

            Assert.AreEqual(0f, state.Percent, Tolerance);
            Assert.AreEqual(0f, state.Target, Tolerance);
            Assert.IsFalse(state.Dragging);
            Assert.IsFalse(state.IsOpen);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Reset_KeepsTheWidthTheAuthorChose()
        {
            // A swiped width lives as long as the editor screen does - this state belongs to
            // EditorPanelsService, which is EditorScope's - and `Reset` is what the editor calls on
            // every panel as it opens. It closes them; it must not forget what they were set to.
            var state = new PanelSwipeState();
            state.SetOpen(true, Right, animated: false);
            state.Press();
            state.Drag(-150f, Frame, PanelEdge.Right, Right);
            state.Release(Right);

            state.Reset();
            state.SetOpen(true, Right, animated: false);

            Assert.AreEqual(40f, state.Percent, Tolerance);
        }
    }
}