using BH.Core;
using BH.GameEditor;
using BH.GameEditor.Operations.Audio;
using BH.GameEditor.Services;
using BH.SDK.Models.AudioEffects;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Localization;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorAudio.Groups
{
    public class InspectorAudioParamEQView : InspectorAudioEffectGroupView<OpLevelAudioTrackParamEQ, AudioParamEQ>
    {
        // Hint keys are whole literals (LocalizationKeyAudit); the effect WINDOW key is in
        // EditorScreen.uxml. Public and static so InspectorAudioSpecsTests can check each Default.
        public static readonly FieldSpec[] Specs =
        {
            new FieldSpec("Center Freq", AudioRules.ParamEQ.CenterFreq_Min, AudioRules.ParamEQ.CenterFreq_Max,
                AudioRules.ParamEQ.CenterFreq_Default, "hint_editor_inspector-audio_param-eq-center-freq",
                v => v.CenterFreq, (v, f) => v.CenterFreq = f),
            new FieldSpec("Octave Range", AudioRules.ParamEQ.OctaveRange_Min, AudioRules.ParamEQ.OctaveRange_Max,
                AudioRules.ParamEQ.OctaveRange_Default, "hint_editor_inspector-audio_param-eq-octave-range",
                v => v.OctaveRange, (v, f) => v.OctaveRange = f),
            new FieldSpec("Frequency Gain", AudioRules.ParamEQ.FrequencyGain_Min, AudioRules.ParamEQ.FrequencyGain_Max,
                AudioRules.ParamEQ.FrequencyGain_Default, "hint_editor_inspector-audio_param-eq-frequency-gain",
                v => v.FrequencyGain, (v, f) => v.FrequencyGain = f),
        };

        public InspectorAudioParamEQView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "audio-effect-parameq-foldout", "Param EQ", settings, editor, operationPool, gameData, loc,
                effects => effects.ParamEQ,
                Specs)
        {
        }
    }
}
