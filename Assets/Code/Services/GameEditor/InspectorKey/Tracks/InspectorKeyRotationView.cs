using BH.SDK.Models.SettingGroups.GameEditor;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.KeyStates;
using BH.Core.Utils;
using BH.SDK.Models.Values;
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
                new FloatValueView(settings.Templates.FloatValueView,
                    gameData.Settings.GameEditor.Interface.DirtyFieldDelay, text,
                    AngleUnits.DisplayRange(gameData.Settings.GameEditor.Interface), "Rotation"),
                typeof(OpKeyRotationValue), editor, operationPool, gameData, ModificationFields.Rotations, text)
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
            _circularAngleSubscription =
                ValueView.ValueChanged.Subscribe(value =>
                    DrawAngle(AngleUnits.ToRadians(value, _settings), _lastFrame));
        }

        protected override List<AngleKey> GetKeyframes(RectObject obj) => obj.Rotations;

        // AngleKey.Angle is always radians (jobs/SDK) - only the UI boundary converts, per
        // the author's own RotationDisplayUnit (see AngleUnits).
        protected override IFloat ExtractValue(AngleKey keyframe)
        {
            _lastFrame = keyframe.Frame;
            DrawAngle(keyframe.Angle, keyframe.Frame); // already radians - no AngleUnits conversion needed here
            return AngleUnits.ToDisplay(keyframe.Angle, _settings);
        }

        // THE INDICATOR SHOWS WHAT THIS KEYFRAME ACTUALLY ROLLS, resolved exactly the way playback
        // resolves it rather than re-derived: the authored IFloat becomes the same `FloatKeyState`
        // the jobs read, and `StateValuesExtensions.GetFloat` answers it against the same
        // `RandomSource.Key(track, GLOBAL frame)` `FrameMath.GetGlobalFloat` builds. One resolver,
        // so the arrow cannot disagree with the object on screen.
        //
        // The frame in the key is the GLOBAL one - keyframes are stored local to the object's span,
        // and `FrameMath` converts before keying. Getting that wrong is invisible until a level with
        // a non-zero span start rolls differently in the editor than it plays.
        private void DrawAngle(IFloat angleRadians, int localFrame)
        {
            _circularAngle.SetAngle(angleRadians, ResolveRandom(angleRadians, localFrame));
        }

        // Null for anything that is not a random, and for a bind this view cannot address - the
        // circle then falls back to the band's midpoint, which is all it can honestly draw.
        private float? ResolveRandom(IFloat angleRadians, int localFrame)
        {
            if (angleRadians is not (FloatMinMax or FloatMinMaxStep)) return null;

            var obj = RepresentativeObject;
            if (obj == null) return null;

            var scope = Data.ActiveObjectScope;
            if (scope == null) return null;

            var startFrame = obj.Span.StartFrame;
            var globalFrame = startFrame + localFrame;

            var source = RandomSource.ForObject(Data.LevelState.Settings.Seed,
                LayerMath.GetGlobalLayer(obj, scope), startFrame);

            var state = new FloatKeyState(angleRadians, globalFrame, 0f, FrameRules.DefaultEase);
            return state.GetFloat(source.Key(RandomTracks.Object_Rotation, globalFrame));
        }

        // Which keyframe the circle is drawing, so an edit of the value can re-resolve against the
        // same frame - ValueChanged carries the number and nothing about where it sits.
        private int _lastFrame;

        protected override AngleKey BuildKeyframe(IFloat value, int frame, EaseType ease)
            => new(AngleUnits.ToRadians(value, _settings), frame, ease);

        public override void Dispose()
        {
            _circularAngleSubscription.Dispose();
            base.Dispose();
        }
    }
}