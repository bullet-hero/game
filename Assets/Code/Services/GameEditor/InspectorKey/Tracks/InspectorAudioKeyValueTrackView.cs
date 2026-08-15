using BH.GameEditor.Composites.Values;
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
using BH.GameEditor.Composites.Fields;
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

        private readonly List<AudioKeyTarget> _targets = new();
        private readonly List<TKeyframe> _keyframes = new();

        private EaseType _ease;
        private TValue _currentValue;

        public bool IsBind => _targets.Count > 0;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than one of
        // them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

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

        /// <summary> Called by InspectorKeyView with every selected key on this track. </summary>
        public void Bind(IReadOnlyList<AudioKeyTarget> targets)
        {
            KeyTrackMultiEdit.Collect(targets, t => GetKeyframes(t.Track), t => t.Frame, _targets, _keyframes);
            if (_targets.Count == 0)
            {
                Unbind();
                return;
            }

            _ease = _keyframes[0].Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase : null;

            _currentValue = ExtractValue(_keyframes[0]);
            Foldout.style.display = DisplayStyle.Flex;
            ValueView.Bind(_currentValue);

            if (ValueView is IMixedAware mixedAware)
                mixedAware.SetMixed(MixedValue.AllEqual(_keyframes, ExtractValue)
                    ? ValueMixedMask.None : ValueMixedMask.All);
        }
        public void Unbind()
        {
            if (_targets.Count == 0) return;
            _targets.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            Foldout.style.display = DisplayStyle.None;
            ValueView.Unbind();
        }

        public void AddSetEase(GroupBuilder builder, EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            CurrentEase = ease;
            AddEdits(builder, _currentValue);
        }

        private void OnValueChanged(TValue value)
        {
            if (!IsBind) return;
            _currentValue = value;

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            AddEdits(group, value);
            group.Commit();
        }
        private void AddEdits(GroupBuilder builder, TValue value)
            => KeyTrackMultiEdit.AddAudioEdits(builder, _operationType, _targets,
                target => BuildKeyframe(value, target.Frame, _ease));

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
