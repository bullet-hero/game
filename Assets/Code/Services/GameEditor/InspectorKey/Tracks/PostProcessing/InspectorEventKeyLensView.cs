using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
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
    public class InspectorEventKeyLensView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly FloatField _intensity;
        private readonly Vector2ValueView _multiplier;
        private readonly Vector2ValueView _center;
        private readonly FloatField _scale;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly AsyncRunner<ChangeEvent<float>> _fieldRunner;
        private readonly CompositeDisposable _disposables = new(8);

        private int _frame;
        private EaseType _ease;
        private IVector2 _currentMultiplier;
        private IVector2 _currentCenter;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyLensView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>("keyframe-lens-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle("Active");
            _active.AddToClassList("toggle1");
            _intensity = new FloatField("Intensity") { isDelayed = true };
            _intensity.AddToClassList("field1");
            _multiplier = new Vector2ValueView(settings.Vector2ValueViewTemplate, settings.DirtyFieldDelay) { style = { flexGrow = 1 } };
            _center = new Vector2ValueView(settings.Vector2ValueViewTemplate, settings.DirtyFieldDelay) { style = { flexGrow = 1 } };
            _scale = new FloatField("Scale") { isDelayed = true };
            _scale.AddToClassList("field1");
            _foldout.Add(_active);
            _foldout.Add(_intensity);
            _foldout.Add(_multiplier);
            _foldout.Add(_center);
            _foldout.Add(_scale);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _fieldRunner = new AsyncRunner<ChangeEvent<float>>(OnFieldChanged, settings.DirtyFieldDelay);
            _intensity.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _scale.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
            _multiplier.ValueChanged.Subscribe(OnMultiplierChanged).AddTo(_disposables);
            _center.ValueChanged.Subscribe(OnCenterChanged).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.PostProcessingEvents.Lenses;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            _currentMultiplier = keyframe.Multiplier;
            _currentCenter = keyframe.Center;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _active.SetValueWithoutNotify(keyframe.Active);
            _intensity.SetValueWithoutNotify(keyframe.Intensity);
            _multiplier.Bind(keyframe.Multiplier);
            _center.Bind(keyframe.Center);
            _scale.SetValueWithoutNotify(keyframe.Scale);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
            _multiplier.Unbind();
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
        private void OnMultiplierChanged(IVector2 value)
        {
            _currentMultiplier = value;
            if (!IsBind) return;
            Execute();
        }
        private void OnCenterChanged(IVector2 value)
        {
            _currentCenter = value;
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
            var keyframe = new LensDistortionKey(_intensity.value, _currentMultiplier, _currentCenter, _scale.value, _active.value, _frame, _ease);
            var operation = _operationPool.Get<OpPostKeyLensValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<LensDistortionKey> list, int frame)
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
            _multiplier.Dispose();
            _center.Dispose();
        }
    }
}
