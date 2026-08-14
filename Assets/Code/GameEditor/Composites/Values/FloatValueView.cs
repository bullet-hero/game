using System;
using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Values
{
    /// <summary> IValueView&lt;IFloat&gt; - Value (1 field) / RandomMinMax (2) / RandomMinMaxStep (3). </summary>
    public class FloatValueView : VisualElement, IValueView<IFloat>
    {
        private static readonly List<string> TypeChoices = new()
        {
            nameof(FloatType.Value), nameof(FloatType.RandomMinMax), nameof(FloatType.RandomMinMaxStep),
        };

        private readonly DropdownField _type;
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

        public bool IsBind { get; private set; }

        public FloatValueView(VisualTreeAsset template, float dirtyFieldDelay)
        {
            if (template != null) template.CloneTree(this);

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

            _type.choices = new List<string>(TypeChoices);

            _valueSingle.isDelayed = true;
            _minMaxMin.isDelayed = true;
            _minMaxMax.isDelayed = true;
            _minMaxStepMin.isDelayed = true;
            _minMaxStepMax.isDelayed = true;
            _minMaxStepStep.isDelayed = true;

            _fieldRunner = new AsyncRunner<ChangeEvent<float>>(OnFieldChanged, dirtyFieldDelay);
            _valueSingle.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _minMaxMin.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _minMaxMax.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _minMaxStepMin.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _minMaxStepMax.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _minMaxStepStep.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
        }

        public void Bind(IFloat value)
        {
            IsBind = true;
            Refresh(value);
        }
        public void Unbind()
        {
            IsBind = false;
        }

        private void Refresh(IFloat value)
        {
            _currentType = value.GetModelType();
            _type.SetValueWithoutNotify(_currentType.ToString());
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

            var newType = (FloatType)Enum.Parse(typeof(FloatType), evt.newValue);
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

            IFloat value = _currentType switch
            {
                FloatType.Value => new FloatValue(_valueSingle.value),
                FloatType.RandomMinMax => new FloatMinMax(_minMaxMin.value, _minMaxMax.value),
                FloatType.RandomMinMaxStep => new FloatMinMaxStep(_minMaxStepMin.value, _minMaxStepMax.value, _minMaxStepStep.value),
                _ => new FloatValue(0f),
            };
            _valueChanged.OnNext(value);
            return UniTask.CompletedTask;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _fieldRunner.Dispose();
            _valueChanged.Dispose();
        }
    }
}
