using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Inspector;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Shared base for any KeyTrack whose Keyframe wraps exactly one polymorphic "Value" payload
    /// (IFloat/IVector2/IColor) edited via one generic Level-3 IValueView&lt;TValue&gt; -
    /// Position/Scale/Size/AnchorMin/AnchorMax/Pivot/Rotation/FontSize/Text-Color all fit this
    /// shape (see the concrete leaves in this folder). UV and Texture-Color are hand-rolled
    /// separately: UV's fields are concrete Vector2Value (no type dropdown at all), and Texture
    /// Color's KEYFRAME class itself is polymorphic (Color4X4KeyType), not just its payload.
    ///
    /// Only the track matching the currently selected KeyId is ever visible/Bind()'ed - the other
    /// 9 foldouts stay hidden (see EditorScreen.uxml/inspector-keyframe-tab).
    /// </summary>
    public abstract class InspectorKeyValueTrackView<TValue, TKeyframe, TValueViewImpl> : IInspectorKeyTrackView
        where TKeyframe : class, IKeyframe
        where TValueViewImpl : VisualElement, IValueView<TValue>
    {
        protected readonly Foldout Foldout;
        protected readonly TValueViewImpl ValueView;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly Type _operationType;
        private readonly OverrideToggle _overrideToggle;
        private readonly CompositeDisposable _disposables = new(4);

        private ObjectId _objectId;
        private int _frame;
        private EaseType _ease;
        private TValue _currentValue;

        public bool IsBind { get; private set; }
        public EaseType CurrentEase => _ease;

        protected InspectorKeyValueTrackView(VisualElement root, string foldoutName, TValueViewImpl valueView,
            Type operationType, LevelEditor editor, OperationPool operationPool, GameData gameData, string modificationPath)
        {
            Foldout = root.Q<Foldout>(foldoutName);
            Foldout.Clear(); // remove the placeholder dummy Label the author built EditorScreen.uxml with
            Foldout.style.display = DisplayStyle.None; // hidden until Bind() - only the selected key's track shows

            // Whole-track override status (see KeyframeValueOperation/KeyframeOperation's own
            // ModificationPath doc comment) - built in code, not EditorScreen.uxml, since it's the
            // same shape for every track and this constructor already builds ValueView the same way.
            var overrideToggle = new Toggle { label = "Override" };
            Foldout.Add(overrideToggle);
            _overrideToggle = new OverrideToggle(editor, operationPool, gameData, overrideToggle, modificationPath);

            ValueView = valueView;
            ValueView.style.flexGrow = 1; // stretch to the Foldout's full width (VisualElements don't grow by default)
            Foldout.Add(ValueView);

            _operationType = operationType;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            ValueView.ValueChanged.Subscribe(OnValueChanged).AddTo(_disposables);
        }

        /// <summary> Called by InspectorKeyView once it has resolved which object/frame this track's selected key belongs to. </summary>
        public void Bind(RectObject obj, int frame)
        {
            var list = GetKeyframes(obj);
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return; // shouldn't happen (frame came from a real selected key) - stay defensive

            var keyframe = list[index];
            _objectId = obj.ObjectId;
            _frame = frame;
            _ease = keyframe.Ease;
            _currentValue = ExtractValue(keyframe);
            IsBind = true;
            Foldout.style.display = DisplayStyle.Flex;
            ValueView.Bind(_currentValue);
            _overrideToggle.Refresh(_objectId);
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
            ((IKeyframeValueOperation)operation).Init(_objectId, _frame, keyframe);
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

        protected abstract List<TKeyframe> GetKeyframes(RectObject obj);
        protected abstract TValue ExtractValue(TKeyframe keyframe);
        protected abstract TKeyframe BuildKeyframe(TValue value, int frame, EaseType ease);

        // Virtual so InspectorKeyRotationView can add its own CircularAngleView subscription
        // cleanup on top - IInspectorKeyTrackView.Dispose() calls go through this interface-typed
        // method (InspectorKeyView holds leaves as IInspectorKeyTrackView), so a plain `new`
        // override wouldn't be reachable there; this has to be virtual for override to dispatch.
        public virtual void Dispose()
        {
            _disposables.Dispose();
            ValueView.Dispose();
        }
    }
}
