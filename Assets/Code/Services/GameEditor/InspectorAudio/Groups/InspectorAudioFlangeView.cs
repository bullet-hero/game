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
    public class InspectorAudioFlangeView : InspectorAudioEffectGroupView<OpLevelAudioTrackFlange, AudioFlange>
    {
        public InspectorAudioFlangeView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "audio-effect-flange-foldout", "Flange", settings, editor, operationPool, gameData,
                effects => effects.Flange,
                new[]
                {
                    new FieldSpec("Dry Mix", AudioRules.Flange.DryMix_Min, AudioRules.Flange.DryMix_Max,
                        v => v.DryMix, (v, f) => v.DryMix = f),
                    new FieldSpec("Wet Mix", AudioRules.Flange.WetMix_Min, AudioRules.Flange.WetMix_Max,
                        v => v.WetMix, (v, f) => v.WetMix = f),
                    new FieldSpec("Depth", AudioRules.Flange.Depth_Min, AudioRules.Flange.Depth_Max,
                        v => v.Depth, (v, f) => v.Depth = f),
                    new FieldSpec("Rate", AudioRules.Flange.Rate_Min, AudioRules.Flange.Rate_Max,
                        v => v.Rate, (v, f) => v.Rate = f),
                })
        {
        }
    }
}
