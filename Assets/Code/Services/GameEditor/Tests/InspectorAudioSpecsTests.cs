using System.Collections.Generic;
using System.Linq;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Audio;
using BH.SDK.Models.AudioEffects;
using BH.SDK.Models.Interfaces;
using BH.Services.GameEditor.InspectorAudio;
using BH.Services.GameEditor.InspectorAudio.Groups;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The audio inspector's reset buttons promise one thing - "put this back to what the SDK
    // ships" - and the only way that promise can quietly stop being true is a FieldSpec whose
    // Default was copied from the wrong sibling constant. Nothing on screen would say so: a
    // Decay reset to 0.5 looks exactly like a Decay reset to 0.8. So the check is made against
    // the constructor itself rather than against a second table of numbers, which would be one
    // more thing to keep in step.
    //
    // The views themselves need a LevelEditor, a GameData and a live panel and are out of
    // EditMode's reach entirely (the reason MultiSelectModeServiceTests states for its own
    // scope); the spec arrays are static precisely so this can read them without one.
    public class InspectorAudioSpecsTests
    {
        private readonly struct Row
        {
            public readonly string Effect;
            public readonly string Label;
            public readonly string HintKey;
            public readonly float Min;
            public readonly float Max;
            public readonly float Default;

            /// <summary> What `new TValue()` - the SDK's own defaults - puts in this field. </summary>
            public readonly float Fresh;

            public Row(string effect, string label, string hintKey, float min, float max, float def, float fresh)
            {
                Effect = effect;
                Label = label;
                HintKey = hintKey;
                Min = min;
                Max = max;
                Default = def;
                Fresh = fresh;
            }

            public override string ToString() => $"{Effect}.{Label}";
        }

        // Type arguments are written out rather than inferred: the parameter is a nested type of a
        // generic class, which C# will not always infer through.
        private static void Collect<TOp, TValue>(ICollection<Row> rows, string effect,
            InspectorAudioEffectGroupView<TOp, TValue>.FieldSpec[] specs)
            where TOp : AudioTrackFieldOperation<TValue>
            where TValue : AudioEffect, ICopyable<TValue>, new()
        {
            var fresh = new TValue();
            foreach (var spec in specs)
                rows.Add(new Row(effect, spec.Label, spec.HintKey,
                    spec.Min, spec.Max, spec.Default, spec.Get(fresh)));
        }

        private static List<Row> CollectAll()
        {
            var rows = new List<Row>(64);
            Collect<OpLevelAudioTrackLowpass, AudioLowpass>(rows, "Lowpass", InspectorAudioLowpassView.Specs);
            Collect<OpLevelAudioTrackHighpass, AudioHighpass>(rows, "Highpass", InspectorAudioHighpassView.Specs);
            Collect<OpLevelAudioTrackEcho, AudioEcho>(rows, "Echo", InspectorAudioEchoView.Specs);
            Collect<OpLevelAudioTrackReverb, AudioReverb>(rows, "Reverb", InspectorAudioReverbView.Specs);
            Collect<OpLevelAudioTrackChorus, AudioChorus>(rows, "Chorus", InspectorAudioChorusView.Specs);
            Collect<OpLevelAudioTrackPitchShifter, AudioPitchShifter>(rows, "PitchShifter", InspectorAudioPitchShifterView.Specs);
            Collect<OpLevelAudioTrackDistortion, AudioDistortion>(rows, "Distortion", InspectorAudioDistortionView.Specs);
            Collect<OpLevelAudioTrackFlange, AudioFlange>(rows, "Flange", InspectorAudioFlangeView.Specs);
            Collect<OpLevelAudioTrackCompressor, AudioCompressor>(rows, "Compressor", InspectorAudioCompressorView.Specs);
            Collect<OpLevelAudioTrackNormalize, AudioNormalize>(rows, "Normalize", InspectorAudioNormalizeView.Specs);
            Collect<OpLevelAudioTrackParamEQ, AudioParamEQ>(rows, "ParamEQ", InspectorAudioParamEQView.Specs);
            return rows;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryFieldDefault_IsWhatTheSdkConstructorBuilds()
        {
            foreach (var row in CollectAll())
                Assert.AreEqual(row.Fresh, row.Default, 1e-4f,
                    $"{row} declares a reset default the SDK constructor does not produce");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryFieldDefault_IsInsideItsOwnRange()
        {
            foreach (var row in CollectAll())
                Assert.That(row.Default, Is.InRange(row.Min, row.Max),
                    $"{row}'s default falls outside the range its slider offers");
        }

        // The keys are literals in the group views rather than composed at runtime, so
        // LocalizationKeyAudit can see them and fail the build when the table lacks one. What it
        // cannot answer is whether two fields point at the SAME entry, which would read as one of
        // them explaining the other.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryFieldHintKey_IsWellFormedAndUnique()
        {
            var rows = CollectAll();

            foreach (var row in rows)
            {
                Assert.IsTrue(LocalizationKeyFormat.IsValid(row.HintKey, out var reason),
                    $"{row}'s hint key \"{row.HintKey}\" is malformed - {reason}");
                Assert.IsTrue(row.HintKey.StartsWith("hint_"),
                    $"{row}'s hint key \"{row.HintKey}\" is not in the hint scope");
            }

            var duplicates = rows
                .GroupBy(row => row.HintKey)
                .Where(group => group.Count() > 1)
                .Select(group => $"{group.Key} <- {string.Join(", ", group.Select(row => row.ToString()))}")
                .ToArray();

            Assert.IsEmpty(duplicates, "two audio-effect fields share one hint key");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryEffect_DeclaresItsFields()
        {
            var rows = CollectAll();
            Assert.AreEqual(11, rows.Select(row => row.Effect).Distinct().Count(),
                "an effect group stopped contributing its fields");
            Assert.AreEqual(48, rows.Count, "the number of audio-effect fields moved");
        }
    }
}
