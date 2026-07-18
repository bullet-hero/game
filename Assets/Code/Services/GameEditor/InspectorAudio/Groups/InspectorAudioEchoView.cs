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
    public class InspectorAudioEchoView : InspectorAudioEffectGroupView<OpLevelAudioTrackEcho, AudioEcho>
    {
        public InspectorAudioEchoView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "audio-effect-echo-foldout", "Echo", settings, editor, operationPool, gameData,
                effects => effects.Echo,
                new[]
                {
                    new FieldSpec("Delay", AudioRules.Echo.Delay_Min, AudioRules.Echo.Delay_Max,
                        v => v.Delay, (v, f) => v.Delay = f),
                    new FieldSpec("Decay", AudioRules.Echo.Decay_Min, AudioRules.Echo.Decay_Max,
                        v => v.Decay, (v, f) => v.Decay = f),
                    new FieldSpec("Max Channels", AudioRules.Echo.MaxChannels_Min, AudioRules.Echo.MaxChannels_Max,
                        v => v.MaxChannels, (v, f) => v.MaxChannels = f),
                    new FieldSpec("Dry Mix", AudioRules.Echo.DryMix_Min, AudioRules.Echo.DryMix_Max,
                        v => v.DryMix, (v, f) => v.DryMix = f),
                    new FieldSpec("Wet Mix", AudioRules.Echo.WetMix_Min, AudioRules.Echo.WetMix_Max,
                        v => v.WetMix, (v, f) => v.WetMix = f),
                })
        {
        }
    }
}
