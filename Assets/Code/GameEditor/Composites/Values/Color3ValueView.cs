using System;
using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// IValueView&lt;IColor3&gt; - Value (RGB) / ThemeRef (theme index) / RandomMinMax (2x RGB).
    /// UnityEngine.UIElements has no runtime color picker (ColorField only exists in the
    /// Editor-only UnityEditor.UIElements, unusable here since this UI runs in the actual game,
    /// not a Unity Editor window) - every RGB field (Value's single color, RandomMinMax's Min/Max)
    /// is a ColorWheelView (includeAlpha: false - alpha is not part of IColor3, always implicitly 1)
    /// instead of a plain Vector3Field; each wheel bundles its own R/G/B sliders alongside the
    /// hue-ring/SV-square, so no separate numeric field exists next to it.
    /// </summary>
    public class Color3ValueView : VisualElement, IValueView<IColor3>
    {
        private static readonly List<string> TypeChoices = new()
        {
            nameof(ColorType.Value), nameof(ColorType.ThemeRef), nameof(ColorType.RandomMinMax),
        };

        private readonly DropdownField _type;
        private readonly VisualElement _panelValue;
        private readonly VisualElement _panelThemeRef;
        private readonly VisualElement _panelMinMax;

        private readonly IntegerField _themeIndex;
        private readonly ColorWheelView _wheelValue;
        private readonly ColorWheelView _wheelMin;
        private readonly ColorWheelView _wheelMax;

        private readonly AsyncRunner<ChangeEvent<int>> _intRunner;
        private readonly CompositeDisposable _disposables = new(8);
        private readonly Subject<IColor3> _valueChanged = new();
        public IObservable<IColor3> ValueChanged => _valueChanged;

        private ColorType _currentType;

        public bool IsBind { get; private set; }

        public Color3ValueView(VisualTreeAsset template, VisualTreeAsset wheelTemplate, float dirtyFieldDelay)
        {
            if (template != null) template.CloneTree(this);

            _type = this.Q<DropdownField>("value-type");
            _panelValue = this.Q<VisualElement>("panel-value");
            _panelThemeRef = this.Q<VisualElement>("panel-themeref");
            _panelMinMax = this.Q<VisualElement>("panel-randomminmax");
            _themeIndex = this.Q<IntegerField>("themeref-index");

            _type.choices = new List<string>(TypeChoices);
            _themeIndex.isDelayed = true;

            _wheelValue = new ColorWheelView(wheelTemplate, includeAlpha: false);
            this.Q<VisualElement>("wheel-container")?.Add(_wheelValue);
            _wheelValue.ColorChanged.Subscribe(OnWheelValueChanged).AddTo(_disposables);

            _wheelMin = new ColorWheelView(wheelTemplate, includeAlpha: false);
            this.Q<VisualElement>("wheel-container-min")?.Add(_wheelMin);
            _wheelMin.ColorChanged.Subscribe(_ => OnMinMaxChanged()).AddTo(_disposables);

            _wheelMax = new ColorWheelView(wheelTemplate, includeAlpha: false);
            this.Q<VisualElement>("wheel-container-max")?.Add(_wheelMax);
            _wheelMax.ColorChanged.Subscribe(_ => OnMinMaxChanged()).AddTo(_disposables);

            _intRunner = new AsyncRunner<ChangeEvent<int>>(OnThemeIndexChanged, dirtyFieldDelay);
            _themeIndex.SubscribeCallbackValue(_intRunner.CallAsync).AddTo(_disposables);
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
        }

        public void Bind(IColor3 value)
        {
            IsBind = true;
            Refresh(value);
        }
        public void Unbind()
        {
            IsBind = false;
        }

        private void Refresh(IColor3 value)
        {
            _currentType = value.GetModelType();
            _type.SetValueWithoutNotify(_currentType.ToString());
            UpdatePanels();

            switch (_currentType)
            {
                case ColorType.Value:
                    var colorValue = (Color3Value)value;
                    _wheelValue.SetColor(new Color(colorValue.R, colorValue.G, colorValue.B));
                    break;
                case ColorType.ThemeRef:
                    _themeIndex.SetValueWithoutNotify(((Color3ThemeRef)value).ThemeColorIndex);
                    break;
                case ColorType.RandomMinMax:
                    var minMax = (Color3MinMax)value;
                    _wheelMin.SetColor(new Color(minMax.MinR, minMax.MinG, minMax.MinB));
                    _wheelMax.SetColor(new Color(minMax.MaxR, minMax.MaxG, minMax.MaxB));
                    break;
            }
        }
        private void UpdatePanels()
        {
            _panelValue.style.display = _currentType == ColorType.Value ? DisplayStyle.Flex : DisplayStyle.None;
            _panelThemeRef.style.display = _currentType == ColorType.ThemeRef ? DisplayStyle.Flex : DisplayStyle.None;
            _panelMinMax.style.display = _currentType == ColorType.RandomMinMax ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Carries the current "primary" color over as a seed when switching variant, same
        // philosophy as FloatValueView/Vector2ValueView.
        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;

            var newType = (ColorType)Enum.Parse(typeof(ColorType), evt.newValue);
            var seed = _currentType switch
            {
                ColorType.Value => _wheelValue.CurrentColor,
                ColorType.RandomMinMax => _wheelMin.CurrentColor,
                _ => Color.white,
            };
            IColor3 newValue = newType switch
            {
                ColorType.Value => new Color3Value(seed.r, seed.g, seed.b),
                ColorType.ThemeRef => new Color3ThemeRef(ValueRules.MinThemeIndex),
                ColorType.RandomMinMax => new Color3MinMax(seed.r, seed.g, seed.b, seed.r, seed.g, seed.b),
                _ => new Color3Value(seed.r, seed.g, seed.b),
            };

            Refresh(newValue);
            _valueChanged.OnNext(newValue);
        }

        private void OnWheelValueChanged(Color color)
        {
            if (!IsBind || _currentType != ColorType.Value) return;
            _valueChanged.OnNext(new Color3Value(color.r, color.g, color.b));
        }
        private void OnMinMaxChanged()
        {
            if (!IsBind || _currentType != ColorType.RandomMinMax) return;

            var min = _wheelMin.CurrentColor;
            var max = _wheelMax.CurrentColor;
            _valueChanged.OnNext(new Color3MinMax(min.r, min.g, min.b, max.r, max.g, max.b));
        }

        private UniTask OnThemeIndexChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!IsBind || _currentType != ColorType.ThemeRef) return UniTask.CompletedTask;

            // Reads _themeIndex.value (live field), NOT evt.newValue - ChangeEvent<T> is pooled by
            // UI Toolkit and reset once dispatch finishes, so evt.newValue after the AsyncRunner's
            // debounce delay would read stale/reset data.
            var clamped = Mathf.Clamp(_themeIndex.value, ValueRules.MinThemeIndex, ValueRules.MaxThemeIndex);
            _themeIndex.SetValueWithoutNotify(clamped);
            _valueChanged.OnNext(new Color3ThemeRef(clamped));
            return UniTask.CompletedTask;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _intRunner.Dispose();
            _wheelValue.Dispose();
            _wheelMin.Dispose();
            _wheelMax.Dispose();
            _valueChanged.Dispose();
        }
    }
}
