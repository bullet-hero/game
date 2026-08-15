using BH.GameEditor.Composites.Fields;
using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Shared hand-rolled leaf for PlayerEvents.Visibles/Controls/Collisions - all 3 tracks are the
    /// exact same shape (single BoolKey.Value Toggle, no Ease since BoolKey is IFrame only), so one
    /// class is instantiated 3x by InspectorKeyView (foldout name + GetKeyframes accessor + op Type
    /// passed in per instance) rather than 3 near-identical files.
    /// </summary>
    public class InspectorEventKeyBoolTrackView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _value;
        private readonly Func<Level, List<BoolKey>> _getKeyframes;
        private readonly Type _operationType;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(2);

        private readonly List<int> _frames = new();
        private readonly List<BoolKey> _keyframes = new();

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => false;

        // A BoolKey has no Ease at all (it is an IFrame, not an IKeyframe), so there is nothing for
        // the picker to read - null is the same answer it gets from a disagreeing selection.
        public EaseType? CurrentEase => null;

        public InspectorEventKeyBoolTrackView(VisualElement root, string foldoutName, string label,
            Func<Level, List<BoolKey>> getKeyframes, Type operationType,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>(foldoutName);
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _value = new Toggle(label);
            _value.AddToClassList("toggle1");
            _foldout.Add(_value);

            _getKeyframes = getKeyframes;
            _operationType = operationType;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _value.SubscribeCallbackValue(OnValueChanged).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_getKeyframes(_gameData.Level), frames, _frames, _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            _foldout.style.display = DisplayStyle.Flex;
            MixedValueUI.Write(_value, !MixedValue.AllEqual(_keyframes, k => k.Value), _keyframes[0].Value);
        }
        public void Unbind()
        {
            if (_frames.Count == 0) return;
            _frames.Clear();
            _keyframes.Clear();
            _foldout.style.display = DisplayStyle.None;
        }

        // BoolKey has no Ease - no-op, guarded by InspectorKeyView checking HasEase before calling this.
        public void AddSetEase(GroupBuilder builder, EaseType ease) { }

        private void OnValueChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            // A fresh BoolKey per bound frame, never one shared instance: a keyframe carries its own
            // Frame, so reusing one would move every selected key onto the representative's.
            KeyTrackMultiEdit.AddEventEdits(group, _operationType, _frames,
                frame => new BoolKey(_value.value, frame));
            group.Commit();
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
