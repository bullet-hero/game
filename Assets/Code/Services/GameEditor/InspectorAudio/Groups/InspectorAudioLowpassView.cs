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
    public class InspectorAudioLowpassView : InspectorAudioEffectGroupView<OpLevelAudioTrackLowpass, AudioLowpass>
    {
        public InspectorAudioLowpassView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "audio-effect-lowpass-foldout", "Lowpass", settings, editor, operationPool, gameData,
                effects => effects.Lowpass,
                new[]
                {
                    new FieldSpec("Cutoff Freq", AudioRules.Lowpass.CutoffFreq_Min, AudioRules.Lowpass.CutoffFreq_Max,
                        v => v.CutoffFreq, (v, f) => v.CutoffFreq = f),
                })
        {
        }
    }
}
