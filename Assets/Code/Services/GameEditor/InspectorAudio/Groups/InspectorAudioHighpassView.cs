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
        // Every hint key is spelled as a whole literal so LocalizationKeyAudit can see it;
        // the effect's own WINDOW key is authored in EditorScreen.uxml instead, since only
        // the UXML scan asks for a header/body pair. Public and static so
        // InspectorAudioSpecsTests can check each Default against the SDK without a panel -
        // the view itself needs a LevelEditor and is out of EditMode's reach.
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
