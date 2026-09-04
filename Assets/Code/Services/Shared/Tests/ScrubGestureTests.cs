using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    // The four strokes an author actually makes on a numeric field inside a scrolling panel, plus
    // the two that only look like edge cases: the diagonal tie, and the finger that starts down and
    // curves sideways. Both used to be the difference between editing a value and losing your place
    // on a panel taller than the screen.
    public class ScrubGestureTests
    {
        private static readonly Vector2 Origin = new(100f, 100f);

        private static ScrubGesture Started()
        {
            var gesture = new ScrubGesture();
            gesture.Begin(Origin);
            return gesture;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Move_BelowThreshold_StaysPending()
        {
            var gesture = Started();

            var phase = gesture.Move(Origin + new Vector2(ScrubGesture.DefaultThreshold - 1f, 0f));

            Assert.AreEqual(ScrubPhase.Pending, phase);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Move_Horizontal_Scrubs()
        {
            var gesture = Started();

            var phase = gesture.Move(Origin + new Vector2(ScrubGesture.DefaultThreshold, 0f));

            Assert.AreEqual(ScrubPhase.Scrubbing, phase);
            Assert.IsTrue(gesture.IsScrubbing);
        }

        // The whole point of the axis test: this stroke belongs to the ScrollView above the field.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Move_Vertical_IsRejected()
        {
            var gesture = Started();

            var phase = gesture.Move(Origin + new Vector2(0f, ScrubGesture.DefaultThreshold));

            Assert.AreEqual(ScrubPhase.Rejected, phase);
        }

        // A tie is a scroll: losing an edit costs one more stroke, losing a scroll costs the author
        // their place on the panel.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Move_EqualOnBothAxes_IsRejected()
        {
            var gesture = Started();

            var offset = new Vector2(ScrubGesture.DefaultThreshold, ScrubGesture.DefaultThreshold);
            var phase = gesture.Move(Origin + offset);

            Assert.AreEqual(ScrubPhase.Rejected, phase);
        }

        // A finger that started downwards and curved sideways is still a scroll in progress -
        // re-arming would hand the value a jump the size of however far the panel already travelled.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Move_AfterRejection_NeverScrubs()
        {
            var gesture = Started();
            gesture.Move(Origin + new Vector2(0f, ScrubGesture.DefaultThreshold));

            var phase = gesture.Move(Origin + new Vector2(200f, ScrubGesture.DefaultThreshold));

            Assert.AreEqual(ScrubPhase.Rejected, phase);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void End_WithoutCommitting_IsATap()
        {
            var gesture = Started();
            gesture.Move(Origin + new Vector2(1f, 1f));

            Assert.IsTrue(gesture.End());
            Assert.AreEqual(ScrubPhase.Idle, gesture.Phase);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void End_AfterScrubbing_IsNotATap()
        {
            var gesture = Started();
            gesture.Move(Origin + new Vector2(ScrubGesture.DefaultThreshold, 0f));

            Assert.IsFalse(gesture.End());
            Assert.AreEqual(ScrubPhase.Idle, gesture.Phase);
        }

        // A rejected stroke ending must not open the input window either - it was a scroll.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void End_AfterRejection_IsNotATap()
        {
            var gesture = Started();
            gesture.Move(Origin + new Vector2(0f, ScrubGesture.DefaultThreshold));

            Assert.IsFalse(gesture.End());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Cancel_MidScrub_ReportsNothing()
        {
            var gesture = Started();
            gesture.Move(Origin + new Vector2(ScrubGesture.DefaultThreshold, 0f));

            gesture.Cancel();

            Assert.AreEqual(ScrubPhase.Idle, gesture.Phase);
            Assert.IsFalse(gesture.IsScrubbing);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Move_BeforeBegin_DoesNothing()
        {
            var gesture = new ScrubGesture();

            var phase = gesture.Move(new Vector2(500f, 500f));

            Assert.AreEqual(ScrubPhase.Idle, phase);
        }
    }
}
