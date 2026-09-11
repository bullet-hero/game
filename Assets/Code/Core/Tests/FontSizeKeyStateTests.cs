using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.KeyStates;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Keyframes;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using NUnit.Framework;
using BH.SDK.Rules;

namespace BH.Core.Tests
{
    // A PLAIN KEY IS FLATTENED INTO A DEGENERATE BAND, and everything downstream is built on that:
    // FrameMath lerps both edges with no branch on the pair's kinds, and TextsProvider assigns all
    // four UniText fields with no branch either. If the plain constructor ever stops filling BOTH
    // edges, neither of those reports anything - a plain key simply starts drawing at whatever the
    // uninitialised edge holds.
    //
    // The channel test is the other half. An auto key is the only keyframe in the format carrying
    // TWO independent IFloats, so it is the only one where a shared random channel is possible at
    // all - and a band whose edges move in lockstep is not a range, it is a width.

    public class FontSizeKeyStateTests
    {
        private const float Tolerance = 1e-4f;
        private const int Framerate = 60;
        private const uint Seed = 12345u;
        private const int Track = 0x010B;

        private static RandomKey Key(int frame = 0) => new RandomSource(Seed, 3, 7).Key(Track, frame);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FromAPlainKey_BothEdgesHoldItsValue()
        {
            var state = new FontSizeKeyState(new FontSizeKey(new FloatValue(2.5f), 12, EaseType.InCubic), Framerate);

            Assert.AreEqual(FontSizeKeyType.Value, state.type);
            Assert.IsFalse(state.IsAuto());
            Assert.AreEqual(2.5f, state.min.GetValue(), Tolerance);
            Assert.AreEqual(2.5f, state.max.GetValue(), Tolerance);
            Assert.AreEqual(12, state.frame);
            Assert.AreEqual(EaseType.InCubic, state.ease);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FromAnAutoKey_TheEdgesAreItsOwn()
        {
            var key = new AutoFontSizeKey(new FloatValue(0.5f), new FloatValue(4f), 30);
            var state = new FontSizeKeyState(key, Framerate);

            Assert.AreEqual(FontSizeKeyType.Auto, state.type);
            Assert.IsTrue(state.IsAuto());
            Assert.AreEqual(0.5f, state.min.GetValue(), Tolerance);
            Assert.AreEqual(4f, state.max.GetValue(), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APlainKeysBand_HasZeroWidth()
        {
            var state = new FontSizeKeyState(new FontSizeKey(new FloatValue(3f), FrameRules.MinFrame), Framerate);

            var band = state.GetFontSizeBand(Key());

            Assert.AreEqual(3f, band.x, Tolerance);
            Assert.AreEqual(3f, band.y, Tolerance);
        }

        /// <summary> Both edges randomized over the SAME range: sharing a channel would hand back a
        /// band of width zero every time, which is exactly the defect this guards. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RandomizedEdges_DrawIndependently()
        {
            var key = new AutoFontSizeKey(new FloatMinMax(0f, 100f), new FloatMinMax(0f, 100f), FrameRules.MinFrame);
            var state = new FontSizeKeyState(key, Framerate);

            var band = state.GetFontSizeBand(Key());

            Assert.AreNotEqual(band.x, band.y,
                "the two edges drew the same number - they are sharing a random channel");
        }

        /// <summary> Addressed, not drawn: the same key answers the same on every call. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RandomizedEdges_AreReproducible()
        {
            var key = new AutoFontSizeKey(new FloatMinMax(0f, 100f), new FloatMinMax(0f, 100f), FrameRules.MinFrame);
            var state = new FontSizeKeyState(key, Framerate);

            var first = state.GetFontSizeBand(Key(42));
            var second = state.GetFontSizeBand(Key(42));

            Assert.AreEqual(first.x, second.x, Tolerance);
            Assert.AreEqual(first.y, second.y, Tolerance);
        }
    }
}
