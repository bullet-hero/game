using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorKeyFontSizeView : InspectorKeyValueTrackView<IFloat, FloatKey, FloatValueView>
    {
        public InspectorKeyFontSizeView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "keyframe-fontsize-foldout",
                new FloatValueView(settings.FloatValueViewTemplate, settings.DirtyFieldDelay),
                typeof(OpKeyTextFontSizeValue), editor, operationPool, gameData, Names.FontSize) { }

        protected override List<FloatKey> GetKeyframes(RectObject obj) => ((TextObject)obj).FontSizes;
        protected override IFloat ExtractValue(FloatKey keyframe) => keyframe.Value;
        protected override FloatKey BuildKeyframe(IFloat value, int frame, EaseType ease) => new(value, frame, ease);
    }
}
