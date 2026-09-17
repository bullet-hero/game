using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Rules;
using BH.Services.Shared;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorKeyFillmentView : InspectorKeyTextEffectTrackView<FillmentKey, TextFillDirection>
    {
        public InspectorKeyFillmentView(VisualElement root, LevelEditor editor,
            OperationPool operationPool, GameData gameData, ILocalizedText loc)
            : base(root, "keyframe-fillment-foldout", "field_common_written", "field_common_direction",
                TextRules.MinFillment, TextRules.MaxFillment,
                typeof(OpKeyTextFillmentValue), editor, operationPool, gameData,
                ModificationFields.Fillments, loc) { }

        protected override List<FillmentKey> GetKeyframes(RectObject obj) => ((TextObject)obj).Fillments;
        protected override float ExtractValue(FillmentKey keyframe) => keyframe.Value;
        protected override TextFillDirection ExtractMode(FillmentKey keyframe) => keyframe.Direction;

        protected override FillmentKey BuildKeyframe(float value, TextFillDirection mode, int frame, EaseType ease)
            => new(value, frame, mode, ease);
    }
}
