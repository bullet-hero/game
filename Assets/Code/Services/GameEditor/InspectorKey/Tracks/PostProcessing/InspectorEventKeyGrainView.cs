using System;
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
    /// <summary>
    /// Hand-rolled leaf for PostProcessingEvents.Grains - FilmGrainKey.Type is a plain enum
    /// (FilmGrainType), edited via a genuinely new DropdownField (not a polymorphic SDK "Value"
    /// type, so this isn't reusing an existing IValueView&lt;T&gt; dropdown).
    /// </summary>
    public class InspectorEventKeyGrainView : IInspectorEventKeyTrackView
    {
        private static readonly List<string> TypeChoices = new(Enum.GetNames(typeof(FilmGrainType)));

        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly DropdownField _type;
        private readonly FloatField _intensity;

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

        public InspectorEventKeyGrainView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>("keyframe-grain-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle("Active");
            _active.AddToClassList("toggle1");
            _type = new DropdownField("Type") { choices = new List<string>(TypeChoices) };
            _type.AddToClassList("dropdown1");
            _intensity = new FloatField("Intensity") { isDelayed = true };
            _intensity.AddToClassList("field1");
            _foldout.Add(_active);
            _foldout.Add(_type);
            _foldout.Add(_intensity);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _fieldRunner = new AsyncRunner<ChangeEvent<float>>(OnFieldChanged, settings.DirtyFieldDelay);
            _intensity.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.PostProcessingEvents.Grains;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _active.SetValueWithoutNotify(keyframe.Active);
            _type.SetValueWithoutNotify(keyframe.Type.ToString());
            _intensity.SetValueWithoutNotify(keyframe.Intensity);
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
        private void OnTypeChanged(ChangeEvent<string> evt)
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
            var type = (FilmGrainType)Enum.Parse(typeof(FilmGrainType), _type.value);
            var keyframe = new FilmGrainKey(type, _intensity.value, _active.value, _frame, _ease);
            var operation = _operationPool.Get<OpPostKeyGrainValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<FilmGrainKey> list, int frame)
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
