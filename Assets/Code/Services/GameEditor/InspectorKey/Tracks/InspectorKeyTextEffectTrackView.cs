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

        private ObjectId _objectId;
        private int _frame;
        private EaseType _ease;
        private float _currentValue;
        private TMode _currentMode;

        public bool IsBind { get; private set; }
        public EaseType CurrentEase => _ease;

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
            _currentMode = ExtractMode(keyframe);

            IsBind = true;
            Foldout.style.display = DisplayStyle.Flex;
            _value.SetValueWithoutNotify(_currentValue);
            _mode.SetValueWithoutNotify(_modeNames[Convert.ToInt32(_currentMode)]);
            _overrideToggle.Refresh(_objectId);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            Foldout.style.display = DisplayStyle.None;
        }

        /// <summary> Re-executes the same keyframe under a new Ease (InspectorKeyView's Ease picker). </summary>
        public void SetEase(EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            Execute();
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
            var keyframe = BuildKeyframe(_currentValue, _currentMode, _frame, _ease);
            var operation = _operationPool.Get(_operationType);
            ((IKeyframeValueOperation)operation).Init(_objectId, _frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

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
        protected abstract float ExtractValue(TKeyframe keyframe);
        protected abstract TMode ExtractMode(TKeyframe keyframe);
        protected abstract TKeyframe BuildKeyframe(float value, TMode mode, int frame, EaseType ease);

        public virtual void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
