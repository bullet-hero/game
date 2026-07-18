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
    public class InspectorAudioDistortionView : InspectorAudioEffectGroupView<OpLevelAudioTrackDistortion, AudioDistortion>
    {
        public InspectorAudioDistortionView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "audio-effect-distortion-foldout", "Distortion", settings, editor, operationPool, gameData,
                effects => effects.Distortion,
                new[]
                {
                    new FieldSpec("Level", AudioRules.Distortion.Level_Min, AudioRules.Distortion.Level_Max,
                        v => v.Level, (v, f) => v.Level = f),
                })
        {
        }
    }
}
