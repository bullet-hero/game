using BH.GameEditor.Composites.Fields;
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

        private readonly List<int> _frames = new();
        private readonly List<Checkpoint> _keyframes = new();

        private IColor4 _currentColor4;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => false;

        // A Checkpoint is an IFrame, not an IKeyframe - it has no Ease at all, so there is nothing
        // for the picker to read. Null is the same answer a disagreeing selection gives.
        public EaseType? CurrentEase => null;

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

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.Events.Checkpoints, frames, _frames, _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _currentColor4 = keyframe.Color4;

            _foldout.style.display = DisplayStyle.Flex;
            MixedValueUI.Write(_name, !MixedValue.AllEqual(_keyframes, k => k.Name), keyframe.Name);
            MixedValueUI.Write(_active, !MixedValue.AllEqual(_keyframes, k => k.Active), keyframe.Active);
            _color.SetGlobalFrame(_frames[0]); // GameEvents.Checkpoints is level-global - frame is already global
            _color.Bind(keyframe.Color4);
            _color.SetMixed(MixedValue.AllEqual(_keyframes, k => k.Color4)
                ? ValueMixedMask.None : ValueMixedMask.All);
        }
        public void Unbind()
        {
            if (_frames.Count == 0) return;
            _frames.Clear();
            _keyframes.Clear();
            _foldout.style.display = DisplayStyle.None;
            _color.Unbind();
        }

        // Checkpoint has no Ease - no-op, guarded by InspectorKeyView checking HasEase before calling this.
        public void AddSetEase(GroupBuilder builder, EaseType ease) { }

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
            if (!IsBind) return;

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            AddEdits(group);
            group.Commit();
        }

        // A fresh keyframe per bound frame, never one shared instance: a keyframe carries its own
        // Frame, so reusing one would move every selected key onto the representative's frame.
        private void AddEdits(GroupBuilder builder)
            => KeyTrackMultiEdit.AddEventEdits<OpGameKeyCheckpointValue>(builder, _frames,
                frame => new Checkpoint(_name.value, _active.value, _currentColor4, frame));

        public void Dispose()
        {
            _disposables.Dispose();
            _textRunner.Dispose();
            _color.Dispose();
        }
    }
}
