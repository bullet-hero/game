using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Events;
using BH.SDK.Models.Interfaces.Values;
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
    /// Hand-rolled leaf for GameEvents.Checkpoints - Checkpoint is IFrame only (no Ease, HasEase
    /// false), but IS lowered into LevelState (levelState.Player.Checkpoints), unlike Marker.
    /// </summary>
    public class InspectorEventKeyCheckpointView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly TextField _name;
        private readonly Toggle _active;
        private readonly Color4ValueView _color;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly AsyncRunner<ChangeEvent<string>> _textRunner;
        private readonly CompositeDisposable _disposables = new(6);

        private int _frame;
        private IColor4 _currentColor4;

        public bool IsBind { get; private set; }
        public bool HasEase => false;
        public EaseType CurrentEase => EaseType.Linear;

        public InspectorEventKeyCheckpointView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker)
        {
            _foldout = root.Q<Foldout>("keyframe-checkpoint-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _name = new TextField("Name") { isDelayed = true };
            _name.AddToClassList("field1");
            _active = new Toggle("Active");
            _active.AddToClassList("toggle1");
            _color = new Color4ValueView(settings.Color4ValueViewTemplate, settings.ColorWheelViewTemplate, themeRefPicker) { style = { flexGrow = 1 } };
            _foldout.Add(_name);
            _foldout.Add(_active);
            _foldout.Add(_color);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _textRunner = new AsyncRunner<ChangeEvent<string>>(OnTextChanged, settings.DirtyFieldDelay);
            _name.SubscribeCallbackValue(_textRunner.CallAsync).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
            _color.ValueChanged.Subscribe(OnColorChanged).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.Events.Checkpoints;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _currentColor4 = keyframe.Color4;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _name.SetValueWithoutNotify(keyframe.Name);
            _active.SetValueWithoutNotify(keyframe.Active);
            _color.SetGlobalFrame(frame); // GameEvents.Checkpoints is level-global - frame is already global
            _color.Bind(keyframe.Color4);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
            _color.Unbind();
        }

        // Checkpoint has no Ease - no-op, guarded by InspectorKeyView checking HasEase before calling this.
        public void SetEase(EaseType ease) { }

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
        private UniTask OnTextChanged(ChangeEvent<string> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;
            Execute();
            return UniTask.CompletedTask;
        }
        private void Execute()
        {
            var keyframe = new Checkpoint(_name.value, _active.value, _currentColor4, _frame);
            var operation = _operationPool.Get<OpGameKeyCheckpointValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<Checkpoint> list, int frame)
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
            _textRunner.Dispose();
            _color.Dispose();
        }
    }
}
