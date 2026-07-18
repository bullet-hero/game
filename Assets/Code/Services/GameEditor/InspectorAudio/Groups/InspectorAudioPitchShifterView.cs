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
    public class InspectorAudioPitchShifterView : InspectorAudioEffectGroupView<OpLevelAudioTrackPitchShifter, AudioPitchShifter>
    {
        public InspectorAudioPitchShifterView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "audio-effect-pitchshifter-foldout", "Pitch Shifter", settings, editor, operationPool, gameData,
                effects => effects.PitchShifter,
                new[]
                {
                    new FieldSpec("Pitch", AudioRules.PitchShifter.Pitch_Min, AudioRules.PitchShifter.Pitch_Max,
                        v => v.Pitch, (v, f) => v.Pitch = f),
                    new FieldSpec("FFT Size", AudioRules.PitchShifter.FFTSize_Min, AudioRules.PitchShifter.FFTSize_Max,
                        v => v.FFTSize, (v, f) => v.FFTSize = f),
                    new FieldSpec("Overlap", AudioRules.PitchShifter.Overlap_Min, AudioRules.PitchShifter.Overlap_Max,
                        v => v.Overlap, (v, f) => v.Overlap = f),
                    new FieldSpec("Max Channels", AudioRules.PitchShifter.MaxChannels_Min, AudioRules.PitchShifter.MaxChannels_Max,
                        v => v.MaxChannels, (v, f) => v.MaxChannels = f),
                })
        {
        }
    }
}
