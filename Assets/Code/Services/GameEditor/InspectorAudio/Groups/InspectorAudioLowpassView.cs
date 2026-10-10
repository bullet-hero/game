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
    public class InspectorAudioLowpassView : InspectorAudioEffectGroupView<OpLevelAudioTrackLowpass, AudioLowpass>
    {
        // Hint keys are whole literals (LocalizationKeyAudit); the effect WINDOW key is in
        // EditorScreen.uxml. Public and static so InspectorAudioSpecsTests can check each Default.
        public static readonly FieldSpec[] Specs =
        {
            new FieldSpec("Cutoff Freq", AudioRules.Lowpass.CutoffFreq_Min, AudioRules.Lowpass.CutoffFreq_Max,
                AudioRules.Lowpass.CutoffFreq_Default, "hint_editor_inspector-audio_lowpass-cutoff-freq",
                v => v.CutoffFreq, (v, f) => v.CutoffFreq = f),
        };

        public InspectorAudioLowpassView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "audio-effect-lowpass-foldout", "Lowpass", settings, editor, operationPool, gameData, loc,
                effects => effects.Lowpass,
                Specs)
        {
        }
    }
}
