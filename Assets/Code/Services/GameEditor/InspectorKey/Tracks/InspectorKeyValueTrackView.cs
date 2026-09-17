using BH.GameEditor.Composites.Values;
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
using BH.GameEditor.Composites.Fields;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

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
        private readonly List<ObjectId> _overrideIds = new();
        private readonly CompositeDisposable _disposables = new(4);

        private readonly List<ObjectKeyTarget> _targets = new();
        private readonly List<TKeyframe> _keyframes = new();

        private EaseType _ease;
        private TValue _currentValue;

        public bool IsBind => _targets.Count > 0;

        // The object ExtractValue's representative keyframe belongs to, and the level it sits in.
        // Both exist for the one track that has to resolve something the model does not carry -
        // InspectorKeyRotationView, whose indicator draws the random this keyframe actually rolls,
        // which is addressed by the object's own layer and span start (see RandomSource). Null
        // outside a bind, which is the only state ExtractValue is never called in.

        /// <summary> The object the representative keyframe belongs to, or null while unbound. </summary>
        protected RectObject RepresentativeObject => _targets.Count > 0 ? _targets[0].Object : null;

        /// <summary> The level this track is editing. </summary>
        protected GameData Data => _gameData;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than one of
        // them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        protected InspectorKeyValueTrackView(VisualElement root, string foldoutName, TValueViewImpl valueView,
            Type operationType, LevelEditor editor, OperationPool operationPool, GameData gameData,
            int modificationField, ILocalizedText loc)
        {
            Foldout = root.Q<Foldout>(foldoutName);
            Foldout.Clear(); // remove the placeholder dummy Label the author built EditorScreen.uxml with
            Foldout.style.display = DisplayStyle.None; // hidden until Bind() - only the selected key's track shows

            // Whole-track override status (see KeyframeValueOperation/KeyframeOperation's own
            // ModificationField doc comment) - built in code, not EditorScreen.uxml, since it's the
            // same shape for every track and this constructor already builds ValueView the same way.
            var overrideToggle = new Toggle { label = loc.Get("field_common_override") };
            Foldout.Add(overrideToggle);
            _overrideToggle = new OverrideToggle(editor, operationPool, gameData, overrideToggle, modificationField);

            ValueView = valueView;
            ValueView.style.flexGrow = 1; // stretch to the Foldout's full width (VisualElements don't grow by default)
            Foldout.Add(ValueView);

            _operationType = operationType;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            ValueView.ValueChanged.Subscribe(OnValueChanged).AddTo(_disposables);
        }

        // Virtual for InspectorKeyPivotView alone, which has to refresh its preset column
        // against the selection BEFORE the value view binds - see that class.

        /// <summary> Called by InspectorKeyView with every selected key on this track. </summary>
        public virtual void Bind(IReadOnlyList<ObjectKeyTarget> targets)
        {
            KeyTrackMultiEdit.Collect(targets, t => GetKeyframes(t.Object), t => t.Frame, _targets, _keyframes);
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

            // The representative supplies the baseline; the mask is what turns what they disagree
            // on into a dash beside it.
            if (ValueView is IMixedAware mixedAware)
                mixedAware.SetMixed(MixedValue.AllEqual(_keyframes, ExtractValue)
                    ? ValueMixedMask.None : ValueMixedMask.All);

            _overrideIds.Clear();
            for (var i = 0; i < _targets.Count; i++) _overrideIds.Add(_targets[i].ObjectId);
            _overrideToggle.Refresh(_overrideIds);
        }
        public void Unbind()
        {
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
            => KeyTrackMultiEdit.AddObjectEdits(builder, _operationType, _targets,
                target => BuildKeyframe(value, target.Frame, _ease));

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
