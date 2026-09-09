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
        // Every hint key is spelled as a whole literal so LocalizationKeyAudit can see it;
        // the effect's own WINDOW key is authored in EditorScreen.uxml instead, since only
        // the UXML scan asks for a header/body pair. Public and static so
        // InspectorAudioSpecsTests can check each Default against the SDK without a panel -
        // the view itself needs a LevelEditor and is out of EditMode's reach.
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
