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
    public class InspectorAudioHighpassView : InspectorAudioEffectGroupView<OpLevelAudioTrackHighpass, AudioHighpass>
    {
        public InspectorAudioHighpassView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "audio-effect-highpass-foldout", "Highpass", settings, editor, operationPool, gameData,
                effects => effects.Highpass,
                new[]
                {
                    new FieldSpec("Cutoff Freq", AudioRules.Highpass.CutoffFreq_Min, AudioRules.Highpass.CutoffFreq_Max,
                        v => v.CutoffFreq, (v, f) => v.CutoffFreq = f),
                })
        {
        }
    }
}
