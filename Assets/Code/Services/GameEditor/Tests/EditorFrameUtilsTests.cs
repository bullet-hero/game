using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // A PREFAB TEMPLATE KEEPS ITS OBJECTS IN FRAMES LOCAL TO THE PLACEMENT, and the level's playhead
    // is a number from a different clock entirely - so every "create an object here" and "paste
    // here" inside Prefab Mode goes through this conversion. Getting it wrong is silent in the way
    // that matters: the object is created, it is legal data, and it sits at a frame the template
    // never plays, so the author sees nothing appear and has nothing to look at.
    //
    // Both clamps are the point rather than defensive padding. A placement whose span starts at 400
    // while the level is paused at frame 10 would otherwise convert to -390, and one paused past the
    // placement's end would convert past its own FrameDuration - the two cases are just "the author
    // is looking somewhere else on the timeline", which is the ordinary state of a full-screen
    // Prefab tab.
    //
    // The two service-shaped entry points beside it (GetActiveFrame, GetPrefabLocalFrame) read
    // EditorPanelsService and PrefabModeService, which need the whole editor service graph and a
    // live panel; the arithmetic was lifted out so at least this half is answerable with nothing
    // running.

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

            Assert.AreEqual(0, EditorFrameUtils.ToLocalFrame(span, 100));
            Assert.AreEqual(1, EditorFrameUtils.ToLocalFrame(span, 101));
            Assert.AreEqual(25, EditorFrameUtils.ToLocalFrame(span, 125));
        }

        // A span is half-open, so the last frame it plays is Duration - 1 and the boundary itself is
        // not a frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheLastFrame_IsTheDurationMinusOne()
        {
            var span = new FrameSpan(100, 50);

            Assert.AreEqual(49, EditorFrameUtils.ToLocalFrame(span, 149));
            Assert.AreEqual(49, EditorFrameUtils.ToLocalFrame(span, 150),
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

            Assert.AreEqual(0, EditorFrameUtils.ToLocalFrame(span, 10));
            Assert.AreEqual(0, EditorFrameUtils.ToLocalFrame(span, 0));
            Assert.AreEqual(0, EditorFrameUtils.ToLocalFrame(span, 399));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFrameAfterTheSpan_ClampsToItsLastFrame()
        {
            var span = new FrameSpan(400, 20);

            Assert.AreEqual(19, EditorFrameUtils.ToLocalFrame(span, 500));
            Assert.AreEqual(19, EditorFrameUtils.ToLocalFrame(span, int.MaxValue));
        }

        // A one-frame placement has exactly one legal answer, whatever the level's clock says.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AOneFrameSpan_AlwaysAnswersZero()
        {
            var span = new FrameSpan(7, 1);

            Assert.AreEqual(0, EditorFrameUtils.ToLocalFrame(span, 0));
            Assert.AreEqual(0, EditorFrameUtils.ToLocalFrame(span, 7));
            Assert.AreEqual(0, EditorFrameUtils.ToLocalFrame(span, 8));
            Assert.AreEqual(0, EditorFrameUtils.ToLocalFrame(span, 9999));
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

                Assert.GreaterOrEqual(local, 0, $"global frame {globalFrame} converted below the span");
                Assert.Less(local, span.FrameDuration, $"global frame {globalFrame} converted past the span");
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
