using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.GamePlayer.Models.Audio;
using BH.GamePlayer.Utils;
using BH.SDK.Models.AudioEffects;
using BH.SDK.Rules;
using BH.Shared.Primitives;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // The 59 mixer parameters are addressed by AudioGameStatic, AudioProperties' [FieldOffset]s and its
    // Offsets array. A wrong Offsets entry reads the NEIGHBOURING float silently: write via the named field,
    // read via the index.

    /// <summary> AudioProperties' offset table addresses exactly the field its index is named after,
    /// and an effect left at its defaults writes nothing into the mixer mask. </summary>
    public class AudioPropertiesLayoutTests
    {
        private const float Tolerance = 1e-6f;

        // The mixer names the reverb parameters `SFXReverb_*` and the struct `Reverb_*`: one alias covers
        // those 15 of the 59.
        private const string MixerReverbPrefix = "SFXReverb_";
        private const string FieldReverbPrefix = "Reverb_";

        private static string FieldNameOf(string parameterName)
            => parameterName.StartsWith(MixerReverbPrefix, System.StringComparison.Ordinal)
                ? FieldReverbPrefix + parameterName[MixerReverbPrefix.Length..]
                : parameterName;

        private static FieldInfo Field(string parameterName) => typeof(AudioProperties)
            .GetField(FieldNameOf(parameterName), BindingFlags.Public | BindingFlags.Instance);

        private static string Report(List<string> failures)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" property/properties are addressed wrongly:");
            foreach (var failure in failures) builder.Append('\n').Append("  ").Append(failure);
            return builder.ToString();
        }

        // THE ONE THIS FILE EXISTS FOR. Each property is written through its own named field and read
        // back through its own index; a swapped or stale offset reads a neighbour instead.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryIndex_ReadsTheFieldItIsNamedAfter()
        {
            var failures = new List<string>();

            for (var i = 0; i < AudioGameStatic.Properties.Length; i++)
            {
                var name = AudioGameStatic.Properties[i].Name;
                var field = Field(name);

                if (field == null)
                {
                    failures.Add($"AudioProperties has no field '{FieldNameOf(name)}', which index {i} " +
                        $"('{name}') names");
                    continue;
                }

                // A value no default and no neighbour could hold, so a wrong read is unmistakable.
                var written = 1000f + i;

                // The struct has to be boxed to be written by reflection, then unboxed to be read
                // by pointer - both halves have to see the same instance, which is why the box is
                // unpacked into a local rather than read through the box.
                object box = default(AudioProperties);
                field.SetValue(box, written);
                var properties = (AudioProperties)box;

                var read = AudioProperties.GetData<float>(ref properties, i);

                if (Near(read, written)) continue;

                failures.Add($"index {i} ('{name}') read {read} where {written} was written - " +
                    $"offset {AudioProperties.Offsets[i]} addresses a different field");
            }

            Assert.AreEqual(AudioGameStatic.UserPropertyCount, AudioGameStatic.Properties.Length,
                "the table and its own count disagree - AudioGameStaticTests covers that half");
            Assert.IsEmpty(failures, Report(failures));
        }

        private static bool Near(float a, float b) => System.Math.Abs(a - b) <= Tolerance;

        // Reading one property may not disturb the others: a `GetData` whose offset is right but
        // whose size is wrong would still return the correct value for THIS index and corrupt the
        // next. Writing every field at once and reading them all back is what catches it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryIndex_ReadsBackCorrectlyWithEveryFieldFilled()
        {
            var failures = new List<string>();

            object box = default(AudioProperties);
            for (var i = 0; i < AudioGameStatic.Properties.Length; i++)
            {
                var field = Field(AudioGameStatic.Properties[i].Name);
                field?.SetValue(box, 1000f + i);
            }

            var properties = (AudioProperties)box;

            for (var i = 0; i < AudioGameStatic.Properties.Length; i++)
            {
                var read = AudioProperties.GetData<float>(ref properties, i);
                if (Near(read, 1000f + i)) continue;

                failures.Add($"index {i} ('{AudioGameStatic.Properties[i].Name}') read {read}, " +
                    $"expected {1000f + i} - the properties overlap");
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // Every offset has to land inside the struct, and the allocation is deliberately rounded up
        // past the count (see AudioGameStatic's own comment), so the bound is the STRUCT's size
        // rather than the property count.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryOffset_LandsInsideTheStruct()
        {
            var failures = new List<string>();
            var seen = new Dictionary<int, int>();

            for (var i = 0; i < AudioProperties.Offsets.Length; i++)
            {
                var offset = AudioProperties.Offsets[i];

                if (offset < 0 || offset + sizeof(float) > AudioProperties.ByteSize)
                    failures.Add($"index {i} sits at {offset}, outside a struct of {AudioProperties.ByteSize} bytes");

                if (seen.TryGetValue(offset, out var owner))
                    failures.Add($"index {i} and index {owner} share offset {offset}");
                else seen[offset] = i;
            }

            Assert.AreEqual(AudioGameStatic.UserPropertyCount, AudioProperties.Offsets.Length);
            Assert.IsEmpty(failures, Report(failures));
        }

        // An effect left at its defaults sets no bit, so the mixer's own value is left alone. Lowpass is the
        // smallest effect.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnUntouchedEffect_SetsNoMaskBits()
        {
            // Built from a default MODEL rather than as default(struct): the state's own zero is
            // the off mix level but not the off cutoff, and what "untouched" means is whatever the
            // SDK's own constructor produces.
            var state = new AudioLowpassState(new AudioLowpass());
            var properties = default(AudioProperties);
            var mask = default(FixedBitArray64);

            AudioMath.GetAudioLowpass(ref state, ref properties, ref mask);

            Assert.IsFalse(mask.Get(AudioGameStatic.Index_Lowpass_MixLevel),
                "an effect at its defaults asked the mixer to write its mix level");
            Assert.IsFalse(mask.Get(AudioGameStatic.Index_Lowpass_CutoffFreq),
                "an effect at its defaults asked the mixer to write its cutoff");

            Assert.AreEqual(AudioRules.MixLevel_Default, properties.Lowpass_MixLevel, Tolerance);
            Assert.AreEqual(AudioRules.Lowpass.CutoffFreq_Default, properties.Lowpass_CutoffFreq, Tolerance);
        }

        // The other direction, and the part that decides which knob moves: a changed parameter sets
        // ITS OWN bit and no other effect's.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AChangedParameter_SetsOnlyItsOwnBit()
        {
            var state = new AudioLowpassState(new AudioLowpass());
            state.MixLevel = AudioRules.MixLevel_Default + 1f;
            state.CutoffFreq = AudioRules.Lowpass.CutoffFreq_Default * 0.5f;

            var properties = default(AudioProperties);
            var mask = default(FixedBitArray64);

            AudioMath.GetAudioLowpass(ref state, ref properties, ref mask);

            Assert.IsTrue(mask.Get(AudioGameStatic.Index_Lowpass_CutoffFreq),
                "the changed cutoff was not marked for the mixer");
            Assert.AreEqual(state.CutoffFreq, properties.Lowpass_CutoffFreq, Tolerance);

            // Nothing belonging to another effect may have been touched by a lowpass edit.
            Assert.IsFalse(mask.Get(AudioGameStatic.Index_Highpass_CutoffFreq));
            Assert.IsFalse(mask.Get(AudioGameStatic.Index_Echo_Delay));
        }
    }
}
