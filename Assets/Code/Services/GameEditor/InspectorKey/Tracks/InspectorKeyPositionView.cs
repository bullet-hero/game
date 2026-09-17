using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorKeyPositionView : InspectorKeyValueTrackView<IVector2, PosKey, Vector2ValueView>
    {
        public InspectorKeyPositionView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText text)
            : base(root, "keyframe-position-foldout",
                new Vector2ValueView(settings.Templates.Vector2ValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, text,
                    ValueRange.Of(ValueRules.MinPos, ValueRules.MaxPos), "Position"),
                typeof(OpKeyPositionValue), editor, operationPool, gameData, ModificationFields.Positions, text) { }

        protected override List<PosKey> GetKeyframes(RectObject obj) => obj.Positions;
        protected override IVector2 ExtractValue(PosKey keyframe) => keyframe.Pos;
        protected override PosKey BuildKeyframe(IVector2 value, int frame, EaseType ease) => new(value, frame, ease);
    }
}
