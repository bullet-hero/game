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
    public class InspectorAudioChorusView : InspectorAudioEffectGroupView<OpLevelAudioTrackChorus, AudioChorus>
    {
        // Every hint key is spelled as a whole literal so LocalizationKeyAudit can see it;
        // the effect's own WINDOW key is authored in EditorScreen.uxml instead, since only
        // the UXML scan asks for a header/body pair. Public and static so
        // InspectorAudioSpecsTests can check each Default against the SDK without a panel -
        // the view itself needs a LevelEditor and is out of EditMode's reach.
        public static readonly FieldSpec[] Specs =
        {
            new FieldSpec("Dry Mix", AudioRules.Chorus.DryMix_Min, AudioRules.Chorus.DryMix_Max,
                AudioRules.Chorus.DryMix_Default, "hint_editor_inspector-audio_chorus-dry-mix",
                v => v.DryMix, (v, f) => v.DryMix = f),
            new FieldSpec("Wet Mix Tap 1", AudioRules.Chorus.WetMixTap1_Min, AudioRules.Chorus.WetMixTap1_Max,
                AudioRules.Chorus.WetMixTap1_Default, "hint_editor_inspector-audio_chorus-wet-mix-tap-1",
                v => v.WetMixTap1, (v, f) => v.WetMixTap1 = f),
            new FieldSpec("Wet Mix Tap 2", AudioRules.Chorus.WetMixTap2_Min, AudioRules.Chorus.WetMixTap2_Max,
                AudioRules.Chorus.WetMixTap2_Default, "hint_editor_inspector-audio_chorus-wet-mix-tap-2",
                v => v.WetMixTap2, (v, f) => v.WetMixTap2 = f),
            new FieldSpec("Wet Mix Tap 3", AudioRules.Chorus.WetMixTap3_Min, AudioRules.Chorus.WetMixTap3_Max,
                AudioRules.Chorus.WetMixTap3_Default, "hint_editor_inspector-audio_chorus-wet-mix-tap-3",
                v => v.WetMixTap3, (v, f) => v.WetMixTap3 = f),
            new FieldSpec("Delay", AudioRules.Chorus.Delay_Min, AudioRules.Chorus.Delay_Max,
                AudioRules.Chorus.Delay_Default, "hint_editor_inspector-audio_chorus-delay",
                v => v.Delay, (v, f) => v.Delay = f),
            new FieldSpec("Rate", AudioRules.Chorus.Rate_Min, AudioRules.Chorus.Rate_Max,
                AudioRules.Chorus.Rate_Default, "hint_editor_inspector-audio_chorus-rate",
                v => v.Rate, (v, f) => v.Rate = f),
            new FieldSpec("Depth", AudioRules.Chorus.Depth_Min, AudioRules.Chorus.Depth_Max,
                AudioRules.Chorus.Depth_Default, "hint_editor_inspector-audio_chorus-depth",
                v => v.Depth, (v, f) => v.Depth = f),
            new FieldSpec("Feedback", AudioRules.Chorus.Feedback_Min, AudioRules.Chorus.Feedback_Max,
                AudioRules.Chorus.Feedback_Default, "hint_editor_inspector-audio_chorus-feedback",
                v => v.Feedback, (v, f) => v.Feedback = f),
        };

        public InspectorAudioChorusView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "audio-effect-chorus-foldout", "Chorus", settings, editor, operationPool, gameData, loc,
                effects => effects.Chorus,
                Specs)
        {
        }
    }
}
