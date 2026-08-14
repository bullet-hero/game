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
    public class InspectorEventKeyBloomView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly FloatField _intensity;
        private readonly FloatField _scatter;
        private readonly Color4ValueView _color;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly AsyncRunner<ChangeEvent<float>> _fieldRunner;
        private readonly CompositeDisposable _disposables = new(6);

        private int _frame;
        private EaseType _ease;
        private IColor4 _currentColor4;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyBloomView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker)
        {
            _foldout = root.Q<Foldout>("keyframe-bloom-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle("Active");
            _active.AddToClassList("toggle1");
            _intensity = new FloatField("Intensity") { isDelayed = true };
            _intensity.AddToClassList("field1");
            _scatter = new FloatField("Scatter") { isDelayed = true };
            _scatter.AddToClassList("field1");
            _color = new Color4ValueView(settings.Color4ValueViewTemplate, settings.ColorWheelViewTemplate, themeRefPicker) { style = { flexGrow = 1 } };
            _foldout.Add(_active);
            _foldout.Add(_intensity);
            _foldout.Add(_scatter);
            _foldout.Add(_color);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _fieldRunner = new AsyncRunner<ChangeEvent<float>>(OnFieldChanged, settings.DirtyFieldDelay);
            _intensity.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _scatter.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
            _color.ValueChanged.Subscribe(OnColorChanged).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.PostProcessingEvents.Blooms;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            _currentColor4 = keyframe.Color4;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _active.SetValueWithoutNotify(keyframe.Active);
            _intensity.SetValueWithoutNotify(keyframe.Intensity);
            _scatter.SetValueWithoutNotify(keyframe.Scatter);
            _color.SetGlobalFrame(frame); // PostProcessingEvents is level-global - frame is already global
            _color.Bind(keyframe.Color4);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
            _color.Unbind();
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
            _currentColor4 = value;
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
            var keyframe = new BloomKey(_intensity.value, _scatter.value, _currentColor4, _active.value, _frame, _ease);
            var operation = _operationPool.Get<OpPostKeyBloomValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<BloomKey> list, int frame)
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
            _color.Dispose();
        }
    }
}
