using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.GameEditor;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using System.Collections.Generic;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorKeyAnchorMinView : InspectorKeyValueTrackView<IVector2, AlignmentKey, AlignmentValueView>
    {
        public InspectorKeyAnchorMinView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText text)
            : base(root, "keyframe-anchormin-foldout",
                new AlignmentValueView(settings.Templates.AlignmentValueView, settings.Templates.Vector2ValueView, settings.Templates.AlignmentPresetsView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, text, ValueRange.Of(ValueRules.MinAlignment, ValueRules.MaxAlignment), "AnchorMin"),
                typeof(OpKeyAnchorMinValue), editor, operationPool, gameData, ModificationFields.AnchorsMin, text) { }

        protected override List<AlignmentKey> GetKeyframes(RectObject obj) => obj.AnchorsMin;
        protected override IVector2 ExtractValue(AlignmentKey keyframe) => keyframe.Value;
        protected override AlignmentKey BuildKeyframe(IVector2 value, int frame, EaseType ease) => new(value, frame, ease);
    }
}
