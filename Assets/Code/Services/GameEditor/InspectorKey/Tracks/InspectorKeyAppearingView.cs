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

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorKeyAppearingView : InspectorKeyTextEffectTrackView<AppearingKey, TextAppearingMode>
    {
        public InspectorKeyAppearingView(VisualElement root, LevelEditor editor,
            OperationPool operationPool, GameData gameData)
            : base(root, "keyframe-appearing-foldout", "Hidden", "Mode",
                TextRules.MinAppearing, TextRules.MaxAppearing,
                typeof(OpKeyTextAppearingValue), editor, operationPool, gameData, ModificationFields.Appearings) { }

        protected override List<AppearingKey> GetKeyframes(RectObject obj) => ((TextObject)obj).Appearings;
        protected override float ExtractValue(AppearingKey keyframe) => keyframe.Value;
        protected override TextAppearingMode ExtractMode(AppearingKey keyframe) => keyframe.Mode;

        protected override AppearingKey BuildKeyframe(float value, TextAppearingMode mode, int frame, EaseType ease)
            => new(value, frame, mode, ease);
    }
}
