using BH.Core.Models;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.GamePlayer.Tests
{
    // THE FONT-SIZE TRACK IS THE ONLY ONE WHERE A FRAME HAS A MODE AS WELL AS A VALUE, and the two
    // are resolved by different rules: both edges of the band are interpolated, while the mode is
    // taken outright from the LATER key of the pair - a mode cannot be blended, so one of them has
    // to win, and taking the later one makes a key the point its own setting starts applying from.
    // That is GetGlobalTextEffect's rule for FillDirection/AppearingMode, followed deliberately.
    //
    // Nothing reports getting this wrong. A band resolved with the mode of the wrong key renders a
    // perfectly ordinary line of text at a perfectly ordinary size - just not the one authored.

    public class FontSizeResolveTests
    {
        private const int Framerate = 60;
        private const float Tolerance = 1e-4f;
        private const int Track = 0x010B;

        private static RandomSource Source => RandomSource.Global(1u);

        private static float Time(int frame) => frame / (float)Framerate;

        // Frames are given as OFFSETS from the timeline's (or the span's) first frame - F puts
        // one on the timeline - so these tests pin what the math DOES rather than where the
        // timeline starts. See BH.SDK.Tests.FrameOriginTests for the origin itself.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        private static RectInstance Instance(int startFrame, int endFrame)
            => new(F(startFrame), F(endFrame), Time(startFrame), Time(endFrame));

        private static FontSizeKeyState Plain(float value, int localFrame, EaseType ease = EaseType.Linear)
            => new(new FontSizeKey(new FloatValue(value), F(localFrame), ease), Framerate);

        private static FontSizeKeyState Auto(float min, float max, int localFrame, EaseType ease = EaseType.Linear)
            => new(new AutoFontSizeKey(new FloatValue(min), new FloatValue(max), F(localFrame), ease), Framerate);

        private static NativeList<FontSizeKeyState> List(params FontSizeKeyState[] keys)
        {
            var list = new NativeList<FontSizeKeyState>(math.max(1, keys.Length), Allocator.Temp);
            foreach (var key in keys) list.Add(key);
            return list;
        }

        private static float2 Resolve(int globalFrame, RectInstance instance,
            NativeList<FontSizeKeyState> list, out bool auto, float fallback = 1f)
        {
            var slice = new NativeSlice<FontSizeKeyState>(list.AsArray());
            return FrameMath.GetGlobalFontSize(F(globalFrame), Time(globalFrame), ref instance,
                ref slice, Source, Track, fallback, out auto);
        }

        // ------------------------------------------------------------------------------------
        // The degenerate cases
        // ------------------------------------------------------------------------------------

        /// <summary> An empty track is valid data - it means "the fallback size, no auto sizing". </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EmptyTrack_IsThePlainFallbackOnBothEdges()
        {
            var instance = Instance(0, 60);
            var list = List();
            try
            {
                var band = Resolve(10, instance, list, out var auto, 7.5f);

                Assert.IsFalse(auto);
                Assert.AreEqual(7.5f, band.x, Tolerance);
                Assert.AreEqual(7.5f, band.y, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void OnePlainKey_IsAZeroWidthBand()
        {
            var instance = Instance(0, 60);
            var list = List(Plain(3f, 0));
            try
            {
                var band = Resolve(10, instance, list, out var auto);

                Assert.IsFalse(auto);
                Assert.AreEqual(3f, band.x, Tolerance);
                Assert.AreEqual(3f, band.y, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void OneAutoKey_IsItsOwnBand()
        {
            var instance = Instance(0, 60);
            var list = List(Auto(0.5f, 4f, 0));
            try
            {
                var band = Resolve(10, instance, list, out var auto);

                Assert.IsTrue(auto);
                Assert.AreEqual(0.5f, band.x, Tolerance);
                Assert.AreEqual(4f, band.y, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        // ------------------------------------------------------------------------------------
        // The mode across a pair
        // ------------------------------------------------------------------------------------

        /// <summary> A plain key running into an auto one: the frame is auto-sized from the moment
        /// the pair is entered, and the band widens out of zero width rather than appearing. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PlainIntoAuto_TakesTheLaterKeysModeAndWidensFromZero()
        {
            var instance = Instance(0, 120);
            var list = List(Plain(2f, 0), Auto(0f, 4f, 30));
            try
            {
                var band = Resolve(15, instance, list, out var auto);

                Assert.IsTrue(auto, "the mode did not follow the later key");
                Assert.AreEqual(1f, band.x, Tolerance); // 2 -> 0, halfway
                Assert.AreEqual(3f, band.y, Tolerance); // 2 -> 4, halfway
            }
            finally
            {
                list.Dispose();
            }
        }

        /// <summary> And back the other way: an auto key running into a plain one collapses onto
        /// its own ceiling, which is the size it was already drawn at whenever the text fitted. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AutoIntoPlain_TakesTheLaterKeysModeAndCollapsesToTheCeiling()
        {
            var instance = Instance(0, 120);
            var list = List(Auto(0f, 4f, 0), Plain(2f, 30));
            try
            {
                var band = Resolve(15, instance, list, out var auto);

                Assert.IsFalse(auto, "the mode did not follow the later key");
                Assert.AreEqual(1f, band.x, Tolerance); // 0 -> 2, halfway
                Assert.AreEqual(3f, band.y, Tolerance); // 4 -> 2, halfway
            }
            finally
            {
                list.Dispose();
            }
        }

        // THE LATER KEY WINS, AT ITS OWN FRAME AND PAST IT ALIKE, and the consistency is the point.
        // The bracket search keeps the LAST key at or before the playhead, so a playhead sitting ON
        // the duplicated frame and one sitting past it both resolve to the same key. It used to
        // answer the first of them at that one frame and the second everywhere after, which made a
        // duplicate flicker for exactly one cell.

        /// <summary> Two keys on one frame cannot be lerped, so the value comes from the later of
        /// them - the one that would win anywhere else on the timeline too. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TwoKeysOnOneFrame_TakeTheLaterBand()
        {
            var instance = Instance(0, 120);
            var list = List(Auto(1f, 5f, 10), Auto(2f, 6f, 10));
            try
            {
                var band = Resolve(10, instance, list, out var auto);

                Assert.IsTrue(auto);
                Assert.AreEqual(2f, band.x, Tolerance);
                Assert.AreEqual(6f, band.y, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        // ------------------------------------------------------------------------------------
        // Locality
        // ------------------------------------------------------------------------------------

        /// <summary> Keys are local to the object's own span, so the same authored track plays
        /// identically wherever the object is moved on the timeline. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TheBand_IsInvariantToWhereTheObjectSitsOnTheTimeline()
        {
            var list = List(Auto(0f, 4f, 0), Auto(2f, 8f, 30));
            try
            {
                var early = Instance(0, 60);
                var late = Instance(600, 660);

                var atEarly = Resolve(15, early, list, out var earlyAuto);
                var atLate = Resolve(615, late, list, out var lateAuto);

                Assert.AreEqual(earlyAuto, lateAuto);
                Assert.AreEqual(atEarly.x, atLate.x, Tolerance);
                Assert.AreEqual(atEarly.y, atLate.y, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        /// <summary> The ease comes off the later key, exactly as everywhere else in FrameMath. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TheEase_ComesOffTheLaterKey()
        {
            var instance = Instance(0, 120);
            var linear = List(Plain(0f, 0), Plain(10f, 30));
            var eased = List(Plain(0f, 0), Plain(10f, 30, EaseType.InCubic));
            try
            {
                var flat = Resolve(15, instance, linear, out _);
                var curved = Resolve(15, instance, eased, out _);

                Assert.AreEqual(5f, flat.y, Tolerance);
                Assert.Less(curved.y, flat.y, "InCubic should still be below the linear midpoint");
            }
            finally
            {
                linear.Dispose();
                eased.Dispose();
            }
        }
    }
}
