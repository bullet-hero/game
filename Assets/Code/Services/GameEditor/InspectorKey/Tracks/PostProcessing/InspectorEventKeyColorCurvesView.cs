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
    public class InspectorEventKeyColorCurvesView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly BoundedFieldRow _hueVsHue;
        private readonly BoundedFieldRow _satVsSat;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(4);

        private int _frame;
        private EaseType _ease;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyColorCurvesView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>("keyframe-colorcurves-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle("Active");
            _active.AddToClassList("toggle1");
            _hueVsHue = new BoundedFieldRow("Hue Vs Hue",
                ValueRange.Of(PostProcessingRules.ColorCurves.HueVsHueMin, PostProcessingRules.ColorCurves.HueVsHueMax),
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "ColorCurves.HueVsHue");
            _satVsSat = new BoundedFieldRow("Sat Vs Sat",
                ValueRange.Of(PostProcessingRules.ColorCurves.SatVsSatMin, PostProcessingRules.ColorCurves.SatVsSatMax),
                settings.MaxSliderSpan, settings.DirtyFieldDelay, "ColorCurves.SatVsSat");
            _foldout.Add(_active);
            _foldout.Add(_hueVsHue);
            _foldout.Add(_satVsSat);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _hueVsHue.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _satVsSat.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.PostProcessingEvents.ColorCurveses;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _active.SetValueWithoutNotify(keyframe.Active);
            _hueVsHue.SetValueWithoutNotify(keyframe.HueVsHue);
            _satVsSat.SetValueWithoutNotify(keyframe.SatVsSat);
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
            var keyframe = new ColorCurvesKey(_hueVsHue.Value, _satVsSat.Value, _active.value, _frame, _ease);
            var operation = _operationPool.Get<OpPostKeyColorCurvesValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<ColorCurvesKey> list, int frame)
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
            _hueVsHue.Dispose();
            _satVsSat.Dispose();
        }
    }
}
