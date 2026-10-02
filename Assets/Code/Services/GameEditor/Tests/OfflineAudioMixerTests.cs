using System.Collections.Generic;
using BH.Services.GameEditor.VideoExport.Audio;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary> OfflineAudioMixer reproduces the game's track timing: span, offset, speed (incl.
    /// reversed), gain envelope and pan. A stereo RAMP clip at the output rate makes every output
    /// sample name the clip sample it came from. </summary>
    public class OfflineAudioMixerTests
    {
        private const int Rate = 100;

        // Clip sample i holds the value i on both channels; one second long at Rate.
        private static MixTrack Ramp(double start, double end, double offset = 0d, float speed = 1f,
            float[] gain = null, float[] pan = null)
        {
            var samples = new float[Rate * 2];
            for (var i = 0; i < Rate; i++)
            {
                samples[i * 2] = i;
                samples[i * 2 + 1] = i;
            }

            return new MixTrack
            {
                Samples = samples, Channels = 2, Frequency = Rate, StartTime = start, EndTime = end,
                OffsetTime = offset, Speed = speed, Gain = gain, Pan = pan,
            };
        }

        private static float[] Mix(MixTrack track, double t0, double t1, double envelopeRate = 10d)
        {
            var output = new List<float>();
            OfflineAudioMixer.Render(new[] { track }, t0, t1, Rate, envelopeRate, (buffer, count) =>
            {
                for (var i = 0; i < count; i++) output.Add(buffer[i]);
            });
            return output.ToArray();
        }

        private static float Left(float[] mix, int sample) => mix[sample * 2];

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Track_IsSilentBeforeItsStartAndPlaysFromClipZeroAtIt()
        {
            var mix = Mix(Ramp(0.2, 1.0), 0d, 0.5);

            Assert.AreEqual(50 * 2, mix.Length);
            Assert.AreEqual(0f, Left(mix, 10));
            Assert.AreEqual(0f, Left(mix, 20), 1e-4);
            Assert.AreEqual(10f, Left(mix, 30), 1e-4);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Offset_SkipsClipSecondsAndExportStartMidSpanSeeks()
        {
            var mix = Mix(Ramp(0d, 1.0, offset: 0.25), 0.1, 0.3);

            // Level time 0.1 is 0.1 s into the span, plus 0.25 s of offset: clip sample 35.
            Assert.AreEqual(35f, Left(mix, 0), 1e-4);
            Assert.AreEqual(45f, Left(mix, 10), 1e-4);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Speed_ScalesTravelAndANegativeOneReadsFromTheEnd()
        {
            var doubled = Mix(Ramp(0d, 1.0, speed: 2f), 0d, 0.3);
            Assert.AreEqual(20f, Left(doubled, 10), 1e-4);
            Assert.AreEqual(58f, Left(doubled, 29), 1e-4);

            var reversed = Mix(Ramp(0d, 1.0, speed: -1f), 0d, 0.5);
            // clipTime = length - travelled: 1.0 - 0.1 = 0.9 s, sample 90.
            Assert.AreEqual(90f, Left(reversed, 10), 1e-4);
            Assert.AreEqual(60f, Left(reversed, 40), 1e-4);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Span_EndingMidExport_FallsSilentAndClipEndIsSilentToo()
        {
            var endsEarly = Mix(Ramp(0d, 0.3), 0d, 0.5);
            Assert.AreEqual(29f, Left(endsEarly, 29), 1e-4);
            Assert.AreEqual(0f, Left(endsEarly, 30));
            Assert.AreEqual(0f, Left(endsEarly, 45));

            var clipRunsOut = Mix(Ramp(0d, 5.0, offset: 0.8), 0d, 0.5);
            Assert.AreEqual(99f, Left(clipRunsOut, 19), 1e-4);
            Assert.AreEqual(0f, Left(clipRunsOut, 25));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GainEnvelope_IsLinearBetweenStepsAndHeldPastTheEnd()
        {
            // Envelope steps every 0.1 s: 0 at step 0, 1 at step 1, held after.
            var mix = Mix(Ramp(0d, 1.0, gain: new[] { 0f, 1f }), 0d, 0.5);

            Assert.AreEqual(0f, Left(mix, 0));
            Assert.AreEqual(5f * 0.5f, Left(mix, 5), 1e-4);
            Assert.AreEqual(30f, Left(mix, 30), 1e-4);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Pan_ToTheRight_SilencesTheLeftChannelOfAStereoClip()
        {
            var mix = Mix(Ramp(0d, 1.0, pan: new[] { 1f }), 0d, 0.2);

            Assert.AreEqual(0f, mix[10 * 2]);
            Assert.AreEqual(10f, mix[10 * 2 + 1], 1e-4);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Envelope_EmptyFallsBackAndStepsInterpolate()
        {
            Assert.AreEqual(0.7f, OfflineAudioMixer.Envelope(null, 3d, 0.7f));
            Assert.AreEqual(2f, OfflineAudioMixer.Envelope(new[] { 2f, 4f }, -1d, 0f));
            Assert.AreEqual(3f, OfflineAudioMixer.Envelope(new[] { 2f, 4f }, 0.5d, 0f), 1e-6);
            Assert.AreEqual(4f, OfflineAudioMixer.Envelope(new[] { 2f, 4f }, 9d, 0f));
        }
    }
}
