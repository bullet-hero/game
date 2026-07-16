using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorKeyRotationView : InspectorKeyValueTrackView<IFloat, AngleKey, FloatValueView>
    {
        public InspectorKeyRotationView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "keyframe-rotation-foldout",
                new FloatValueView(settings.FloatValueViewTemplate, settings.DirtyFieldDelay),
                typeof(OpKeyRotationValue), editor, operationPool, gameData) { }

        protected override List<AngleKey> GetKeyframes(RectObject obj) => obj.Rotations;
        protected override IFloat ExtractValue(AngleKey keyframe) => keyframe.Angle;
        protected override AngleKey BuildKeyframe(IFloat value, int frame, EaseType ease) => new(value, frame, ease);
    }
}
