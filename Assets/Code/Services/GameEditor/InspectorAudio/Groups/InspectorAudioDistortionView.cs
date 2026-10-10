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
    public class InspectorAudioDistortionView : InspectorAudioEffectGroupView<OpLevelAudioTrackDistortion, AudioDistortion>
    {
        // Hint keys are whole literals (LocalizationKeyAudit); the effect WINDOW key is in
        // EditorScreen.uxml. Public and static so InspectorAudioSpecsTests can check each Default.
        public static readonly FieldSpec[] Specs =
        {
            new FieldSpec("Level", AudioRules.Distortion.Level_Min, AudioRules.Distortion.Level_Max,
                AudioRules.Distortion.Level_Default, "hint_editor_inspector-audio_distortion-level",
                v => v.Level, (v, f) => v.Level = f),
        };

        public InspectorAudioDistortionView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "audio-effect-distortion-foldout", "Distortion", settings, editor, operationPool, gameData, loc,
                effects => effects.Distortion,
                Specs)
        {
        }
    }
}
