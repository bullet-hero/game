using BH.GameEditor.Composites.Fields;
using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Shared.Localization;
using BH.Shared.UI;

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
    ///
    /// ThemeRef's index is a Button (text = index) + a preview square of the resolved color, not a
    /// bounded IntegerField - clicking opens the picker via the injected IThemeRefPicker (see that
    /// interface's doc comment for why it exists instead of a direct Services.GameEditor reference).
    /// </summary>
    public class Color3ValueView : VisualElement, IValueView<IColor3>, IThemeRefAware, IMixedAware
    {
        // The variants this field OFFERS, in the order the dropdown lists them - the
        // wrapper indexes this array, so it is what the value is read back out of.
        private static readonly ColorType[] TypeValues =
        {
            ColorType.Value, ColorType.ThemeRef, ColorType.RandomMinMax,
            ColorType.RandomLerp,
        };

        private readonly DropdownField _type;
        private readonly LocalizedEnumDropdown<ColorType> _typeChoices;
        private readonly VisualElement _panelValue;
        private readonly VisualElement _panelThemeRef;
        private readonly VisualElement _panelMinMax;
        private readonly Label _minMaxLabelMin, _minMaxLabelMax;
        private readonly ILocalizedText _text;

        private readonly Button _themeButton;
        private readonly VisualElement _themeSwatch;
        private readonly IThemeRefPicker _themeRefPicker;
        private readonly ColorWheelView _wheelValue;
        private readonly ColorWheelView _wheelMin;
        private readonly ColorWheelView _wheelMax;

        private readonly CompositeDisposable _disposables = new(8);
        private readonly Subject<IColor3> _valueChanged = new();
        public IObservable<IColor3> ValueChanged => _valueChanged;

        private ColorType _currentType;
        private int _themeIndexValue;
        private int _globalFrame;

        public bool IsBind { get; private set; }

        public Color3ValueView(VisualTreeAsset template, VisualTreeAsset wheelTemplate,
            IThemeRefPicker themeRefPicker, ILocalizedText text)
        {
            if (template != null) template.CloneTree(this);

            _type = this.Q<DropdownField>("value-type");
            _panelValue = this.Q<VisualElement>("panel-value");
            _panelThemeRef = this.Q<VisualElement>("panel-themeref");
            _panelMinMax = this.Q<VisualElement>("panel-randomminmax");
            _minMaxLabelMin = this.Q<Label>("minmax-label-min");
            _minMaxLabelMax = this.Q<Label>("minmax-label-max");
            _text = text;
            _themeButton = this.Q<Button>("themeref-button");
            _themeSwatch = this.Q<VisualElement>("themeref-swatch");
            _themeRefPicker = themeRefPicker;

            _typeChoices = new LocalizedEnumDropdown<ColorType>(_type, text, TypeValues);

            _wheelValue = new ColorWheelView(wheelTemplate, includeAlpha: false);
            this.Q<VisualElement>("wheel-container")?.Add(_wheelValue);
            // COMMITTED, NOT LIVE. Everything downstream of this view turns a value change into an
            // operation, and a wheel dragged across the ring emits one per frame - see
            // ColorWheelView.CommitSettleMs. The wheel itself repaints live regardless, so the
            // author still watches the colour they are picking.
            _wheelValue.ColorCommitted.Subscribe(OnWheelValueChanged).AddTo(_disposables);

            _wheelMin = new ColorWheelView(wheelTemplate, includeAlpha: false);
            this.Q<VisualElement>("wheel-container-min")?.Add(_wheelMin);
            _wheelMin.ColorCommitted.Subscribe(_ => OnMinMaxChanged()).AddTo(_disposables);

            _wheelMax = new ColorWheelView(wheelTemplate, includeAlpha: false);
            this.Q<VisualElement>("wheel-container-max")?.Add(_wheelMax);
            _wheelMax.ColorCommitted.Subscribe(_ => OnMinMaxChanged()).AddTo(_disposables);

            _themeButton.SubscribeCallback<ClickEvent>(OnThemeButtonClicked).AddTo(_disposables);
            _typeChoices.Register().AddTo(_disposables);
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
        }

        public void Bind(IColor3 value)
        {
            IsBind = true;
            Refresh(value);
        }
        // X carries the colour itself - a colour has no honest per-channel mixed reading here,
        // because the wheel is one control over all of them and a dash cannot live inside it. The
        // ThemeRef button and the wheels therefore share one flag, while the variant dropdown mixes
        // on its own axis.
        public void SetMixed(ValueMixedMask mask)
        {
            MixedValueUI.Set(_type, mask.HasFlag(ValueMixedMask.Type));

            var mixedColor = mask.HasFlag(ValueMixedMask.X);
            _wheelValue.SetMixed(mixedColor);
            _wheelMin.SetMixed(mixedColor);
            _wheelMax.SetMixed(mixedColor);
            if (mixedColor) MixedValueUI.Write(_themeButton, true, string.Empty);
            MixedValueUI.Set(_themeSwatch, mixedColor);
        }

        public void Unbind()
        {
            IsBind = false;
        }

        /// <summary> The GLOBAL frame of whatever keyframe this view is currently bound to - see
        /// IThemeRefAware. Callers must set this (directly, or already-converted from a local frame
        /// for per-object tracks) alongside/before Bind whenever the bound value could be a
        /// ThemeRef. </summary>
        public void SetGlobalFrame(int globalFrame)
        {
            _globalFrame = globalFrame;
            if (IsBind && _currentType == ColorType.ThemeRef) RefreshThemeRefDisplay();
        }

        private void Refresh(IColor3 value)
        {
            _currentType = value.GetModelType();
            _typeChoices.SetValueWithoutNotify(_currentType);
            UpdatePanels();

            switch (_currentType)
            {
                case ColorType.Value:
                    var colorValue = (Color3Value)value;
                    _wheelValue.SetColor(new Color(colorValue.R, colorValue.G, colorValue.B));
                    break;
                case ColorType.ThemeRef:
                    _themeIndexValue = ((Color3ThemeRef)value).ThemeColorIndex;
                    RefreshThemeRefDisplay();
                    break;
                // The uniform form holds the same two colours and reuses the same panel; only
                // the tag differs, and the interface carries no members to cast through.
                case ColorType.RandomMinMax:
                    var minMax = (Color3MinMax)value;
                    _wheelMin.SetColor(new Color(minMax.MinR, minMax.MinG, minMax.MinB));
                    _wheelMax.SetColor(new Color(minMax.MaxR, minMax.MaxG, minMax.MaxB));
                    break;
                case ColorType.RandomLerp:
                    var minMaxUniform = (Color3Lerp)value;
                    _wheelMin.SetColor(new Color(minMaxUniform.FromR, minMaxUniform.FromG, minMaxUniform.FromB));
                    _wheelMax.SetColor(new Color(minMaxUniform.ToR, minMaxUniform.ToG, minMaxUniform.ToB));
                    break;
            }
        }
        private void UpdatePanels()
        {
            _panelValue.style.display = _currentType == ColorType.Value ? DisplayStyle.Flex : DisplayStyle.None;
            _panelThemeRef.style.display = _currentType == ColorType.ThemeRef ? DisplayStyle.Flex : DisplayStyle.None;
            _panelMinMax.style.display = _currentType is ColorType.RandomMinMax or ColorType.RandomLerp
                ? DisplayStyle.Flex : DisplayStyle.None;

            // The two wheels are the same two wheels in both variants, so the panel is shared
            // and only its captions move: a box has a min and a max, a segment has a start and
            // an end that nothing orders. Duplicating the panel would have duplicated two colour
            // wheels to relabel them. Rewritten on EVERY refresh, not once, because these two
            // labels also carry a localized text binding for the box wording and the binding is
            // what wins whenever the panel is reattached.
            var lerp = _currentType == ColorType.RandomLerp;
            _minMaxLabelMin.text = _text.Get(lerp ? "editor_value_lerp-from" : "editor_color3-value-view_min");
            _minMaxLabelMax.text = _text.Get(lerp ? "editor_value_lerp-to" : "editor_color3-value-view_max");
        }

        private void RefreshThemeRefDisplay()
        {
            // The index stays FIRST: it is what the value actually stores, and it is what the
            // picker and the inspector's own field both show. A name is an annotation on it.
            _themeButton.text = _themeRefPicker.TryGetSlotName(_globalFrame, _themeIndexValue, out var slotName)
                ? _themeIndexValue + " - " + slotName
                : _themeIndexValue.ToString();

            // Color3's ThemeRef still resolves against the full RGBA theme matrix (Color3ThemeRef
            // just drops A when the value is consumed - see StateValuesExtensions) - the preview
            // swatch shows the same resolved color a Color4ThemeRef at this index would.
            var color = _themeRefPicker.ResolveColor(_globalFrame, _themeIndexValue);
            _themeSwatch.style.backgroundColor = color.HasValue ? new StyleColor(color.Value) : new StyleColor(StyleKeyword.Null);
        }

        // Carries the current "primary" color over as a seed when switching variant, same
        // philosophy as FloatValueView/Vector2ValueView.
        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;

            var newType = _typeChoices.Value.Value;
            if (newType == _currentType) return;
            var seed = _currentType switch
            {
                ColorType.Value => _wheelValue.CurrentColor,
                ColorType.RandomMinMax or ColorType.RandomLerp => _wheelMin.CurrentColor,
                _ => Color.white,
            };
            IColor3 newValue = newType switch
            {
                ColorType.Value => new Color3Value(seed.r, seed.g, seed.b),
                ColorType.ThemeRef => new Color3ThemeRef(ValueRules.MinThemeIndex),
                ColorType.RandomMinMax => new Color3MinMax(seed.r, seed.g, seed.b, seed.r, seed.g, seed.b),
                ColorType.RandomLerp => new Color3Lerp(seed.r, seed.g, seed.b, seed.r, seed.g, seed.b),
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
            if (!IsBind || _currentType is not (ColorType.RandomMinMax or ColorType.RandomLerp)) return;

            var min = _wheelMin.CurrentColor;
            var max = _wheelMax.CurrentColor;
            _valueChanged.OnNext(_currentType == ColorType.RandomLerp
                ? (IColor3)new Color3Lerp(min.r, min.g, min.b, max.r, max.g, max.b)
                : new Color3MinMax(min.r, min.g, min.b, max.r, max.g, max.b));
        }

        private void OnThemeButtonClicked(ClickEvent evt)
        {
            if (!IsBind || _currentType != ColorType.ThemeRef) return;
            _themeRefPicker.Open(_globalFrame, _themeIndexValue, OnThemeIndexPicked);
        }
        private void OnThemeIndexPicked(int index)
        {
            if (!IsBind || _currentType != ColorType.ThemeRef) return;

            var clamped = Mathf.Clamp(index, ValueRules.MinThemeIndex, ValueRules.MaxThemeIndex);
            _themeIndexValue = clamped;
            RefreshThemeRefDisplay();
            _valueChanged.OnNext(new Color3ThemeRef(clamped));
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _typeChoices.Dispose();
            _wheelValue.Dispose();
            _wheelMin.Dispose();
            _wheelMax.Dispose();
            _valueChanged.Dispose();
        }
    }
}
