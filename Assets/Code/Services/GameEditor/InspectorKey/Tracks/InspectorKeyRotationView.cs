using BH.SDK.Models.SettingGroups.GameEditor;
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
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using System.Collections.Generic;
using System;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    public class InspectorKeyRotationView : InspectorKeyValueTrackView<IFloat, AngleKey, FloatValueView>
    {
        private readonly EditorInterfaceSettings _settings;
        private readonly CircularAngleView _circularAngle;
        private readonly IDisposable _circularAngleSubscription;

        public InspectorKeyRotationView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText text)
            : base(root, "keyframe-rotation-foldout",
                new FloatValueView(settings.Templates.FloatValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, text, AngleUnits.DisplayRange(gameData.Settings.GameEditor.Interface), "Rotation"),
                typeof(OpKeyRotationValue), editor, operationPool, gameData, Names.Rotation)
        {
            _settings = gameData.Settings.GameEditor.Interface;

            _circularAngle = new CircularAngleView
            {
                style = { width = 96, height = 96, alignSelf = Align.Center, marginTop = 4, marginBottom = 4 },
            };
            Foldout.Add(_circularAngle);

            // ValueView.ValueChanged is a multicast Subject - the base class already subscribes to
            // it for its own commit logic, this is a second, independent subscriber just for the
            // indicator's redraw, not a replacement of the base's own wiring.
            _circularAngleSubscription = ValueView.ValueChanged.Subscribe(value => _circularAngle.SetAngle(AngleUnits.ToRadians(value, _settings)));
        }

        protected override List<AngleKey> GetKeyframes(RectObject obj) => obj.Rotations;
        // AngleKey.Angle is always radians (jobs/SDK) - only the UI boundary converts, per
        // the author's own RotationDisplayUnit (see AngleUnits).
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
