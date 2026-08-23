using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.GameEditor;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using System.Collections.Generic;
using System;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorEventKeyCameraRotationView : InspectorEventKeyValueTrackView<IFloat, AngleKey, FloatValueView>
    {
        private readonly EditorSettings _settings;
        private readonly CircularAngleView _circularAngle;
        private readonly IDisposable _circularAngleSubscription;

        public InspectorEventKeyCameraRotationView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText text)
            : base(root, "keyframe-camerarotation-foldout",
                new FloatValueView(settings.FloatValueViewTemplate, settings.DirtyFieldDelay, text, AngleUnits.DisplayRange(settings), "Camera.Rotation"),
                typeof(OpCameraKeyRotationValue), editor, operationPool, gameData)
        {
            _settings = settings;

            _circularAngle = new CircularAngleView
            {
                style = { width = 96, height = 96, alignSelf = Align.Center, marginTop = 4, marginBottom = 4 },
            };
            Foldout.Add(_circularAngle);

            _circularAngleSubscription = ValueView.ValueChanged.Subscribe(value => _circularAngle.SetAngle(AngleUnits.ToRadians(value, _settings)));
        }

        protected override List<AngleKey> GetKeyframes(Level level) => level.Game.CameraEvents.Rotations;
        // AngleKey.Angle is always radians (jobs/SDK) - only the UI boundary converts, per
        // EditorSettings.RotationDisplayUnit (see AngleUnits).
        protected override IFloat ExtractValue(AngleKey keyframe)
        {
            _circularAngle.SetAngle(keyframe.Angle); // already radians - no AngleUnits conversion needed here
            return AngleUnits.ToDisplay(keyframe.Angle, _settings);
        }
        protected override AngleKey BuildKeyframe(IFloat value, int frame, EaseType ease)
            => new(AngleUnits.ToRadians(value, _settings), frame, ease);

        public override void Dispose()
        {
            _circularAngleSubscription.Dispose();
            base.Dispose();
        }
    }
}
