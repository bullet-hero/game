using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites;
using BH.GameEditor.Services;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// LevelTrack (audio) counterpart of InspectorKeyValueTrackView&lt;TValue,TKeyframe,TValueViewImpl&gt;
    /// - same shape (one polymorphic Value payload edited via one IValueView&lt;TValue&gt;), just
    /// Bind(LevelTrack, frame) instead of Bind(RectObject, frame) and keyed by AudioId. Covers
    /// Volume/StereoPan (see the concrete leaves in this folder).
    /// </summary>
    public abstract class InspectorAudioKeyValueTrackView<TValue, TKeyframe, TValueViewImpl> : IInspectorAudioKeyTrackView
        where TKeyframe : class, IKeyframe
        where TValueViewImpl : VisualElement, IValueView<TValue>
    {
        protected readonly Foldout Foldout;
        protected readonly TValueViewImpl ValueView;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly Type _operationType;
        private readonly CompositeDisposable _disposables = new(4);

        private AudioId _audioId;
        private int _frame;
        private EaseType _ease;
        private TValue _currentValue;

        public bool IsBind { get; private set; }
        public EaseType CurrentEase => _ease;

        protected InspectorAudioKeyValueTrackView(VisualElement root, string foldoutName, TValueViewImpl valueView,
            Type operationType, LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            Foldout = root.Q<Foldout>(foldoutName);
            Foldout.Clear();
            Foldout.style.display = DisplayStyle.None;
            ValueView = valueView;
            ValueView.style.flexGrow = 1;
            Foldout.Add(ValueView);

            _operationType = operationType;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            ValueView.ValueChanged.Subscribe(OnValueChanged).AddTo(_disposables);
        }

        /// <summary> Called by InspectorKeyView once it has resolved which audio track/frame this track's selected key belongs to. </summary>
        public void Bind(LevelTrack track, int frame)
        {
            var list = GetKeyframes(track);
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _audioId = track.AudioId;
            _frame = frame;
            _ease = keyframe.Ease;
            _currentValue = ExtractValue(keyframe);
            IsBind = true;
            Foldout.style.display = DisplayStyle.Flex;
            ValueView.Bind(_currentValue);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            Foldout.style.display = DisplayStyle.None;
            ValueView.Unbind();
        }

        public void SetEase(EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            Execute(_currentValue);
        }

        private void OnValueChanged(TValue value)
        {
            if (!IsBind) return;
            _currentValue = value;
            Execute(value);
        }
        private void Execute(TValue value)
        {
            var keyframe = BuildKeyframe(value, _frame, _ease);
            var operation = _operationPool.Get(_operationType);
            ((IAudioKeyframeValueOperation)operation).Init(_audioId, _frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<TKeyframe> list, int frame)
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

        protected abstract List<TKeyframe> GetKeyframes(LevelTrack track);
        protected abstract TValue ExtractValue(TKeyframe keyframe);
        protected abstract TKeyframe BuildKeyframe(TValue value, int frame, EaseType ease);

        public void Dispose()
        {
            _disposables.Dispose();
            ValueView.Dispose();
        }
    }
}
