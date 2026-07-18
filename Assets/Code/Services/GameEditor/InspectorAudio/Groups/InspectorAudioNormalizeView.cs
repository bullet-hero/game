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
    public class InspectorAudioNormalizeView : InspectorAudioEffectGroupView<OpLevelAudioTrackNormalize, AudioNormalize>
    {
        public InspectorAudioNormalizeView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "audio-effect-normalize-foldout", "Normalize", settings, editor, operationPool, gameData,
                effects => effects.Normalize,
                new[]
                {
                    new FieldSpec("Fade In Time", AudioRules.Normalize.FadeInTime_Min, AudioRules.Normalize.FadeInTime_Max,
                        v => v.FadeInTime, (v, f) => v.FadeInTime = f),
                    new FieldSpec("Lowest Volume", AudioRules.Normalize.LowestVolume_Min, AudioRules.Normalize.LowestVolume_Max,
                        v => v.LowestVolume, (v, f) => v.LowestVolume = f),
                    new FieldSpec("Maximum Amp", AudioRules.Normalize.MaximumAmp_Min, AudioRules.Normalize.MaximumAmp_Max,
                        v => v.MaximumAmp, (v, f) => v.MaximumAmp = f),
                })
        {
        }
    }
}
