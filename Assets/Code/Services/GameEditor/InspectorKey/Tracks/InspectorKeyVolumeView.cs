using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.GameEditor;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using System.Collections.Generic;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorKeyVolumeView : InspectorAudioKeyValueTrackView<IFloat, FloatKey, FloatValueView>
    {
        public InspectorKeyVolumeView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText text)
            : base(root, "keyframe-volume-foldout",
                new FloatValueView(settings.Templates.FloatValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, text, ValueRange.Of(AudioRules.MinVolume, AudioRules.MaxVolume), "Volume"),
                typeof(OpKeyVolumeValue), editor, operationPool, gameData)
        {
        }

        protected override List<FloatKey> GetKeyframes(LevelTrack track) => track.Effects.Volumes;
        protected override IFloat ExtractValue(FloatKey keyframe) => keyframe.Value;
        protected override FloatKey BuildKeyframe(IFloat value, int frame, EaseType ease) => new(value, frame, ease);
    }
}
