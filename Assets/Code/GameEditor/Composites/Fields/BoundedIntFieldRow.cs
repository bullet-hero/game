using System;
using System.Threading;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Fields
{
    // Integer twin of BoundedFieldRow, kept as its own type because SliderInt/IntegerField share no
    // base with Slider/FloatField that INotifyValueChanged<T> could abstract over without boxing the
    // value at every edit. Same ValueRange, same ValueClampReporter, therefore the same switch and
    // the same wording - which is the point of duplicating the shell rather than the policy.
    //
    // Read BoundedFieldRow's header first: every decision here (own number field rather than
    // showInputField, no slider past maxSliderSpan, Bind shows the model's value untouched) is made
    // there and explained there.

    /// <summary>
    /// One int row bound to a <see cref="ValueRange"/> - Layer, ParticleCount, screen-aspect and the
    /// other whole-numbered authored fields.
    /// </summary>
    public class BoundedIntFieldRow : VisualElement, IDisposable
    {
        private const float SliderFieldWidth = 90f;

        private readonly SliderInt _slider;
        private readonly IntegerField _field;
        private readonly ValueRange _range;
        private readonly string _fieldPath;

        private readonly AsyncRunner _commitRunner;
        private readonly CompositeDisposable _disposables = new(4);
        private readonly Subject<int> _valueChanged = new();

        private int _value;

        /// <summary> Fires with the clamped value once edits settle. </summary>
        public IObservable<int> ValueChanged => _valueChanged;

        public int Value => _value;
        public ValueRange Range => _range;

        public BoundedIntFieldRow(string label, ValueRange range, float maxSliderSpan,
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
                _slider = new SliderInt(caption, (int)range.Min, (int)range.Max) { showInputField = false };
                _slider.AddToClassList("slider1");
                _slider.style.flexGrow = 1;
                Add(_slider);

                // See BoundedFieldRow for why the class is here: the number box beside a slider is
                // the same control as the one that stands alone on a wide interval, so it cannot
                // draw Unity's stock theme while its neighbour draws ours.
                _field = new IntegerField { isDelayed = true };
                _field.AddToClassList("field1");
                _field.style.width = SliderFieldWidth;
                _field.style.flexShrink = 0;
                Add(_field);

                _slider.SubscribeCallbackValue<int>(OnSliderChanged).AddTo(_disposables);
            }
            else
            {
                _field = new IntegerField(caption) { isDelayed = true };
                _field.AddToClassList("field1");
                _field.style.flexGrow = 1;
                Add(_field);
            }

            _commitRunner = new AsyncRunner(Commit, dirtyFieldDelay);
            _field.SubscribeCallbackValue<int>(OnFieldChanged).AddTo(_disposables);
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

        public void SetValueWithoutNotify(int value)
        {
            SetMixed(false);
            _value = value;
            _field.SetValueWithoutNotify(value);
            _slider?.SetValueWithoutNotify((int)_range.Clamp(value));
        }

        private void OnSliderChanged(ChangeEvent<int> evt) => Apply(_slider.value);
        private void OnFieldChanged(ChangeEvent<int> evt) => Apply(_field.value);

        private void Apply(int raw)
        {
            _value = ValueClampReporter.ApplyInt(raw, _range, _fieldPath);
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