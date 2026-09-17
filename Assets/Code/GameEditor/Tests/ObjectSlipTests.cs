using BH.GameEditor.Operations.Objects;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using NUnit.Framework;
using BH.SDK.Rules;

namespace BH.GameEditor.Tests
{
    /// <summary>
    /// OpLevelObjectSlip.ClampDelta - how far the Edges tool may push an object's content inside its
    /// own span. The span never moves, so what limits the gesture is the content itself: no keyframe
    /// may be pushed out of the span it is stored local to.
    /// </summary>
    [TestFixture]
    public class ObjectSlipTests
    {
        // Frames are given as OFFSETS from the object's own first frame - F puts one on its
        // timeline - so what these pin is the clamp's arithmetic, not where the timeline starts.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        private static RectObject Object(int duration, params int[] frames)
        {
            var obj = new RectObject { Span = new FrameSpan(FrameRules.MinFrame, duration) };
            for (var i = 0; i < frames.Length; i++)
                obj.Positions.Add(new PosKey(new Vector2Value(), F(frames[i])));
            return obj;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WithRoomToSpare_TheDeltaPassesThrough()
        {
            Assert.AreEqual(3, OpLevelObjectSlip.ClampDelta(Object(20, 5, 10), 3));
            Assert.AreEqual(-3, OpLevelObjectSlip.ClampDelta(Object(20, 5, 10), -3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheEarliestKeyframeIsWhatStopsALeftSlip()
        {
            Assert.AreEqual(-2, OpLevelObjectSlip.ClampDelta(Object(20, 2, 10), -50));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheLatestKeyframeIsWhatStopsARightSlip()
        {
            // Duration 20 means the last legal local frame is 19.
            Assert.AreEqual(4, OpLevelObjectSlip.ClampDelta(Object(20, 2, 15), 50));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoKeyframesAtAll_SlipsNothing()
        {
            // An empty track is valid data (the object uses BH.Shared.defaults for that field), so
            // there is simply nothing a slip could move.
            Assert.AreEqual(0, OpLevelObjectSlip.ClampDelta(Object(20), 5));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SpanShorterThanItsContent_RefusesTheWholeGesture()
        {
            // A start-edge trim can leave keyframes past the end - cropping them here would delete
            // content the author never asked to lose.
            Assert.AreEqual(0, OpLevelObjectSlip.ClampDelta(Object(5, 0, 30), 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ZeroDelta_IsAlwaysZero()
        {
            Assert.AreEqual(0, OpLevelObjectSlip.ClampDelta(Object(20, 5), 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryTrackOfTheObjectIsAccountedFor()
        {
            // Rotations are what actually limits this one - a per-track walk that stopped at
            // Positions would happily push it out of the span.
            var obj = Object(20, 5);
            obj.Rotations.Add(new AngleKey(new FloatValue(), F(18)));

            Assert.AreEqual(1, OpLevelObjectSlip.ClampDelta(obj, 10));
        }
    }
}
