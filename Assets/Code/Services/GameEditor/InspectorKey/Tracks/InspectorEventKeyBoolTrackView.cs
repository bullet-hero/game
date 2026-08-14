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

        private int _frame;

        public bool IsBind { get; private set; }
        public bool HasEase => false;
        public EaseType CurrentEase => EaseType.Linear;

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

        public void Bind(int frame)
        {
            var list = _getKeyframes(_gameData.Level);
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _value.SetValueWithoutNotify(keyframe.Value);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
        }

        // BoolKey has no Ease - no-op, guarded by InspectorKeyView checking HasEase before calling this.
        public void SetEase(EaseType ease) { }

        private void OnValueChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;

            var keyframe = new BoolKey(_value.value, _frame);
            var operation = _operationPool.Get(_operationType);
            ((ILevelKeyframeValueOperation)operation).Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<BoolKey> list, int frame)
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
        }
    }
}
