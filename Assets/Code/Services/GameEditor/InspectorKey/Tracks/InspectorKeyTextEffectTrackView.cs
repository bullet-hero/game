using BH.GameEditor.Composites.Values;
using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.GameEditor.Composites.Fields;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    // Fillment and Appearing do not fit InspectorKeyValueTrackView, and not by a little: its whole
    // shape is "one polymorphic IValue edited by one IValueView". These two carry a plain bounded
    // float - deliberately, a fraction of a string has no business being a RandomMinMax - plus a
    // per-keyframe mode that travels with the key exactly as Ease does. So they get a slider bounded
    // by TextRules and a dropdown beside it, built here in code the way the base builds its own
    // controls rather than declared per track in EditorScreen.uxml.
    //
    // The mode dropdown carries the enum member NAME, not its index, so reordering either enum can
    // never silently repoint an existing choice at a different value.

    /// <summary>
    /// Shared base for the two per-character text effect tracks: a 0..1 slider plus the mode that
    /// key applies in.
    /// </summary>
    public abstract class InspectorKeyTextEffectTrackView<TKeyframe, TMode> : IInspectorKeyTrackView
        where TKeyframe : class, IKeyframe where TMode : struct, Enum
    {
        protected readonly Foldout Foldout;

        private readonly Slider _value;
        private readonly DropdownField _mode;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly Type _operationType;
        private readonly OverrideToggle _overrideToggle;
        private readonly CompositeDisposable _disposables = new(4);

        private readonly string[] _modeNames = Enum.GetNames(typeof(TMode));

        private readonly List<ObjectKeyTarget> _targets = new();
        private readonly List<TKeyframe> _keyframes = new();
        private readonly List<ObjectId> _overrideIds = new();

        private EaseType _ease;
        private float _currentValue;
        private TMode _currentMode;

        public bool IsBind => _targets.Count > 0;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than one of
        // them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        protected InspectorKeyTextEffectTrackView(VisualElement root, string foldoutName, string valueLabel,
            string modeLabel, float min, float max, Type operationType,
            LevelEditor editor, OperationPool operationPool, GameData gameData, string modificationPath)
        {
            Foldout = root.Q<Foldout>(foldoutName);
            Foldout.Clear(); // remove the placeholder dummy Label the author built EditorScreen.uxml with
            Foldout.style.display = DisplayStyle.None; // hidden until Bind() - only the selected key's track shows

            var overrideToggle = new Toggle { label = "Override" };
            Foldout.Add(overrideToggle);
            _overrideToggle = new OverrideToggle(editor, operationPool, gameData, overrideToggle, modificationPath);

            // Bounds come straight from TextRules rather than from the control: the slider is how the
            // author reaches the value, so it must not be able to produce one the format rejects.
            _value = new Slider(valueLabel, min, max) { showInputField = true };
            Stretch(_value, "slider1");
            Foldout.Add(_value);

            _mode = new DropdownField(modeLabel) { choices = new List<string>(_modeNames) };
            Stretch(_mode, "dropdown1");
            Foldout.Add(_mode);

            _operationType = operationType;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _value.SubscribeCallbackValue(OnValueChanged).AddTo(_disposables);
            _mode.SubscribeCallbackValue(OnModeChanged).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<ObjectKeyTarget> targets)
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
            _currentMode = ExtractMode(_keyframes[0]);

            Foldout.style.display = DisplayStyle.Flex;
            MixedValueUI.Write(_value, !MixedValue.AllEqual(_keyframes, ExtractValue), _currentValue);
            MixedValueUI.Write(_mode, !MixedValue.AllEqual(_keyframes, ExtractMode),
                _modeNames[Convert.ToInt32(_currentMode)]);

            _overrideIds.Clear();
            for (var i = 0; i < _targets.Count; i++) _overrideIds.Add(_targets[i].ObjectId);
            _overrideToggle.Refresh(_overrideIds);
        }
        public void Unbind()
        {
            if (_targets.Count == 0) return;
            _targets.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            Foldout.style.display = DisplayStyle.None;
        }

        public void AddSetEase(GroupBuilder builder, EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            CurrentEase = ease;
            AddEdits(builder);
        }

        private void OnValueChanged(ChangeEvent<float> evt)
        {
            if (!IsBind) return;
            _currentValue = evt.newValue;
            Execute();
        }
        private void OnModeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;
            if (!Enum.TryParse<TMode>(evt.newValue, out var mode)) return;

            _currentMode = mode;
            Execute();
        }
        private void Execute()
        {
            using var group = _editor.BeginGroup(_operationPool, _gameData);
            AddEdits(group);
            group.Commit();
        }
        private void AddEdits(GroupBuilder builder)
            => KeyTrackMultiEdit.AddObjectEdits(builder, _operationType, _targets,
                target => BuildKeyframe(_currentValue, _currentMode, target.Frame, _ease));

        // A Foldout lays its children out in a COLUMN, so flexGrow alone stretches a control
        // vertically and leaves it at its content width - which is what makes a code-built field look
        // unstyled next to the UXML-declared ones. Width is the cross axis here and has to be set
        // explicitly; the margin reset matches what every dropdown declared in EditorScreen.uxml
        // carries inline (see inspector-text-type).
        private static void Stretch(VisualElement element, string ussClass)
        {
            element.AddToClassList(ussClass);
            element.style.flexGrow = 1;
            element.style.width = Length.Percent(100);
            element.style.marginTop = 0;
            element.style.marginRight = 0;
            element.style.marginBottom = 0;
            element.style.marginLeft = 0;
        }

        protected abstract List<TKeyframe> GetKeyframes(RectObject obj);
        protected abstract float ExtractValue(TKeyframe keyframe);
        protected abstract TMode ExtractMode(TKeyframe keyframe);
        protected abstract TKeyframe BuildKeyframe(float value, TMode mode, int frame, EaseType ease);

        public virtual void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
