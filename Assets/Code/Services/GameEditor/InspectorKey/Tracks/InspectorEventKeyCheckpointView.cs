using BH.GameEditor.Composites.Fields;
using System;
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
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Shared.Localization;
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
        private const string RestoreHealthKey = "field_common_restore-health";

        private static readonly List<string> SpaceChoices = new()
        {
            nameof(CheckpointSpace.World), nameof(CheckpointSpace.Camera),
            nameof(CheckpointSpace.CameraPosition),
        };

        private readonly Foldout _foldout;
        private readonly TextField _name;
        private readonly Toggle _active;
        private readonly Color4ValueView _color;
        private readonly Vector2ValueView _position;
        private readonly DropdownField _space;
        private readonly Toggle _restoreHealth;

        // TODO post-alpha: the second grant a checkpoint can carry - see Checkpoint.ReviveAllies,
        // commented out for the same reason. Nothing to revive yet.
        // private readonly Toggle _reviveAllies;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly AsyncRunner<ChangeEvent<string>> _textRunner;
        private readonly CompositeDisposable _disposables = new(8);

        private readonly List<int> _frames = new();
        private readonly List<Checkpoint> _keyframes = new();

        private IColor4 _currentColor4;
        private IVector2 _currentPosition;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => false;

        // A Checkpoint is an IFrame, not an IKeyframe - it has no Ease at all, so there is nothing
        // for the picker to read. Null is the same answer a disagreeing selection gives.
        public EaseType? CurrentEase => null;

        public InspectorEventKeyCheckpointView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-checkpoint-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _name = new TextField(loc.Get("field_common_name")) { isDelayed = true };
            binder.BindLabel(_name, "field_common_name");
            _name.AddToClassList("field1");
            _active = new Toggle(loc.Get("field_common_active"));
            binder.BindLabel(_active, "field_common_active");
            _active.AddToClassList("toggle1");
            _color = new Color4ValueView(settings.Templates.Color4ValueView, settings.Templates.ColorWheelView, themeRefPicker, loc) { style = { flexGrow = 1 } };
            _position = new Vector2ValueView(settings.Templates.Vector2ValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, loc,
                ValueRange.Of(ValueRules.MinPos, ValueRules.MaxPos), "Checkpoint.Position") { style = { flexGrow = 1 } };
            _space = new DropdownField(loc.Get("field_common_space"), SpaceChoices, 0);
            binder.BindLabel(_space, "field_common_space");
            // `dropdown1`, not `field1`: the latter styles a TextField's own parts
            // (`unity-base-text-field__*`), none of which a DropdownField has - so this
            // control came up entirely unstyled. The two width lines are what every other
            // dropdown in the inspector carries, since `.dropdown1` is `align-self: center`
            // and would otherwise shrink to its longest choice - see
            // InspectorEventKeyScreenLimitView for the same three.
            _space.AddToClassList("dropdown1");
            _space.style.flexGrow = 1;
            _space.style.width = new StyleLength(new Length(100f, LengthUnit.Percent));
            _restoreHealth = new Toggle(loc.Get(RestoreHealthKey));
            binder.BindLabel(_restoreHealth, RestoreHealthKey);
            _restoreHealth.AddToClassList("toggle1");
            _foldout.Add(_name);
            _foldout.Add(_active);
            _foldout.Add(_color);
            _foldout.Add(_position);
            _foldout.Add(_space);
            _foldout.Add(_restoreHealth);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _textRunner = new AsyncRunner<ChangeEvent<string>>(OnTextChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _name.SubscribeCallbackValue(_textRunner.CallAsync).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
            _color.ValueChanged.Subscribe(OnColorChanged).AddTo(_disposables);
            _position.ValueChanged.Subscribe(OnPositionChanged).AddTo(_disposables);
            _space.SubscribeCallbackValue(OnSpaceChanged).AddTo(_disposables);
            _restoreHealth.SubscribeCallbackValue(OnRestoreHealthChanged).AddTo(_disposables);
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
            _currentPosition = keyframe.Position;

            _foldout.style.display = DisplayStyle.Flex;
            MixedValueUI.Write(_name, !MixedValue.AllEqual(_keyframes, k => k.Name), keyframe.Name);
            MixedValueUI.Write(_active, !MixedValue.AllEqual(_keyframes, k => k.Active), keyframe.Active);
            _color.SetGlobalFrame(_frames[0]); // GameEvents.Checkpoints is level-global - frame is already global
            _color.Bind(keyframe.Color4);
            _color.SetMixed(MixedValue.AllEqual(_keyframes, k => k.Color4)
                ? ValueMixedMask.None : ValueMixedMask.All);
            _position.Bind(keyframe.Position);
            _position.SetMixed(MixedValue.AllEqual(_keyframes, k => k.Position)
                ? ValueMixedMask.None : ValueMixedMask.All);
            MixedValueUI.Write(_space, !MixedValue.AllEqual(_keyframes, k => k.Space), keyframe.Space.ToString());
            MixedValueUI.Write(_restoreHealth, !MixedValue.AllEqual(_keyframes, k => k.RestoreHealth),
                keyframe.RestoreHealth);
        }
        public void Unbind()
        {
            _frames.Clear();
            _keyframes.Clear();
            _foldout.style.display = DisplayStyle.None;
            _color.Unbind();
            _position.Unbind();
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
        private void OnPositionChanged(IVector2 value)
        {
            if (!IsBind) return;
            _currentPosition = value;
            Execute();
        }
        private void OnSpaceChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;
            Execute();
        }
        private void OnRestoreHealthChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;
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
        {
            var space = ReadSpace();
            KeyTrackMultiEdit.AddEventEdits<OpGameKeyCheckpointValue>(builder, _frames,
                frame => new Checkpoint(_name.value, _active.value, _currentColor4, frame,
                    _currentPosition ?? Vector2Value.Zero, space, _restoreHealth.value));
        }

        private CheckpointSpace ReadSpace()
            => Enum.TryParse<CheckpointSpace>(_space.value, out var parsed) ? parsed : CheckpointSpace.World;

        public void Dispose()
        {
            _disposables.Dispose();
            _textRunner.Dispose();
            _color.Dispose();
            _position.Dispose();
        }
    }
}
