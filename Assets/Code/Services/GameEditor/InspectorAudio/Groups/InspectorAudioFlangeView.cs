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
    public class InspectorAudioFlangeView : InspectorAudioEffectGroupView<OpLevelAudioTrackFlange, AudioFlange>
    {
        // Hint keys are whole literals (LocalizationKeyAudit); the effect WINDOW key is in
        // EditorScreen.uxml. Public and static so InspectorAudioSpecsTests can check each Default.
        public static readonly FieldSpec[] Specs =
        {
            new FieldSpec("Dry Mix", AudioRules.Flange.DryMix_Min, AudioRules.Flange.DryMix_Max,
                AudioRules.Flange.DryMix_Default, "hint_editor_inspector-audio_flange-dry-mix",
                v => v.DryMix, (v, f) => v.DryMix = f),
            new FieldSpec("Wet Mix", AudioRules.Flange.WetMix_Min, AudioRules.Flange.WetMix_Max,
                AudioRules.Flange.WetMix_Default, "hint_editor_inspector-audio_flange-wet-mix",
                v => v.WetMix, (v, f) => v.WetMix = f),
            new FieldSpec("Depth", AudioRules.Flange.Depth_Min, AudioRules.Flange.Depth_Max,
                AudioRules.Flange.Depth_Default, "hint_editor_inspector-audio_flange-depth",
                v => v.Depth, (v, f) => v.Depth = f),
            new FieldSpec("Rate", AudioRules.Flange.Rate_Min, AudioRules.Flange.Rate_Max,
                AudioRules.Flange.Rate_Default, "hint_editor_inspector-audio_flange-rate",
                v => v.Rate, (v, f) => v.Rate = f),
        };

        public InspectorAudioFlangeView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "audio-effect-flange-foldout", "Flange", settings, editor, operationPool, gameData, loc,
                effects => effects.Flange,
                Specs)
        {
        }
    }
}
