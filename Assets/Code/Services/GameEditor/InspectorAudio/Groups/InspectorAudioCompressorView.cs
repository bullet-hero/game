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
    public class InspectorAudioCompressorView : InspectorAudioEffectGroupView<OpLevelAudioTrackCompressor, AudioCompressor>
    {
        public InspectorAudioCompressorView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "audio-effect-compressor-foldout", "Compressor", settings, editor, operationPool, gameData,
                effects => effects.Compressor,
                new[]
                {
                    new FieldSpec("Threshold", AudioRules.Compressor.Threshold_Min, AudioRules.Compressor.Threshold_Max,
                        v => v.Threshold, (v, f) => v.Threshold = f),
                    new FieldSpec("Attack", AudioRules.Compressor.Attack_Min, AudioRules.Compressor.Attack_Max,
                        v => v.Attack, (v, f) => v.Attack = f),
                    new FieldSpec("Release", AudioRules.Compressor.Release_Min, AudioRules.Compressor.Release_Max,
                        v => v.Release, (v, f) => v.Release = f),
                    new FieldSpec("Make Up Gain", AudioRules.Compressor.MakeUpGain_Min, AudioRules.Compressor.MakeUpGain_Max,
                        v => v.MakeUpGain, (v, f) => v.MakeUpGain = f),
                })
        {
        }
    }
}
