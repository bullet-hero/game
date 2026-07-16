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
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorKeyRotationView : InspectorKeyValueTrackView<IFloat, AngleKey, FloatValueView>
    {
        private readonly EditorSettings _settings;

        public InspectorKeyRotationView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
            : base(root, "keyframe-rotation-foldout",
                new FloatValueView(settings.FloatValueViewTemplate, settings.DirtyFieldDelay),
                typeof(OpKeyRotationValue), editor, operationPool, gameData)
        {
            _settings = settings;
        }

        protected override List<AngleKey> GetKeyframes(RectObject obj) => obj.Rotations;
        // AngleKey.Angle is always radians (jobs/SDK) - only the UI boundary converts, per
        // EditorSettings.RotationDisplayUnit (see AngleUnits).
        protected override IFloat ExtractValue(AngleKey keyframe) => AngleUnits.ToDisplay(keyframe.Angle, _settings);
        protected override AngleKey BuildKeyframe(IFloat value, int frame, EaseType ease)
            => new(AngleUnits.ToRadians(value, _settings), frame, ease);
    }
}
