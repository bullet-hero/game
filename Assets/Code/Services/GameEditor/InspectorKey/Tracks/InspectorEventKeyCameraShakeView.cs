using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Shared.Localization;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Hand-rolled leaf for CameraEvents.Shakes - ShakeKey's 4 fields are concrete floats (not
    /// IFloat), so this doesn't fit InspectorEventKeyValueTrackView&lt;,,&gt;.
    /// </summary>
    public class InspectorEventKeyCameraShakeView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly BoundedFieldRow _intensity;
        private readonly BoundedFieldRow _speed;
        private readonly BoundedFieldRow _intensityX;
        private readonly BoundedFieldRow _intensityY;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(4);

        private readonly List<int> _frames = new();
        private readonly List<ShakeKey> _keyframes = new();

        private EaseType _ease;

        // What ticking the switch back on restores. Session state in the VIEW and not a field on
        // ShakeKey: zero already MEANS off (see the model's own doc comment), so a stored "was
        // active" bit would be a second answer to one question, and the file would carry a value
        // nothing plays. One default for a key that has only ever been zero.
        private float _lastActiveIntensity = DefaultIntensity;

        private const float DefaultIntensity = 1f;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => true;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than
        // one of them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorEventKeyCameraShakeView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-camerashake-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            // ZERO INTENSITY IS THE OFF STATE THE MODEL ALREADY HAS, so this is a switch over the
            // Intensity field rather than a flag beside it - nothing is added to the format, and a
            // key authored at zero by hand reads as off here without having been told to. It stands
            // above the slider it governs, which is the order the two are read in.
            _active = new Toggle(loc.Get("field_common_active"));
            binder.BindLabel(_active, "field_common_active");
            _active.AddToClassList("toggle1");

            var shake = ValueRange.Of(ValueRules.MinShake, ValueRules.MaxShake);
            _intensity = new BoundedFieldRow(loc.Get("field_common_intensity"), shake,
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "CameraShake.Intensity");
            binder.Bind(_intensity, "field_common_intensity", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _speed = new BoundedFieldRow(loc.Get("field_common_speed"), shake,
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "CameraShake.Speed");
            binder.Bind(_speed, "field_common_speed", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _intensityX = new BoundedFieldRow(loc.Get("field_common_intensity-x"), shake,
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "CameraShake.IntensityX");
            binder.Bind(_intensityX, "field_common_intensity-x", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _intensityY = new BoundedFieldRow(loc.Get("field_common_intensity-y"), shake,
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "CameraShake.IntensityY");
            binder.Bind(_intensityY, "field_common_intensity-y", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _foldout.Add(_active);
            _foldout.Add(_intensity);
            _foldout.Add(_speed);
            _foldout.Add(_intensityX);
            _foldout.Add(_intensityY);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
            _intensity.ValueChanged.Subscribe(OnIntensityChanged).AddTo(_disposables);
            _speed.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _intensityX.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _intensityY.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.CameraEvents.Shakes, frames, _frames, _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _ease = keyframe.Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase : null;

            _foldout.style.display = DisplayStyle.Flex;
            _intensity.SetValueWithoutNotify(keyframe.Intensity);
            _intensity.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.Intensity));
            MixedValueUI.Write(_active, !MixedValue.AllEqual(_keyframes, k => IsActive(k.Intensity)),
                IsActive(keyframe.Intensity));
            if (IsActive(keyframe.Intensity)) _lastActiveIntensity = keyframe.Intensity;
            _speed.SetValueWithoutNotify(keyframe.Speed);
            _speed.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.Speed));
            _intensityX.SetValueWithoutNotify(keyframe.IntensityX);
            _intensityX.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.IntensityX));
            _intensityY.SetValueWithoutNotify(keyframe.IntensityY);
            _intensityY.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.IntensityY));
        }
        public void Unbind()
        {
            _frames.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            _foldout.style.display = DisplayStyle.None;
        }

        public void AddSetEase(GroupBuilder builder, EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            CurrentEase = ease;
            AddEdits(builder);
        }

        private void OnFieldChanged(float value)
        {
            if (!IsBind) return;
            Execute();
        }

        // The switch WRITES THE SLIDER and then commits once, rather than committing a value of its
        // own: one field, one edit, one undo step - and the slider is left showing what was actually
        // written, which a separate commit path would have to restate.
        private void OnActiveChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;

            var restored = IsActive(_lastActiveIntensity) ? _lastActiveIntensity : DefaultIntensity;
            _intensity.SetValueWithoutNotify(evt.newValue ? restored : 0f);
            _intensity.SetMixed(false);
            Execute();
        }

        // An intensity typed or dragged to zero is the switch going off, and back up is it coming
        // on - the two controls are one value, so neither may report a state the other contradicts.
        private void OnIntensityChanged(float value)
        {
            if (!IsBind) return;
            if (IsActive(value)) _lastActiveIntensity = value;
            MixedValueUI.Write(_active, false, IsActive(value));
            Execute();
        }

        private static bool IsActive(float intensity) => intensity != 0f;
        private void Execute()
        {
            if (!IsBind) return;

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            AddEdits(group);
            group.Commit();
        }

        // A fresh keyframe per bound frame, never one shared instance: a keyframe carries its own
        // Frame, so reusing one would move every selected key onto the representative's frame.
        private void AddEdits(GroupBuilder builder)
            => KeyTrackMultiEdit.AddEventEdits<OpCameraKeyShakeValue>(builder, _frames,
                frame => new ShakeKey(_intensity.Value, _speed.Value, _intensityX.Value, _intensityY.Value, frame, _ease));

        public void Dispose()
        {
            _disposables.Dispose();
            _intensity.Dispose();
            _speed.Dispose();
            _intensityX.Dispose();
            _intensityY.Dispose();
        }
    }
}
