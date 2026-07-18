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
    public class InspectorAudioReverbView : InspectorAudioEffectGroupView<OpLevelAudioTrackReverb, AudioReverb>
    {
        public InspectorAudioReverbView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "audio-effect-reverb-foldout", "Reverb", settings, editor, operationPool, gameData,
                effects => effects.Reverb,
                new[]
                {
                    new FieldSpec("Dry Level", AudioRules.Reverb.DryLevel_Min, AudioRules.Reverb.DryLevel_Max,
                        v => v.DryLevel, (v, f) => v.DryLevel = f),
                    new FieldSpec("Room", AudioRules.Reverb.Room_Min, AudioRules.Reverb.Room_Max,
                        v => v.Room, (v, f) => v.Room = f),
                    new FieldSpec("Room HF", AudioRules.Reverb.RoomHF_Min, AudioRules.Reverb.RoomHF_Max,
                        v => v.RoomHF, (v, f) => v.RoomHF = f),
                    new FieldSpec("Room LF", AudioRules.Reverb.RoomLF_Min, AudioRules.Reverb.RoomLF_Max,
                        v => v.RoomLF, (v, f) => v.RoomLF = f),
                    new FieldSpec("Decay Time", AudioRules.Reverb.DecayTime_Min, AudioRules.Reverb.DecayTime_Max,
                        v => v.DecayTime, (v, f) => v.DecayTime = f),
                    new FieldSpec("Decay HF Ratio", AudioRules.Reverb.DecayHFRatio_Min, AudioRules.Reverb.DecayHFRatio_Max,
                        v => v.DecayHFRatio, (v, f) => v.DecayHFRatio = f),
                    new FieldSpec("Reflections", AudioRules.Reverb.Reflections_Min, AudioRules.Reverb.Reflections_Max,
                        v => v.Reflections, (v, f) => v.Reflections = f),
                    new FieldSpec("Reflect Delay", AudioRules.Reverb.ReflectDelay_Min, AudioRules.Reverb.ReflectDelay_Max,
                        v => v.ReflectDelay, (v, f) => v.ReflectDelay = f),
                    new FieldSpec("Reverb", AudioRules.Reverb.Reverb_Min, AudioRules.Reverb.Reverb_Max,
                        v => v.Reverb, (v, f) => v.Reverb = f),
                    new FieldSpec("Reverb Delay", AudioRules.Reverb.ReverbDelay_Min, AudioRules.Reverb.ReverbDelay_Max,
                        v => v.ReverbDelay, (v, f) => v.ReverbDelay = f),
                    new FieldSpec("Diffusion", AudioRules.Reverb.Diffusion_Min, AudioRules.Reverb.Diffusion_Max,
                        v => v.Diffusion, (v, f) => v.Diffusion = f),
                    new FieldSpec("Density", AudioRules.Reverb.Density_Min, AudioRules.Reverb.Density_Max,
                        v => v.Density, (v, f) => v.Density = f),
                    new FieldSpec("HF Reference", AudioRules.Reverb.HFReference_Min, AudioRules.Reverb.HFReference_Max,
                        v => v.HFReference, (v, f) => v.HFReference = f),
                    new FieldSpec("LF Reference", AudioRules.Reverb.LFReference_Min, AudioRules.Reverb.LFReference_Max,
                        v => v.LFReference, (v, f) => v.LFReference = f),
                })
        {
        }
    }
}
