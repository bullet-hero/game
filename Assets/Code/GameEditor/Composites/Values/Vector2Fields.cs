using System;
using System.Threading;
using BH.GameEditor.Composites.Fields;
using BH.SDK.Models.Values;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// Reusable "X/Y FloatField pair" building block - not itself an IValueView, just field
    /// plumbing. Used both as Vector2ValueView's "Value" variant panel and directly (twice, for
    /// Tilling/Offset) by InspectorKeyUVView, since UVKey's fields are concrete Vector2Value
    /// (no polymorphic type dropdown needed there at all).
    /// </summary>
    public class Vector2Fields : VisualElement, IDisposable
    {
        private readonly FloatField _x;
        private readonly FloatField _y;

        private readonly AsyncRunner<ChangeEvent<float>> _xRunner;
        private readonly AsyncRunner<ChangeEvent<float>> _yRunner;

        private readonly Subject<Vector2Value> _valueChanged = new();
        public IObservable<Vector2Value> ValueChanged => _valueChanged;

        private readonly CompositeDisposable _disposables = new(4);
        private readonly ValueRange _range;
        private readonly string _fieldPath;

        /// <param name="range">Allowed interval for both components; <see cref="ValueRange.Unbounded"/>
        /// where the SDK states no bound for this field.</param>
        /// <param name="fieldPath">What a clamp report names, e.g. "UV.Tilling".</param>
        public Vector2Fields(VisualTreeAsset template, float dirtyFieldDelay,
            ValueRange range, string fieldPath = null)
        {
            if (template != null) template.CloneTree(this);

            _range = range;
            _fieldPath = string.IsNullOrEmpty(fieldPath) ? nameof(Vector2Fields) : fieldPath;

            _x = this.Q<FloatField>("field-x") ?? new FloatField("X");
            _y = this.Q<FloatField>("field-y") ?? new FloatField("Y");
            if (template == null)
            {
                Add(_x);
                Add(_y);
            }
            _x.isDelayed = true;
            _y.isDelayed = true;
            ValueFieldClamp.SetRangeTooltip(_x, _range);
            ValueFieldClamp.SetRangeTooltip(_y, _range);

            _xRunner = new AsyncRunner<ChangeEvent<float>>(OnFieldChanged, dirtyFieldDelay);
            _yRunner = new AsyncRunner<ChangeEvent<float>>(OnFieldChanged, dirtyFieldDelay);
            _x.SubscribeCallbackValue(_xRunner.CallAsync).AddTo(_disposables);
            _y.SubscribeCallbackValue(_yRunner.CallAsync).AddTo(_disposables);
        }

        // Per component, because a selection can share an X and differ in Y - the honest reading is
        // the number beside a dash, not two dashes.
        public void SetMixed(ValueMixedMask mask)
        {
            MixedValueUI.Set(_x, mask.HasFlag(ValueMixedMask.X));
            MixedValueUI.Set(_y, mask.HasFlag(ValueMixedMask.Y));
        }

        public void SetValue(float x, float y)
        {
            _x.SetValueWithoutNotify(x);
            _y.SetValueWithoutNotify(y);
        }
        public (float x, float y) GetValue() => (_x.value, _y.value);

        private UniTask OnFieldChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            var x = ValueFieldClamp.Apply(_x, _range, _fieldPath + ".x");
            var y = ValueFieldClamp.Apply(_y, _range, _fieldPath + ".y");
            _valueChanged.OnNext(new Vector2Value(x, y));
            return UniTask.CompletedTask;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _xRunner.Dispose();
            _yRunner.Dispose();
            _valueChanged.Dispose();
        }
    }
}
