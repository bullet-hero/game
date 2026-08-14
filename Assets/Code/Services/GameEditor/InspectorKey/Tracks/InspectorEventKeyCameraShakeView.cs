using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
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
        private readonly FloatField _intensity;
        private readonly FloatField _speed;
        private readonly FloatField _intensityX;
        private readonly FloatField _intensityY;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly AsyncRunner<ChangeEvent<float>> _fieldRunner;
        private readonly CompositeDisposable _disposables = new(4);

        private int _frame;
        private EaseType _ease;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyCameraShakeView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>("keyframe-camerashake-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _intensity = new FloatField("Intensity") { isDelayed = true };
            _intensity.AddToClassList("field1");
            _speed = new FloatField("Speed") { isDelayed = true };
            _speed.AddToClassList("field1");
            _intensityX = new FloatField("Intensity X") { isDelayed = true };
            _intensityX.AddToClassList("field1");
            _intensityY = new FloatField("Intensity Y") { isDelayed = true };
            _intensityY.AddToClassList("field1");
            _foldout.Add(_intensity);
            _foldout.Add(_speed);
            _foldout.Add(_intensityX);
            _foldout.Add(_intensityY);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _fieldRunner = new AsyncRunner<ChangeEvent<float>>(OnFieldChanged, settings.DirtyFieldDelay);
            _intensity.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _speed.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _intensityX.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _intensityY.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.CameraEvents.Shakes;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _intensity.SetValueWithoutNotify(keyframe.Intensity);
            _speed.SetValueWithoutNotify(keyframe.Speed);
            _intensityX.SetValueWithoutNotify(keyframe.IntensityX);
            _intensityY.SetValueWithoutNotify(keyframe.IntensityY);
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

        private UniTask OnFieldChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;
            Execute();
            return UniTask.CompletedTask;
        }
        private void Execute()
        {
            var keyframe = new ShakeKey(_intensity.value, _speed.value, _intensityX.value, _intensityY.value, _frame, _ease);
            var operation = _operationPool.Get<OpCameraKeyShakeValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<ShakeKey> list, int frame)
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
