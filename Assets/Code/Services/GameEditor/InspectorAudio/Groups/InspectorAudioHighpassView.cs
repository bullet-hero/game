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
    public class InspectorAudioHighpassView : InspectorAudioEffectGroupView<OpLevelAudioTrackHighpass, AudioHighpass>
    {
        // Hint keys are whole literals (LocalizationKeyAudit); the effect WINDOW key is in
        // EditorScreen.uxml. Public and static so InspectorAudioSpecsTests can check each Default.
        public static readonly FieldSpec[] Specs =
        {
            new FieldSpec("Cutoff Freq", AudioRules.Highpass.CutoffFreq_Min, AudioRules.Highpass.CutoffFreq_Max,
                AudioRules.Highpass.CutoffFreq_Default, "hint_editor_inspector-audio_highpass-cutoff-freq",
                v => v.CutoffFreq, (v, f) => v.CutoffFreq = f),
        };

        public InspectorAudioHighpassView(VisualElement root, EditorSettings settings, LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "audio-effect-highpass-foldout", "Highpass", settings, editor, operationPool, gameData, loc,
                effects => effects.Highpass,
                Specs)
        {
        }
    }
}
