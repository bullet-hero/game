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
            _foldout.Add(_intensity);
            _foldout.Add(_speed);
            _foldout.Add(_intensityX);
            _foldout.Add(_intensityY);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _intensity.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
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
