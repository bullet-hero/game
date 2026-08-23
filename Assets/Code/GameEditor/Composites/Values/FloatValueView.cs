using System;
using System.Collections.Generic;
using System.Threading;
using BH.GameEditor.Composites.Fields;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.GameEditor.Composites.Values
{
    /// <summary> IValueView&lt;IFloat&gt; - Value (1 field) / RandomMinMax (2) / RandomMinMaxStep (3). </summary>
    public class FloatValueView : VisualElement, IValueView<IFloat>, IMixedAware
    {
        // The variants this field OFFERS, in the order the dropdown lists them - the
        // wrapper indexes this array, so it is what the value is read back out of.
        private static readonly FloatType[] TypeValues =
        {
            FloatType.Value, FloatType.RandomMinMax, FloatType.RandomMinMaxStep,
        };

        private readonly DropdownField _type;
        private readonly LocalizedEnumDropdown<FloatType> _typeChoices;
        private readonly VisualElement _panelValue;
        private readonly VisualElement _panelMinMax;
        private readonly VisualElement _panelMinMaxStep;
        private readonly FloatField _valueSingle;
        private readonly FloatField _minMaxMin;
        private readonly FloatField _minMaxMax;
        private readonly FloatField _minMaxStepMin;
        private readonly FloatField _minMaxStepMax;
        private readonly FloatField _minMaxStepStep;

        private readonly AsyncRunner<ChangeEvent<float>> _fieldRunner;
        private readonly CompositeDisposable _disposables = new(8);
        private readonly Subject<IFloat> _valueChanged = new();
        public IObservable<IFloat> ValueChanged => _valueChanged;

        private FloatType _currentType;

        // Handed over by the owning track view - the bound lives on the keyframe wrapper (ZoomKey
        // is 0..100, an AngleKey is +-1000 turns), never on the FloatValue underneath.
        private readonly ValueRange _range;
        private readonly ValueRange _magnitude;
        private readonly string _fieldPath;

        public bool IsBind { get; private set; }

        public FloatValueView(VisualTreeAsset template, float dirtyFieldDelay, ILocalizedText text,
            ValueRange range, string fieldPath = null)
        {
            if (template != null) template.CloneTree(this);

            _range = range;
            _magnitude = ValueFieldClamp.MagnitudeOf(range);
            _fieldPath = string.IsNullOrEmpty(fieldPath) ? nameof(FloatValueView) : fieldPath;

            _type = this.Q<DropdownField>("value-type");
            _panelValue = this.Q<VisualElement>("panel-value");
            _panelMinMax = this.Q<VisualElement>("panel-randomminmax");
            _panelMinMaxStep = this.Q<VisualElement>("panel-randomminmaxstep");
            _valueSingle = this.Q<FloatField>("value-single");
            _minMaxMin = this.Q<FloatField>("minmax-min");
            _minMaxMax = this.Q<FloatField>("minmax-max");
            _minMaxStepMin = this.Q<FloatField>("minmaxstep-min");
            _minMaxStepMax = this.Q<FloatField>("minmaxstep-max");
            _minMaxStepStep = this.Q<FloatField>("minmaxstep-step");

            _typeChoices = new LocalizedEnumDropdown<FloatType>(_type, text, TypeValues);

            _valueSingle.isDelayed = true;
            _minMaxMin.isDelayed = true;
            _minMaxMax.isDelayed = true;
            _minMaxStepMin.isDelayed = true;
            _minMaxStepMax.isDelayed = true;
            _minMaxStepStep.isDelayed = true;

            ValueFieldClamp.SetRangeTooltip(_valueSingle, _range);
            ValueFieldClamp.SetRangeTooltip(_minMaxMin, _range);
            ValueFieldClamp.SetRangeTooltip(_minMaxMax, _range);
            ValueFieldClamp.SetRangeTooltip(_minMaxStepMin, _range);
            ValueFieldClamp.SetRangeTooltip(_minMaxStepMax, _range);
            ValueFieldClamp.SetRangeTooltip(_minMaxStepStep, _magnitude);

            _fieldRunner = new AsyncRunner<ChangeEvent<float>>(OnFieldChanged, dirtyFieldDelay);
            _valueSingle.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _minMaxMin.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _minMaxMax.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _minMaxStepMin.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _minMaxStepMax.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _minMaxStepStep.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _typeChoices.Register().AddTo(_disposables);
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
        }

        public void Bind(IFloat value)
        {
            IsBind = true;
            Refresh(value);
        }
        // Per-component, because Bind() still supplies the baseline for whatever the targets DO
        // agree on - three positions sharing X and differing in Y have to read as the number beside
        // a dash, not as two dashes. The variant dropdown mixes independently of the numbers under
        // it: the targets can all be a plain Value and differ only numerically, or agree on every
        // number while one of them is a Random variant.
        public void SetMixed(ValueMixedMask mask)
        {
            MixedValueUI.Set(_type, mask.HasFlag(ValueMixedMask.Type));

            var mixedX = mask.HasFlag(ValueMixedMask.X);
            MixedValueUI.Set(_valueSingle, mixedX);
            MixedValueUI.Set(_minMaxMin, mixedX);
            MixedValueUI.Set(_minMaxMax, mixedX);
            MixedValueUI.Set(_minMaxStepMin, mixedX);
            MixedValueUI.Set(_minMaxStepMax, mixedX);
            MixedValueUI.Set(_minMaxStepStep, mixedX);
        }

        public void Unbind()
        {
            IsBind = false;
        }

        private void Refresh(IFloat value)
        {
            _currentType = value.GetModelType();
            _typeChoices.SetValueWithoutNotify(_currentType);
            UpdatePanels();

            switch (_currentType)
            {
                case FloatType.Value:
                    _valueSingle.SetValueWithoutNotify(((FloatValue)value).Value);
                    break;
                case FloatType.RandomMinMax:
                    var minMax = (FloatMinMax)value;
                    _minMaxMin.SetValueWithoutNotify(minMax.Min);
                    _minMaxMax.SetValueWithoutNotify(minMax.Max);
                    break;
                case FloatType.RandomMinMaxStep:
                    var minMaxStep = (FloatMinMaxStep)value;
                    _minMaxStepMin.SetValueWithoutNotify(minMaxStep.Min);
                    _minMaxStepMax.SetValueWithoutNotify(minMaxStep.Max);
                    _minMaxStepStep.SetValueWithoutNotify(minMaxStep.Step);
                    break;
            }
        }
        private void UpdatePanels()
        {
            _panelValue.style.display = _currentType == FloatType.Value ? DisplayStyle.Flex : DisplayStyle.None;
            _panelMinMax.style.display = _currentType == FloatType.RandomMinMax ? DisplayStyle.Flex : DisplayStyle.None;
            _panelMinMaxStep.style.display = _currentType == FloatType.RandomMinMaxStep ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Switching variant carries the current scalar over as a seed (e.g. Value=5 -> RandomMinMax
        // Min=Max=5) rather than resetting to 0, so the author doesn't lose their place mid-edit.
        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;

            var newType = _typeChoices.Value.Value;
            if (newType == _currentType) return;
            var seed = _currentType switch
            {
                FloatType.Value => _valueSingle.value,
                FloatType.RandomMinMax => _minMaxMin.value,
                FloatType.RandomMinMaxStep => _minMaxStepMin.value,
                _ => 0f,
            };
            IFloat newValue = newType switch
            {
                FloatType.Value => new FloatValue(seed),
                FloatType.RandomMinMax => new FloatMinMax(seed, seed),
                FloatType.RandomMinMaxStep => new FloatMinMaxStep(seed, seed, 0f),
                _ => new FloatValue(seed),
            };

            Refresh(newValue);
            _valueChanged.OnNext(newValue);
        }

        private UniTask OnFieldChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;

            // Only the visible variant's fields are clamped - see Vector2ValueView's note.
            IFloat value = _currentType switch
            {
                FloatType.Value => new FloatValue(C(_valueSingle, "value")),
                FloatType.RandomMinMax => new FloatMinMax(C(_minMaxMin, "min"), C(_minMaxMax, "max")),
                FloatType.RandomMinMaxStep => new FloatMinMaxStep(
                    C(_minMaxStepMin, "min"), C(_minMaxStepMax, "max"),
                    ValueFieldClamp.Apply(_minMaxStepStep, _magnitude, _fieldPath + ".step")),
                _ => new FloatValue(0f),
            };
            _valueChanged.OnNext(value);
            return UniTask.CompletedTask;
        }

        private float C(FloatField field, string suffix) =>
            ValueFieldClamp.Apply(field, _range, _fieldPath + "." + suffix);

        public void Dispose()
        {
            _disposables.Dispose();
            _typeChoices.Dispose();
            _fieldRunner.Dispose();
            _valueChanged.Dispose();
        }
    }
}
