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
    public class InspectorAudioParamEQView : InspectorAudioEffectGroupView<OpLevelAudioTrackParamEQ, AudioParamEQ>
    {
        public InspectorAudioParamEQView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "audio-effect-parameq-foldout", "Param EQ", settings, editor, operationPool, gameData,
                effects => effects.ParamEQ,
                new[]
                {
                    new FieldSpec("Center Freq", AudioRules.ParamEQ.CenterFreq_Min, AudioRules.ParamEQ.CenterFreq_Max,
                        v => v.CenterFreq, (v, f) => v.CenterFreq = f),
                    new FieldSpec("Octave Range", AudioRules.ParamEQ.OctaveRange_Min, AudioRules.ParamEQ.OctaveRange_Max,
                        v => v.OctaveRange, (v, f) => v.OctaveRange = f),
                    new FieldSpec("Frequency Gain", AudioRules.ParamEQ.FrequencyGain_Min, AudioRules.ParamEQ.FrequencyGain_Max,
                        v => v.FrequencyGain, (v, f) => v.FrequencyGain = f),
                })
        {
        }
    }
}
