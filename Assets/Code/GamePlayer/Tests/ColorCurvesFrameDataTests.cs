using BH.Core.Models.KeyStates.PostProcessing;
using BH.GamePlayer.Models.PostProcessing;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.GamePlayer.Tests
{
    // THE ONE POST-PROCESSING TRACK THAT RESOLVES TO AN ADDRESS RATHER THAN TO VALUES. Everything
    // else in PostProcessingMath lerps numbers; ColorCurves cannot, because its payload is eight
    // AnimationCurves that no job may touch - so the job answers WHICH keyframes bracket the
    // playhead and PostProcessingProvider blends them on the main thread. These pin the half a job
    // still owns: the two frames, the eased t between them, and where Active comes from.

    /// <summary> PostProcessingMath.GetColorCurves: which keyframes a frame sits between. </summary>
    public class ColorCurvesFrameDataTests
    {
        private const int Framerate = 60;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EmptyTrack_ReturnsTheFallback()
        {
            var states = Sorted();
            var fallback = new ColorCurvesFrameData { StartFrame = 7, EndFrame = 9, Active = true };

            var data = PostProcessingMath.GetColorCurves(FrameRules.MinFrame, 0f, ref states, fallback);

            Assert.That(data.StartFrame, Is.EqualTo(7));
            Assert.That(data.EndFrame, Is.EqualTo(9));
            Assert.That(data.Active, Is.True);
        }

        // Before the first key, after the last, and exactly on one are all the same answer: there is
        // nothing to blend toward, and the provider reads that as "hand the start curves over whole".
        [TestCase(0)]
        [TestCase(30)]
        [TestCase(200)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SingleKey_AddressesItself(int frame)
        {
            var states = Sorted(Key(30, true));

            var data = PostProcessingMath.GetColorCurves(F(frame), Time(frame), ref states, default);

            Assert.That(data.StartFrame, Is.EqualTo(F(30)));
            Assert.That(data.EndFrame, Is.EqualTo(F(30)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BetweenTwoKeys_AddressesBothAndTheFractionBetween()
        {
            var states = Sorted(Key(0, true), Key(60, true));

            var data = PostProcessingMath.GetColorCurves(F(30), Time(30), ref states, default);

            Assert.That(data.StartFrame, Is.EqualTo(F(0)));
            Assert.That(data.EndFrame, Is.EqualTo(F(60)));
            Assert.That(data.T, Is.EqualTo(0.5f).Within(1e-4f));
        }

        // Active follows the START key, like every other effect here: a key switching the track off
        // does so from its own frame on, not gradually on the way to it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Active_FollowsTheStartKey()
        {
            var states = Sorted(Key(0, false), Key(60, true));

            var data = PostProcessingMath.GetColorCurves(F(30), Time(30), ref states, default);

            Assert.That(data.Active, Is.False);
        }

        private static float Time(int frame) => (float)frame / Framerate;

        // Frames are given as OFFSETS from the timeline's (or the span's) first frame - F puts
        // one on the timeline - so these tests pin what the code DOES rather than where the
        // timeline starts. See BH.SDK.Tests.FrameOriginTests for the origin itself.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        private static ColorCurvesKeyState Key(int frame, bool active)
            => new(new ColorCurvesKey(active, F(frame), EaseType.Linear), Framerate);

        private static NativeSortedList<int, ColorCurvesKeyState> Sorted(params ColorCurvesKeyState[] keys)
        {
            var list = new NativeSortedList<int, ColorCurvesKeyState>(math.max(1, keys.Length), Allocator.Temp);
            foreach (var key in keys) list.Add(key.frame, key);
            return list;
        }
    }
}
