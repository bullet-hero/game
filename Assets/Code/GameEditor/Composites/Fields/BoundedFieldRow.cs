using System;
using System.Threading;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Fields
{
    // Two controls, one value, and both have to be right - a slider alone cannot express 3.47 and a
    // number field alone never shows the author where 3.47 sits inside what is allowed.
    //
    // The number field is built here rather than turned on via Slider.showInputField, and that is
    // the whole reason this type exists instead of a two-line helper: the built-in one clamps
    // silently INSIDE the slider before any ChangeEvent leaves it, so the value the author actually
    // typed never reaches us and there is nothing left to report. Owning the field is what makes
    // ValueClampReporter able to say anything at all.
    //
    // A wide interval gets no slider. Position is +-10000 and the generic value range is +-1e6: at
    // that width one pixel of travel is tens of units, so the slider is not an imprecise editor, it
    // is a wrong one. The cutoff is the caller's (EditorSettings.Inspector.MaxSliderSpan), not a constant
    // here, because it is a display preference rather than a property of the data.

    /// <summary>
    /// One float row bound to a <see cref="ValueRange"/>: a slider plus a number field for a narrow
    /// interval, a number field alone for a wide or unbounded one. Every commit passes through
    /// <see cref="ValueClampReporter"/>, so a value outside the SDK's own rule cannot leave here.
    /// </summary>
    public class BoundedFieldRow : VisualElement, IDisposable
    {
        // The number field sitting beside a slider carries no label of its own, so it only needs to
        // fit the digits. Kept local rather than on EditorSettings: it is geometry of this one row,
        // the same call GizmosShapeFactory makes for its own handle sizes.
        private const float SliderFieldWidth = 90f;

        private readonly Slider _slider;
        private readonly FloatField _field;
        private readonly ValueRange _range;
        private readonly string _fieldPath;

        private readonly AsyncRunner _commitRunner;
        private readonly CompositeDisposable _disposables = new(4);
        private readonly Subject<float> _valueChanged = new();

        private float _value;

        /// <summary> Fires with the clamped, snapped value once edits settle. </summary>
        public IObservable<float> ValueChanged => _valueChanged;

        public float Value => _value;
        public ValueRange Range => _range;

        /// <param name="label">Row caption; the interval and unit are appended to it.</param>
        /// <param name="maxSliderSpan">Widest interval still worth a slider.</param>
        /// <param name="dirtyFieldDelay">Debounce before <see cref="ValueChanged"/> fires, so one
        /// slider drag is a handful of operations rather than one per frame.</param>
        /// <param name="fieldPath">What a clamp report names, e.g. "Bloom.Intensity". Defaults to the label.</param>
        public BoundedFieldRow(string label, ValueRange range, float maxSliderSpan,
            float dirtyFieldDelay, string fieldPath = null)
        {
            _range = range;
            _fieldPath = string.IsNullOrEmpty(fieldPath) ? label : fieldPath;

            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.flexGrow = 1;

            var caption = BuildCaption(label, range);
            var useSlider = range.IsBounded && range.Span > 0f && range.Span <= maxSliderSpan;

            if (useSlider)
            {
                _slider = new Slider(caption, range.Min, range.Max) { showInputField = false };
                _slider.AddToClassList("slider1");
                _slider.style.flexGrow = 1;
                Add(_slider);

                // `field1` HERE TOO, and it was the one control in this row that never got it: a
                // number box beside the slider is the same number box as the one that replaces the
                // whole row when the interval is too wide, so it cannot be left drawing Unity's own
                // theme - a stock grey input next to a styled track is what "the styles never
                // applied" looks like. The width stays inline; that is geometry, not appearance.
                _field = new FloatField { isDelayed = true };
                _field.AddToClassList("field1");
                _field.style.width = SliderFieldWidth;
                _field.style.flexShrink = 0;
                Add(_field);

                _slider.SubscribeCallbackValue<float>(OnSliderChanged).AddTo(_disposables);
            }
            else
            {
                _field = new FloatField(caption) { isDelayed = true };
                _field.AddToClassList("field1");
                _field.style.flexGrow = 1;
                Add(_field);
            }

            _commitRunner = new AsyncRunner(Commit, dirtyFieldDelay);
            _field.SubscribeCallbackValue<float>(OnFieldChanged).AddTo(_disposables);
        }

        // The caption is BUILT from the label rather than being it - the interval and the unit are
        // appended - so a row cannot be re-captioned by writing a label onto whichever control it
        // happens to hold. Which control that is depends on the range, and only this type knows.

        /// <summary> Re-captions the row, keeping the interval and unit it appends. </summary>
        public void SetLabel(string label)
        {
            var caption = BuildCaption(label, _range);
            if (_slider != null) _slider.label = caption;
            else _field.label = caption;
        }

        private static string BuildCaption(string label, ValueRange range)
        {
            var described = range.Describe();
            var caption = string.IsNullOrEmpty(described) ? label : $"{label} {described}";
            return range.Unit == null ? caption : $"{caption} {range.Unit}";
        }

        // "The bound targets disagree about this number." Cleared by SetValueWithoutNotify below,
        // because a row left flagged shows a dash over a perfectly good value for the rest of the
        // session. The slider deliberately stays interactive while mixed: the first drag commits an
        // absolute value to every target, which is the whole point of editing from a mixed state.
        public void SetMixed(bool mixed)
        {
            MixedValueUI.Set(_field, mixed);
            MixedValueUI.Set(_slider, mixed);
        }

        // Bind shows what the model actually holds, out of range included, and reports nothing: an
        // existing level's bad number is not something the author just did, and rewriting it here
        // would be an edit nobody asked for and no operation could undo. The slider cannot
        // represent it, so it pins to its own bound while the field keeps the truth - the first
        // real edit is what brings the two back together, through Apply.
        public void SetValueWithoutNotify(float value)
        {
            SetMixed(false);
            _value = value;
            _field.SetValueWithoutNotify(value);
            _slider?.SetValueWithoutNotify(_range.Clamp(value));
        }

        private void OnSliderChanged(ChangeEvent<float> evt) => Apply(_slider.value);
        private void OnFieldChanged(ChangeEvent<float> evt) => Apply(_field.value);

        // Always reads the control's own current value rather than the event's - ChangeEvent<T> is
        // pooled and reset by the time a debounced callback runs (see Services.GameEditor's
        // AsyncRunner note), and both controls are written back here anyway.
        private void Apply(float raw)
        {
            _value = ValueClampReporter.Apply(raw, _range, _fieldPath);
            _field.SetValueWithoutNotify(_value);
            _slider?.SetValueWithoutNotify(_value);
            _commitRunner.CallAsync();
        }

        private UniTask Commit(CancellationToken token)
        {
            _valueChanged.OnNext(_value);
            return UniTask.CompletedTask;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _commitRunner.Dispose();
            _valueChanged.Dispose();
        }
    }
}