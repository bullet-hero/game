using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.GameEditor.Composites.Fields;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Event-domain (level-global) counterpart of InspectorKeyValueTrackView&lt;TValue,TKeyframe,
    /// TValueViewImpl&gt;/InspectorAudioKeyValueTrackView&lt;...&gt; - same shape (one polymorphic
    /// Value payload edited via one IValueView&lt;TValue&gt;), just Bind(frame) with no owner id at
    /// all (one List&lt;TKeyframe&gt; for the whole level). Covers CameraPosition/CameraRotation/
    /// CameraZoom/CameraPivot/Background (see the concrete leaves in this folder) - every event
    /// track whose Keyframe has Ease and wraps exactly one IFloat/IVector2/IColor Value.
    /// </summary>
    public abstract class InspectorEventKeyValueTrackView<TValue, TKeyframe, TValueViewImpl> : IInspectorEventKeyTrackView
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

        private readonly List<int> _frames = new();
        private readonly List<TKeyframe> _keyframes = new();

        private EaseType _ease;
        private TValue _currentValue;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => true;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than one of
        // them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        protected InspectorEventKeyValueTrackView(VisualElement root, string foldoutName, TValueViewImpl valueView,
            Type operationType, LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            Foldout = root.Q<Foldout>(foldoutName);
            Foldout.Clear(); // remove the placeholder dummy Label the author built EditorScreen.uxml with
            Foldout.style.display = DisplayStyle.None; // hidden until Bind() - only the selected key's track shows
            ValueView = valueView;
            ValueView.style.flexGrow = 1; // stretch to the Foldout's full width (VisualElements don't grow by default)
            Foldout.Add(ValueView);

            _operationType = operationType;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            ValueView.ValueChanged.Subscribe(OnValueChanged).AddTo(_disposables);
        }

        /// <summary> Called by InspectorKeyView with every selected key on this track. </summary>
        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(GetKeyframes(_gameData.Level), frames, _frames, _keyframes);
            if (_frames.Count == 0)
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

            // The representative supplies the baseline; the mask is what turns the components the
            // keyframes disagree on into a dash beside it.
            if (ValueView is IMixedAware mixedAware)
                mixedAware.SetMixed(MixedValue.AllEqual(_keyframes, ExtractValue)
                    ? ValueMixedMask.None : ValueMixedMask.All);

            // Frame here is already GLOBAL (level-global event track, no owning object) - see
            // IThemeRefAware. ValueView isn't always a color view (CameraPosition/Rotation/Zoom/
            // Pivot use Vector2/float-ish views), hence the type test instead of a hard dependency.
            if (ValueView is IThemeRefAware themeRefAware) themeRefAware.SetGlobalFrame(_frames[0]);
        }
        public void Unbind()
        {
            if (_frames.Count == 0) return;
            _frames.Clear();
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
            => KeyTrackMultiEdit.AddEventEdits(builder, _operationType, _frames,
                frame => BuildKeyframe(value, frame, _ease));

        protected abstract List<TKeyframe> GetKeyframes(Level level);
        protected abstract TValue ExtractValue(TKeyframe keyframe);
        protected abstract TKeyframe BuildKeyframe(TValue value, int frame, EaseType ease);

        // Virtual so InspectorEventKeyCameraRotationView can add its own CircularAngleView
        // subscription cleanup on top - see InspectorKeyValueTrackView.Dispose's own comment for why.
        public virtual void Dispose()
        {
            _disposables.Dispose();
            ValueView.Dispose();
        }
    }
}
