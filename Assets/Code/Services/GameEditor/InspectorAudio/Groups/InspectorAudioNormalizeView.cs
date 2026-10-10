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
    public class InspectorAudioNormalizeView : InspectorAudioEffectGroupView<OpLevelAudioTrackNormalize, AudioNormalize>
    {
        // Hint keys are whole literals (LocalizationKeyAudit); the effect WINDOW key is in
        // EditorScreen.uxml. Public and static so InspectorAudioSpecsTests can check each Default.
        public static readonly FieldSpec[] Specs =
        {
            new FieldSpec("Fade In Time", AudioRules.Normalize.FadeInTime_Min, AudioRules.Normalize.FadeInTime_Max,
                AudioRules.Normalize.FadeInTime_Default, "hint_editor_inspector-audio_normalize-fade-in-time",
                v => v.FadeInTime, (v, f) => v.FadeInTime = f),
            new FieldSpec("Lowest Volume", AudioRules.Normalize.LowestVolume_Min, AudioRules.Normalize.LowestVolume_Max,
                AudioRules.Normalize.LowestVolume_Default, "hint_editor_inspector-audio_normalize-lowest-volume",
                v => v.LowestVolume, (v, f) => v.LowestVolume = f),
            new FieldSpec("Maximum Amp", AudioRules.Normalize.MaximumAmp_Min, AudioRules.Normalize.MaximumAmp_Max,
                AudioRules.Normalize.MaximumAmp_Default, "hint_editor_inspector-audio_normalize-maximum-amp",
                v => v.MaxAmp, (v, f) => v.MaxAmp = f),
        };

        public InspectorAudioNormalizeView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "audio-effect-normalize-foldout", "Normalize", settings, editor, operationPool, gameData, loc,
                effects => effects.Normalize,
                Specs)
        {
        }
    }
}
