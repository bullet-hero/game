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
    public class InspectorEventKeyWhiteBalanceView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly BoundedFieldRow _temperature;
        private readonly BoundedFieldRow _tint;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(4);

        private int _frame;
        private EaseType _ease;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyWhiteBalanceView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>("keyframe-whitebalance-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle("Active");
            _active.AddToClassList("toggle1");
            _temperature = new BoundedFieldRow("Temperature",
                ValueRange.Of(PostProcessingRules.WhiteBalance.TemperatureMin,
                    PostProcessingRules.WhiteBalance.TemperatureMax),
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "WhiteBalance.Temperature");
            _tint = new BoundedFieldRow("Tint",
                ValueRange.Of(PostProcessingRules.WhiteBalance.TintMin, PostProcessingRules.WhiteBalance.TintMax),
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "WhiteBalance.Tint");
            _foldout.Add(_active);
            _foldout.Add(_temperature);
            _foldout.Add(_tint);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _temperature.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _tint.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.PostProcessingEvents.WhiteBalances;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _active.SetValueWithoutNotify(keyframe.Active);
            _temperature.SetValueWithoutNotify(keyframe.Temperature);
            _tint.SetValueWithoutNotify(keyframe.Tint);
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
            var keyframe = new WhiteBalanceKey(_temperature.Value, _tint.Value, _active.value, _frame, _ease);
            var operation = _operationPool.Get<OpPostKeyWhiteBalanceValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<WhiteBalanceKey> list, int frame)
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
            _temperature.Dispose();
            _tint.Dispose();
        }
    }
}
