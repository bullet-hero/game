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
    public class InspectorAudioReverbView : InspectorAudioEffectGroupView<OpLevelAudioTrackReverb, AudioReverb>
    {
        // Every hint key is spelled as a whole literal so LocalizationKeyAudit can see it;
        // the effect's own WINDOW key is authored in EditorScreen.uxml instead, since only
        // the UXML scan asks for a header/body pair. Public and static so
        // InspectorAudioSpecsTests can check each Default against the SDK without a panel -
        // the view itself needs a LevelEditor and is out of EditMode's reach.
        public static readonly FieldSpec[] Specs =
        {
            new FieldSpec("Dry Level", AudioRules.Reverb.DryLevel_Min, AudioRules.Reverb.DryLevel_Max,
                AudioRules.Reverb.DryLevel_Default, "hint_editor_inspector-audio_reverb-dry-level",
                v => v.DryLevel, (v, f) => v.DryLevel = f),
            new FieldSpec("Room", AudioRules.Reverb.Room_Min, AudioRules.Reverb.Room_Max,
                AudioRules.Reverb.Room_Default, "hint_editor_inspector-audio_reverb-room",
                v => v.Room, (v, f) => v.Room = f),
            new FieldSpec("Room HF", AudioRules.Reverb.RoomHF_Min, AudioRules.Reverb.RoomHF_Max,
                AudioRules.Reverb.RoomHF_Default, "hint_editor_inspector-audio_reverb-room-hf",
                v => v.RoomHF, (v, f) => v.RoomHF = f),
            new FieldSpec("Room LF", AudioRules.Reverb.RoomLF_Min, AudioRules.Reverb.RoomLF_Max,
                AudioRules.Reverb.RoomLF_Default, "hint_editor_inspector-audio_reverb-room-lf",
                v => v.RoomLF, (v, f) => v.RoomLF = f),
            new FieldSpec("Decay Time", AudioRules.Reverb.DecayTime_Min, AudioRules.Reverb.DecayTime_Max,
                AudioRules.Reverb.DecayTime_Default, "hint_editor_inspector-audio_reverb-decay-time",
                v => v.DecayTime, (v, f) => v.DecayTime = f),
            new FieldSpec("Decay HF Ratio", AudioRules.Reverb.DecayHFRatio_Min, AudioRules.Reverb.DecayHFRatio_Max,
                AudioRules.Reverb.DecayHFRatio_Default, "hint_editor_inspector-audio_reverb-decay-hf-ratio",
                v => v.DecayHFRatio, (v, f) => v.DecayHFRatio = f),
            new FieldSpec("Reflections", AudioRules.Reverb.Reflections_Min, AudioRules.Reverb.Reflections_Max,
                AudioRules.Reverb.Reflections_Default, "hint_editor_inspector-audio_reverb-reflections",
                v => v.Reflections, (v, f) => v.Reflections = f),
            new FieldSpec("Reflect Delay", AudioRules.Reverb.ReflectDelay_Min, AudioRules.Reverb.ReflectDelay_Max,
                AudioRules.Reverb.ReflectDelay_Default, "hint_editor_inspector-audio_reverb-reflect-delay",
                v => v.ReflectDelay, (v, f) => v.ReflectDelay = f),
            new FieldSpec("Reverb", AudioRules.Reverb.Reverb_Min, AudioRules.Reverb.Reverb_Max,
                AudioRules.Reverb.Reverb_Default, "hint_editor_inspector-audio_reverb-reverb",
                v => v.Reverb, (v, f) => v.Reverb = f),
            new FieldSpec("Reverb Delay", AudioRules.Reverb.ReverbDelay_Min, AudioRules.Reverb.ReverbDelay_Max,
                AudioRules.Reverb.ReverbDelay_Default, "hint_editor_inspector-audio_reverb-reverb-delay",
                v => v.ReverbDelay, (v, f) => v.ReverbDelay = f),
            new FieldSpec("Diffusion", AudioRules.Reverb.Diffusion_Min, AudioRules.Reverb.Diffusion_Max,
                AudioRules.Reverb.Diffusion_Default, "hint_editor_inspector-audio_reverb-diffusion",
                v => v.Diffusion, (v, f) => v.Diffusion = f),
            new FieldSpec("Density", AudioRules.Reverb.Density_Min, AudioRules.Reverb.Density_Max,
                AudioRules.Reverb.Density_Default, "hint_editor_inspector-audio_reverb-density",
                v => v.Density, (v, f) => v.Density = f),
            new FieldSpec("HF Reference", AudioRules.Reverb.HFReference_Min, AudioRules.Reverb.HFReference_Max,
                AudioRules.Reverb.HFReference_Default, "hint_editor_inspector-audio_reverb-hf-reference",
                v => v.HFReference, (v, f) => v.HFReference = f),
            new FieldSpec("LF Reference", AudioRules.Reverb.LFReference_Min, AudioRules.Reverb.LFReference_Max,
                AudioRules.Reverb.LFReference_Default, "hint_editor_inspector-audio_reverb-lf-reference",
                v => v.LFReference, (v, f) => v.LFReference = f),
        };

        public InspectorAudioReverbView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "audio-effect-reverb-foldout", "Reverb", settings, editor, operationPool, gameData, loc,
                effects => effects.Reverb,
                Specs)
        {
        }
    }
}
