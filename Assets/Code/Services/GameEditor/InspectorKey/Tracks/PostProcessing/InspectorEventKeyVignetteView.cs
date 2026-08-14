using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.PostProcessing;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks.PostProcessing
{
    public class InspectorEventKeyVignetteView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly Color4ValueView _color;
        private readonly Vector2ValueView _center;
        private readonly BoundedFieldRow _intensity;
        private readonly BoundedFieldRow _smoothness;
        private readonly Toggle _rounded;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(8);

        private int _frame;
        private EaseType _ease;
        private IColor4 _currentColor4;
        private IVector2 _currentCenter;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyVignetteView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker)
        {
            _foldout = root.Q<Foldout>("keyframe-vignette-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle("Active");
            _active.AddToClassList("toggle1");
            _color = new Color4ValueView(settings.Color4ValueViewTemplate, settings.ColorWheelViewTemplate, themeRefPicker) { style = { flexGrow = 1 } };
            _center = new Vector2ValueView(settings.Vector2ValueViewTemplate, settings.DirtyFieldDelay, ValueRange.Of(PostProcessingRules.Vignette.CenterMin, PostProcessingRules.Vignette.CenterMax), "Vignette.Center") { style = { flexGrow = 1 } };
            _intensity = new BoundedFieldRow("Intensity",
                ValueRange.Of(PostProcessingRules.Vignette.IntensityMin, PostProcessingRules.Vignette.IntensityMax),
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "Vignette.Intensity");
            _smoothness = new BoundedFieldRow("Smoothness",
                ValueRange.Of(PostProcessingRules.Vignette.SmoothnessMin, PostProcessingRules.Vignette.SmoothnessMax),
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "Vignette.Smoothness");
            _rounded = new Toggle("Rounded");
            _rounded.AddToClassList("toggle1");
            _foldout.Add(_active);
            _foldout.Add(_color);
            _foldout.Add(_center);
            _foldout.Add(_intensity);
            _foldout.Add(_smoothness);
            _foldout.Add(_rounded);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _intensity.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _smoothness.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
            _rounded.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
            _color.ValueChanged.Subscribe(OnColorChanged).AddTo(_disposables);
            _center.ValueChanged.Subscribe(OnCenterChanged).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.PostProcessingEvents.Vignettes;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            _currentColor4 = keyframe.Color4;
            _currentCenter = keyframe.Center;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _active.SetValueWithoutNotify(keyframe.Active);
            _color.SetGlobalFrame(frame); // PostProcessingEvents is level-global - frame is already global
            _color.Bind(keyframe.Color4);
            _center.Bind(keyframe.Center);
            _intensity.SetValueWithoutNotify(keyframe.Intensity);
            _smoothness.SetValueWithoutNotify(keyframe.Smoothness);
            _rounded.SetValueWithoutNotify(keyframe.Rounded);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
            _color.Unbind();
            _center.Unbind();
        }

        public void SetEase(EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            Execute();
        }

        private void OnActiveChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;
            Execute();
        }
        private void OnColorChanged(IColor4 value)
        {
            if (!IsBind) return;
            _currentColor4 = value;
            Execute();
        }
        private void OnCenterChanged(IVector2 value)
        {
            if (!IsBind) return;
            _currentCenter = value;
            Execute();
        }
        private void OnFieldChanged(float value)
        {
            if (!IsBind) return;
            Execute();
        }
        private void Execute()
        {
            var keyframe = new VignetteKey(_currentColor4, _currentCenter, _intensity.Value, _smoothness.Value,
                _rounded.value, _active.value, _frame, _ease);
            var operation = _operationPool.Get<OpPostKeyVignetteValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<VignetteKey> list, int frame)
        {
            var lo = 0;
            var hi = list.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var midFrame = list[mid].Frame;
                if (midFrame == frame) return mid;
                if (midFrame < frame) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _intensity.Dispose();
            _smoothness.Dispose();
            _color.Dispose();
            _center.Dispose();
        }
    }
}
