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

        private int _frame;
        private EaseType _ease;
        private TValue _currentValue;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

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

        /// <summary> Called by InspectorKeyView once a level-global key on this track is selected. </summary>
        public void Bind(int frame)
        {
            var list = GetKeyframes(_gameData.Level);
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return; // shouldn't happen (frame came from a real selected key) - stay defensive

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            _currentValue = ExtractValue(keyframe);
            IsBind = true;
            Foldout.style.display = DisplayStyle.Flex;
            ValueView.Bind(_currentValue);

            // Frame here is already GLOBAL (level-global event track, no owning object) - see
            // IThemeRefAware. ValueView isn't always a color view (CameraPosition/Rotation/Zoom/
            // Pivot use Vector2/float-ish views), hence the type test instead of a hard dependency.
            if (ValueView is IThemeRefAware themeRefAware) themeRefAware.SetGlobalFrame(frame);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            Foldout.style.display = DisplayStyle.None;
            ValueView.Unbind();
        }

        /// <summary> Re-executes the same value under a new Ease (InspectorKeyView's Ease picker button). </summary>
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
            ((ILevelKeyframeValueOperation)operation).Init(_frame, keyframe);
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
