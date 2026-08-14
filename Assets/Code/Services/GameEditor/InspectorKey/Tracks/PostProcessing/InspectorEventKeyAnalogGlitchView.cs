using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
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
    public class InspectorEventKeyAnalogGlitchView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly BoundedFieldRow _scanLineJitter;
        private readonly BoundedFieldRow _verticalJump;
        private readonly BoundedFieldRow _horizontalShake;
        private readonly BoundedFieldRow _colorDrift;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(6);

        private int _frame;
        private EaseType _ease;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyAnalogGlitchView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>("keyframe-analogglitch-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle("Active");
            _active.AddToClassList("toggle1");
            _scanLineJitter = new BoundedFieldRow("Scan Line Jitter",
                ValueRange.Of(PostProcessingRules.AnalogGlitch.ScanLineJitterMin,
                    PostProcessingRules.AnalogGlitch.ScanLineJitterMax),
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "AnalogGlitch.ScanLineJitter");
            _verticalJump = new BoundedFieldRow("Vertical Jump",
                ValueRange.Of(PostProcessingRules.AnalogGlitch.VerticalJumpMin,
                    PostProcessingRules.AnalogGlitch.VerticalJumpMax),
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "AnalogGlitch.VerticalJump");
            _horizontalShake = new BoundedFieldRow("Horizontal Shake",
                ValueRange.Of(PostProcessingRules.AnalogGlitch.HorizontalShakeMin,
                    PostProcessingRules.AnalogGlitch.HorizontalShakeMax),
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "AnalogGlitch.HorizontalShake");
            _colorDrift = new BoundedFieldRow("Color Drift",
                ValueRange.Of(PostProcessingRules.AnalogGlitch.ColorDriftMin,
                    PostProcessingRules.AnalogGlitch.ColorDriftMax),
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "AnalogGlitch.ColorDrift");
            _foldout.Add(_active);
            _foldout.Add(_scanLineJitter);
            _foldout.Add(_verticalJump);
            _foldout.Add(_horizontalShake);
            _foldout.Add(_colorDrift);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _scanLineJitter.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _verticalJump.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _horizontalShake.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _colorDrift.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.PostProcessingEvents.AnalogGlitches;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _active.SetValueWithoutNotify(keyframe.Active);
            _scanLineJitter.SetValueWithoutNotify(keyframe.ScanLineJitter);
            _verticalJump.SetValueWithoutNotify(keyframe.VerticalJump);
            _horizontalShake.SetValueWithoutNotify(keyframe.HorizontalShake);
            _colorDrift.SetValueWithoutNotify(keyframe.ColorDrift);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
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
        private void OnFieldChanged(float value)
        {
            if (!IsBind) return;
            Execute();
        }
        private void Execute()
        {
            var keyframe = new AnalogGlitchKey(_scanLineJitter.Value, _verticalJump.Value,
                _horizontalShake.Value, _colorDrift.Value, _active.value, _frame, _ease);
            var operation = _operationPool.Get<OpPostKeyAnalogGlitchValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<AnalogGlitchKey> list, int frame)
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
            _scanLineJitter.Dispose();
            _verticalJump.Dispose();
            _horizontalShake.Dispose();
            _colorDrift.Dispose();
        }
    }
}
