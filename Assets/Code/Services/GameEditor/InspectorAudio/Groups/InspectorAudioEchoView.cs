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
    public class InspectorAudioEchoView : InspectorAudioEffectGroupView<OpLevelAudioTrackEcho, AudioEcho>
    {
        // Every hint key is spelled as a whole literal so LocalizationKeyAudit can see it;
        // the effect's own WINDOW key is authored in EditorScreen.uxml instead, since only
        // the UXML scan asks for a header/body pair. Public and static so
        // InspectorAudioSpecsTests can check each Default against the SDK without a panel -
        // the view itself needs a LevelEditor and is out of EditMode's reach.
        public static readonly FieldSpec[] Specs =
        {
            new FieldSpec("Delay", AudioRules.Echo.Delay_Min, AudioRules.Echo.Delay_Max,
                AudioRules.Echo.Delay_Default, "hint_editor_inspector-audio_echo-delay",
                v => v.Delay, (v, f) => v.Delay = f),
            new FieldSpec("Decay", AudioRules.Echo.Decay_Min, AudioRules.Echo.Decay_Max,
                AudioRules.Echo.Decay_Default, "hint_editor_inspector-audio_echo-decay",
                v => v.Decay, (v, f) => v.Decay = f),
            new FieldSpec("Max Channels", AudioRules.Echo.MaxChannels_Min, AudioRules.Echo.MaxChannels_Max,
                AudioRules.Echo.MaxChannels_Default, "hint_editor_inspector-audio_echo-max-channels",
                v => v.MaxChannels, (v, f) => v.MaxChannels = f),
            new FieldSpec("Dry Mix", AudioRules.Echo.DryMix_Min, AudioRules.Echo.DryMix_Max,
                AudioRules.Echo.DryMix_Default, "hint_editor_inspector-audio_echo-dry-mix",
                v => v.DryMix, (v, f) => v.DryMix = f),
            new FieldSpec("Wet Mix", AudioRules.Echo.WetMix_Min, AudioRules.Echo.WetMix_Max,
                AudioRules.Echo.WetMix_Default, "hint_editor_inspector-audio_echo-wet-mix",
                v => v.WetMix, (v, f) => v.WetMix = f),
        };

        public InspectorAudioEchoView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "audio-effect-echo-foldout", "Echo", settings, editor, operationPool, gameData, loc,
                effects => effects.Echo,
                Specs)
        {
        }
    }
}
