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
    /// IValueView&lt;IColor&gt; - Value (RGBA) / ThemeRef (theme index) / RandomMinMax (2x RGBA).
    /// UnityEngine.UIElements has no runtime color picker (ColorField only exists in the
    /// Editor-only UnityEditor.UIElements, unusable here since this UI runs in the actual game,
    /// not a Unity Editor window) - RGBA is edited as 4 plain floats via Vector4Field instead
    /// (x=R, y=G, z=B, w=A), clamped to [0,1] on every change.
    /// </summary>
    public class ColorValueView : VisualElement, IValueView<IColor>
    {
        private static readonly List<string> TypeChoices = new()
        {
            nameof(ColorType.Value), nameof(ColorType.ThemeRef), nameof(ColorType.RandomMinMax),
        };

        private readonly DropdownField _type;
        private readonly VisualElement _panelValue;
        private readonly VisualElement _panelThemeRef;
        private readonly VisualElement _panelMinMax;

        private readonly Vector4Field _valueColor;
        private readonly IntegerField _themeIndex;
        private readonly Vector4Field _minMaxMin;
        private readonly Vector4Field _minMaxMax;

        private readonly AsyncRunner<ChangeEvent<Vector4>> _colorRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _intRunner;
        private readonly CompositeDisposable _disposables = new(8);
        private readonly Subject<IColor> _valueChanged = new();
        public IObservable<IColor> ValueChanged => _valueChanged;

        private ColorType _currentType;

        public bool IsBind { get; private set; }

        public ColorValueView(VisualTreeAsset template, float dirtyFieldDelay)
        {
            if (template != null) template.CloneTree(this);

            _type = this.Q<DropdownField>("value-type");
            _panelValue = this.Q<VisualElement>("panel-value");
            _panelThemeRef = this.Q<VisualElement>("panel-themeref");
            _panelMinMax = this.Q<VisualElement>("panel-randomminmax");

            _valueColor = this.Q<Vector4Field>("value-color");
            _themeIndex = this.Q<IntegerField>("themeref-index");
            _minMaxMin = this.Q<Vector4Field>("minmax-min");
            _minMaxMax = this.Q<Vector4Field>("minmax-max");

            _type.choices = new List<string>(TypeChoices);
            _themeIndex.isDelayed = true;

            _colorRunner = new AsyncRunner<ChangeEvent<Vector4>>(OnColorFieldChanged, dirtyFieldDelay);
            _intRunner = new AsyncRunner<ChangeEvent<int>>(OnThemeIndexChanged, dirtyFieldDelay);
            _valueColor.SubscribeCallbackValue(_colorRunner.CallAsync).AddTo(_disposables);
            _minMaxMin.SubscribeCallbackValue(_colorRunner.CallAsync).AddTo(_disposables);
            _minMaxMax.SubscribeCallbackValue(_colorRunner.CallAsync).AddTo(_disposables);
            _themeIndex.SubscribeCallbackValue(_intRunner.CallAsync).AddTo(_disposables);
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
        }

        public void Bind(IColor value)
        {
            IsBind = true;
            Refresh(value);
        }
        public void Unbind()
        {
            IsBind = false;
        }

        private void Refresh(IColor value)
        {
            _currentType = value.GetModelType();
            _type.SetValueWithoutNotify(_currentType.ToString());
            UpdatePanels();

            switch (_currentType)
            {
                case ColorType.Value:
                    _valueColor.SetValueWithoutNotify(ToVector4((ColorValue)value));
                    break;
                case ColorType.ThemeRef:
                    _themeIndex.SetValueWithoutNotify(((ColorThemeRef)value).ThemeColorIndex);
                    break;
                case ColorType.RandomMinMax:
                    var minMax = (ColorMinMax)value;
                    _minMaxMin.SetValueWithoutNotify(new Vector4(minMax.MinR, minMax.MinG, minMax.MinB, minMax.MinA));
                    _minMaxMax.SetValueWithoutNotify(new Vector4(minMax.MaxR, minMax.MaxG, minMax.MaxB, minMax.MaxA));
                    break;
            }
        }
        private void UpdatePanels()
        {
            _panelValue.style.display = _currentType == ColorType.Value ? DisplayStyle.Flex : DisplayStyle.None;
            _panelThemeRef.style.display = _currentType == ColorType.ThemeRef ? DisplayStyle.Flex : DisplayStyle.None;
            _panelMinMax.style.display = _currentType == ColorType.RandomMinMax ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static Vector4 ToVector4(ColorValue value) => new(value.R, value.G, value.B, value.A);
        private static Vector4 Clamp01(Vector4 value) => new(
            Mathf.Clamp01(value.x), Mathf.Clamp01(value.y), Mathf.Clamp01(value.z), Mathf.Clamp01(value.w));

        // Carries the current "primary" color over as a seed when switching variant, same
        // philosophy as FloatValueView/Vector2ValueView.
        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;

            var newType = (ColorType)Enum.Parse(typeof(ColorType), evt.newValue);
            var seed = _currentType switch
            {
                ColorType.Value => _valueColor.value,
                ColorType.RandomMinMax => _minMaxMin.value,
                _ => Vector4.one,
            };
            IColor newValue = newType switch
            {
                ColorType.Value => new ColorValue(seed.x, seed.y, seed.z, seed.w),
                ColorType.ThemeRef => new ColorThemeRef(ValueRules.MinThemeIndex),
                ColorType.RandomMinMax => new ColorMinMax(seed.x, seed.y, seed.z, seed.w, seed.x, seed.y, seed.z, seed.w),
                _ => new ColorValue(seed.x, seed.y, seed.z, seed.w),
            };

            Refresh(newValue);
            _valueChanged.OnNext(newValue);
        }

        private UniTask OnColorFieldChanged(ChangeEvent<Vector4> evt, CancellationToken token)
        {
            if (!IsBind || _currentType == ColorType.ThemeRef) return UniTask.CompletedTask;

            var min = Clamp01(_minMaxMin.value);
            var max = Clamp01(_minMaxMax.value);
            var single = Clamp01(_valueColor.value);
            _minMaxMin.SetValueWithoutNotify(min);
            _minMaxMax.SetValueWithoutNotify(max);
            _valueColor.SetValueWithoutNotify(single);

            IColor value = _currentType == ColorType.RandomMinMax
                ? new ColorMinMax(min.x, min.y, min.z, min.w, max.x, max.y, max.z, max.w)
                : new ColorValue(single.x, single.y, single.z, single.w);

            _valueChanged.OnNext(value);
            return UniTask.CompletedTask;
        }
        private UniTask OnThemeIndexChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!IsBind || _currentType != ColorType.ThemeRef) return UniTask.CompletedTask;

            // Reads _themeIndex.value (live field), NOT evt.newValue - ChangeEvent<T> is pooled by
            // UI Toolkit and reset once dispatch finishes, so evt.newValue after the AsyncRunner's
            // debounce delay would read stale/reset data.
            var clamped = Mathf.Clamp(_themeIndex.value, ValueRules.MinThemeIndex, ValueRules.MaxThemeIndex);
            _themeIndex.SetValueWithoutNotify(clamped);
            _valueChanged.OnNext(new ColorThemeRef(clamped));
            return UniTask.CompletedTask;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _colorRunner.Dispose();
            _intRunner.Dispose();
            _valueChanged.Dispose();
        }
    }
}
