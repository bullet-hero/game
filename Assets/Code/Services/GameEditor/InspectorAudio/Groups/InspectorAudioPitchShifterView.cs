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
    public class InspectorAudioPitchShifterView : InspectorAudioEffectGroupView<OpLevelAudioTrackPitchShifter, AudioPitchShifter>
    {
        // Every hint key is spelled as a whole literal so LocalizationKeyAudit can see it;
        // the effect's own WINDOW key is authored in EditorScreen.uxml instead, since only
        // the UXML scan asks for a header/body pair. Public and static so
        // InspectorAudioSpecsTests can check each Default against the SDK without a panel -
        // the view itself needs a LevelEditor and is out of EditMode's reach.
        public static readonly FieldSpec[] Specs =
        {
            new FieldSpec("Pitch", AudioRules.PitchShifter.Pitch_Min, AudioRules.PitchShifter.Pitch_Max,
                AudioRules.PitchShifter.Pitch_Default, "hint_editor_inspector-audio_pitch-shifter-pitch",
                v => v.Pitch, (v, f) => v.Pitch = f),
            new FieldSpec("FFT Size", AudioRules.PitchShifter.FFTSize_Min, AudioRules.PitchShifter.FFTSize_Max,
                AudioRules.PitchShifter.FFTSize_Default, "hint_editor_inspector-audio_pitch-shifter-fft-size",
                v => v.FFTSize, (v, f) => v.FFTSize = f),
            new FieldSpec("Overlap", AudioRules.PitchShifter.Overlap_Min, AudioRules.PitchShifter.Overlap_Max,
                AudioRules.PitchShifter.Overlap_Default, "hint_editor_inspector-audio_pitch-shifter-overlap",
                v => v.Overlap, (v, f) => v.Overlap = f),
            new FieldSpec("Max Channels", AudioRules.PitchShifter.MaxChannels_Min, AudioRules.PitchShifter.MaxChannels_Max,
                AudioRules.PitchShifter.MaxChannels_Default, "hint_editor_inspector-audio_pitch-shifter-max-channels",
                v => v.MaxChannels, (v, f) => v.MaxChannels = f),
        };

        public InspectorAudioPitchShifterView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "audio-effect-pitchshifter-foldout", "Pitch Shifter", settings, editor, operationPool, gameData, loc,
                effects => effects.PitchShifter,
                Specs)
        {
        }
    }
}
