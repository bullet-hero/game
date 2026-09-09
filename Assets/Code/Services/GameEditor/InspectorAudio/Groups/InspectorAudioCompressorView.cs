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
    public class InspectorAudioCompressorView : InspectorAudioEffectGroupView<OpLevelAudioTrackCompressor, AudioCompressor>
    {
        // Every hint key is spelled as a whole literal so LocalizationKeyAudit can see it;
        // the effect's own WINDOW key is authored in EditorScreen.uxml instead, since only
        // the UXML scan asks for a header/body pair. Public and static so
        // InspectorAudioSpecsTests can check each Default against the SDK without a panel -
        // the view itself needs a LevelEditor and is out of EditMode's reach.
        public static readonly FieldSpec[] Specs =
        {
            new FieldSpec("Threshold", AudioRules.Compressor.Threshold_Min, AudioRules.Compressor.Threshold_Max,
                AudioRules.Compressor.Threshold_Default, "hint_editor_inspector-audio_compressor-threshold",
                v => v.Threshold, (v, f) => v.Threshold = f),
            new FieldSpec("Attack", AudioRules.Compressor.Attack_Min, AudioRules.Compressor.Attack_Max,
                AudioRules.Compressor.Attack_Default, "hint_editor_inspector-audio_compressor-attack",
                v => v.Attack, (v, f) => v.Attack = f),
            new FieldSpec("Release", AudioRules.Compressor.Release_Min, AudioRules.Compressor.Release_Max,
                AudioRules.Compressor.Release_Default, "hint_editor_inspector-audio_compressor-release",
                v => v.Release, (v, f) => v.Release = f),
            new FieldSpec("Make Up Gain", AudioRules.Compressor.MakeUpGain_Min, AudioRules.Compressor.MakeUpGain_Max,
                AudioRules.Compressor.MakeUpGain_Default, "hint_editor_inspector-audio_compressor-make-up-gain",
                v => v.MakeUpGain, (v, f) => v.MakeUpGain = f),
        };

        public InspectorAudioCompressorView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "audio-effect-compressor-foldout", "Compressor", settings, editor, operationPool, gameData, loc,
                effects => effects.Compressor,
                Specs)
        {
        }
    }
}
