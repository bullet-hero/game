using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Tests
{
    // A template keeps frames local to the placement, so create/paste here converts from the playhead; both
    // clamps are the point (the author is usually looking elsewhere). The service-shaped entry points are
    // untested.

    /// <summary> EditorFrameUtils.ToLocalFrame: a level-global frame rebased into a placement's own
    /// span, clamped at both ends. </summary>
    public class EditorFrameUtilsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFrameInsideTheSpan_IsRebasedOntoItsStart()
        {
            var span = new FrameSpan(100, 50);

            // A local frame is a frame, so the span's own start is local MinFrame - never zero.
            Assert.AreEqual(FrameRules.MinFrame, EditorFrameUtils.ToLocalFrame(span, 100));
            Assert.AreEqual(FrameRules.MinFrame + 1, EditorFrameUtils.ToLocalFrame(span, 101));
            Assert.AreEqual(FrameRules.MinFrame + 25, EditorFrameUtils.ToLocalFrame(span, 125));
        }

        // A span is half-open, so the last frame it plays is its FrameDuration (a timeline of N
        // frames holds 1..N) and the boundary itself is not a frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheLastFrame_IsTheDuration()
        {
            var span = new FrameSpan(100, 50);

            Assert.AreEqual(FrameRules.LastFrameOf(50), EditorFrameUtils.ToLocalFrame(span, 149));
            Assert.AreEqual(FrameRules.LastFrameOf(50), EditorFrameUtils.ToLocalFrame(span, 150),
                "the end boundary was treated as a frame of its own");
        }

        // The author is looking at the level's timeline while editing a template: the playhead is
        // routinely nowhere near the placement, and both directions have to land inside it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFrameBeforeTheSpan_ClampsToItsFirstFrame()
        {
            var span = new FrameSpan(400, 20);

            Assert.AreEqual(FrameRules.MinFrame, EditorFrameUtils.ToLocalFrame(span, 10));
            Assert.AreEqual(FrameRules.MinFrame, EditorFrameUtils.ToLocalFrame(span, FrameRules.MinFrame));
            Assert.AreEqual(FrameRules.MinFrame, EditorFrameUtils.ToLocalFrame(span, 399));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFrameAfterTheSpan_ClampsToItsLastFrame()
        {
            var span = new FrameSpan(400, 20);

            Assert.AreEqual(FrameRules.LastFrameOf(20), EditorFrameUtils.ToLocalFrame(span, 500));
            Assert.AreEqual(FrameRules.LastFrameOf(20), EditorFrameUtils.ToLocalFrame(span, int.MaxValue));
        }

        // A one-frame placement has exactly one legal answer, whatever the level's clock says.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AOneFrameSpan_AlwaysAnswersItsOnlyFrame()
        {
            var span = new FrameSpan(7, 1);

            Assert.AreEqual(FrameRules.MinFrame, EditorFrameUtils.ToLocalFrame(span, FrameRules.MinFrame));
            Assert.AreEqual(FrameRules.MinFrame, EditorFrameUtils.ToLocalFrame(span, 7));
            Assert.AreEqual(FrameRules.MinFrame, EditorFrameUtils.ToLocalFrame(span, 8));
            Assert.AreEqual(FrameRules.MinFrame, EditorFrameUtils.ToLocalFrame(span, 9999));
        }

        // Nothing may answer with a frame the template does not have, whatever it is asked.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryAnswer_IsInsideTheSpan()
        {
            var span = new FrameSpan(30, 12);

            for (var globalFrame = -20; globalFrame <= 120; globalFrame++)
            {
                var local = EditorFrameUtils.ToLocalFrame(span, globalFrame);

                Assert.GreaterOrEqual(local, FrameRules.MinFrame,
                    $"global frame {globalFrame} converted below the span");
                Assert.LessOrEqual(local, FrameRules.LastFrameOf(span.FrameDuration),
                    $"global frame {globalFrame} converted past the span");
            }
        }

        // Monotone: moving the playhead forward never walks the local frame backwards, which is what
        // makes dragging the level's own playhead behave while a template is open.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MovingThePlayheadForward_NeverMovesTheLocalFrameBack()
        {
            var span = new FrameSpan(30, 12);
            var previous = -1;

            for (var globalFrame = -20; globalFrame <= 120; globalFrame++)
            {
                var local = EditorFrameUtils.ToLocalFrame(span, globalFrame);

                Assert.GreaterOrEqual(local, previous, $"global frame {globalFrame} stepped backwards");
                previous = local;
            }
        }
    }
}
