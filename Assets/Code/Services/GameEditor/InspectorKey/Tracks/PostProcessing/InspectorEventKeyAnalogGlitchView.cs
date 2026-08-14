using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks.PostProcessing
{
    public class InspectorEventKeyAnalogGlitchView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly FloatField _scanLineJitter;
        private readonly FloatField _verticalJump;
        private readonly FloatField _horizontalShake;
        private readonly FloatField _colorDrift;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly AsyncRunner<ChangeEvent<float>> _fieldRunner;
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
            _scanLineJitter = new FloatField("Scan Line Jitter") { isDelayed = true };
            _scanLineJitter.AddToClassList("field1");
            _verticalJump = new FloatField("Vertical Jump") { isDelayed = true };
            _verticalJump.AddToClassList("field1");
            _horizontalShake = new FloatField("Horizontal Shake") { isDelayed = true };
            _horizontalShake.AddToClassList("field1");
            _colorDrift = new FloatField("Color Drift") { isDelayed = true };
            _colorDrift.AddToClassList("field1");
            _foldout.Add(_active);
            _foldout.Add(_scanLineJitter);
            _foldout.Add(_verticalJump);
            _foldout.Add(_horizontalShake);
            _foldout.Add(_colorDrift);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _fieldRunner = new AsyncRunner<ChangeEvent<float>>(OnFieldChanged, settings.DirtyFieldDelay);
            _scanLineJitter.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _verticalJump.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _horizontalShake.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _colorDrift.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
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
        private UniTask OnFieldChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;
            Execute();
            return UniTask.CompletedTask;
        }
        private void Execute()
        {
            var keyframe = new AnalogGlitchKey(_scanLineJitter.value, _verticalJump.value,
                _horizontalShake.value, _colorDrift.value, _active.value, _frame, _ease);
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
            _fieldRunner.Dispose();
        }
    }
}
