using BH.Core;
using BH.GameEditor;
using BH.GameEditor.Operations.Audio;
using BH.GameEditor.Services;
using BH.SDK.Models.AudioEffects;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorAudio.Groups
{
    public class InspectorAudioChorusView : InspectorAudioEffectGroupView<OpLevelAudioTrackChorus, AudioChorus>
    {
        public InspectorAudioChorusView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "audio-effect-chorus-foldout", "Chorus", settings, editor, operationPool, gameData,
                effects => effects.Chorus,
                new[]
                {
                    new FieldSpec("Dry Mix", AudioRules.Chorus.DryMix_Min, AudioRules.Chorus.DryMix_Max,
                        v => v.DryMix, (v, f) => v.DryMix = f),
                    new FieldSpec("Wet Mix Tap 1", AudioRules.Chorus.WetMixTap1_Min, AudioRules.Chorus.WetMixTap1_Max,
                        v => v.WetMixTap1, (v, f) => v.WetMixTap1 = f),
                    new FieldSpec("Wet Mix Tap 2", AudioRules.Chorus.WetMixTap2_Min, AudioRules.Chorus.WetMixTap2_Max,
                        v => v.WetMixTap2, (v, f) => v.WetMixTap2 = f),
                    new FieldSpec("Wet Mix Tap 3", AudioRules.Chorus.WetMixTap3_Min, AudioRules.Chorus.WetMixTap3_Max,
                        v => v.WetMixTap3, (v, f) => v.WetMixTap3 = f),
                    new FieldSpec("Delay", AudioRules.Chorus.Delay_Min, AudioRules.Chorus.Delay_Max,
                        v => v.Delay, (v, f) => v.Delay = f),
                    new FieldSpec("Rate", AudioRules.Chorus.Rate_Min, AudioRules.Chorus.Rate_Max,
                        v => v.Rate, (v, f) => v.Rate = f),
                    new FieldSpec("Depth", AudioRules.Chorus.Depth_Min, AudioRules.Chorus.Depth_Max,
                        v => v.Depth, (v, f) => v.Depth = f),
                    new FieldSpec("Feedback", AudioRules.Chorus.Feedback_Min, AudioRules.Chorus.Feedback_Max,
                        v => v.Feedback, (v, f) => v.Feedback = f),
                })
        {
        }
    }
}
