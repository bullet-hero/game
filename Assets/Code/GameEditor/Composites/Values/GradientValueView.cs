using System;
using System.Collections.Generic;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// IValueView&lt;GradientValue&gt; - a plain Add/Remove list of Time/RGBA color-key rows and a
    /// separate Add/Remove list of Time/Alpha alpha-key rows (each capped at
    /// ValueRules.MaxGradientKeys - the two "Add" buttons hide once their own cap is reached, not
    /// just a silently-clamped count field, since this cap is a hard one: GradientValue
    /// round-trips into GradientState, a fixed-size inline struct with exactly MaxGradientKeys
    /// slots per key kind - see that struct's own FieldOffset layout) instead of a native
    /// gradient-editor popup, same reasoning as CurveValueView/ColorValueView avoiding
    /// CurveField/ColorField (Editor-only, unusable in the actual game). RGBA uses a plain
    /// Vector4Field like ColorValueView's own "Value" panel, clamped to [0,1] on every change.
    /// Row add/remove follows the same "mutate the row list in place, only Rebuild() on shape
    /// changes" shape as StringLocalizedEditorView/CurveValueView.
    /// </summary>
    public class GradientValueView : VisualElement, IValueView<GradientValue>
    {
        private static readonly List<string> ModeChoices = new()
        {
            nameof(GradientInterpolationMode.Blend), nameof(GradientInterpolationMode.Fixed), nameof(GradientInterpolationMode.PerceptualBlend),
        };
        private static readonly List<string> ColorSpaceChoices = new()
        {
            nameof(GradientColorSpace.Gamma), nameof(GradientColorSpace.Linear),
        };

        private readonly VisualElement _colorRows;
        private readonly Button _addColorKey;
        private readonly VisualElement _alphaRows;
        private readonly Button _addAlphaKey;
        private readonly DropdownField _mode;
        private readonly DropdownField _colorSpace;

        private readonly List<GradientColorKeyValue> _currentColors = new();
        private readonly List<GradientAlphaKeyValue> _currentAlphas = new();
        private readonly CompositeDisposable _disposables = new(8);
        private readonly Subject<GradientValue> _valueChanged = new();
        public IObservable<GradientValue> ValueChanged => _valueChanged;

        public bool IsBind { get; private set; }

        public GradientValueView()
        {
            var colorHeader = new Label("Color Keys");
            colorHeader.AddToClassList("text1");
            Add(colorHeader);
            _colorRows = new VisualElement { style = { flexGrow = 1 } };
            Add(_colorRows);
            _addColorKey = new Button(OnAddColorClicked) { text = "Add Color Key" };
            _addColorKey.AddToClassList("btn1");
            Add(_addColorKey);

            var alphaHeader = new Label("Alpha Keys");
            alphaHeader.AddToClassList("text1");
            Add(alphaHeader);
            _alphaRows = new VisualElement { style = { flexGrow = 1 } };
            Add(_alphaRows);
            _addAlphaKey = new Button(OnAddAlphaClicked) { text = "Add Alpha Key" };
            _addAlphaKey.AddToClassList("btn1");
            Add(_addAlphaKey);

            _mode = new DropdownField("Mode", new List<string>(ModeChoices), 0);
            _colorSpace = new DropdownField("Color Space", new List<string>(ColorSpaceChoices), 0);
            _mode.AddToClassList("dropdown1");
            _colorSpace.AddToClassList("dropdown1");
            _mode.StretchWidth();
            _colorSpace.StretchWidth();
            Add(_mode);
            Add(_colorSpace);

            _mode.SubscribeCallbackValue(OnEnumChanged).AddTo(_disposables);
            _colorSpace.SubscribeCallbackValue(OnEnumChanged).AddTo(_disposables);
        }

        public void Bind(GradientValue value)
        {
            IsBind = true;
            _currentColors.Clear();
            foreach (var key in value.ColorKeys)
                _currentColors.Add(key.Copy());
            _currentAlphas.Clear();
            foreach (var key in value.AlphaKeys)
                _currentAlphas.Add(key.Copy());

            _mode.SetValueWithoutNotify(value.Mode.ToString());
            _colorSpace.SetValueWithoutNotify(value.ColorSpace.ToString());
            RebuildColors();
            RebuildAlphas();
        }
        public void Unbind()
        {
            IsBind = false;
            _currentColors.Clear();
            _currentAlphas.Clear();
            _colorRows.Clear();
            _alphaRows.Clear();
        }

        private void RebuildColors()
        {
            _colorRows.Clear();
            for (var i = 0; i < _currentColors.Count; i++)
                _colorRows.Add(CreateColorRow(i));
            _addColorKey.style.display = _currentColors.Count < ValueRules.MaxGradientKeys ? DisplayStyle.Flex : DisplayStyle.None;
        }
        private void RebuildAlphas()
        {
            _alphaRows.Clear();
            for (var i = 0; i < _currentAlphas.Count; i++)
                _alphaRows.Add(CreateAlphaRow(i));
            _addAlphaKey.style.display = _currentAlphas.Count < ValueRules.MaxGradientKeys ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // See CurveValueView/StringLocalizedEditorView for why rows are only rebuilt on
        // Add/Remove - a plain field edit mutates the backing list in place and commits without
        // rebuilding, so typing never loses focus.
        private VisualElement CreateColorRow(int index)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1 } };
            var key = _currentColors[index];

            var time = new FloatField("Time") { value = key.Time, isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            var color = new Vector4Field("RGBA") { value = new Vector4(key.ColorHDR.R, key.ColorHDR.G, key.ColorHDR.B, key.ColorHDR.A), isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            var remove = new Button(() => OnRemoveColorClicked(index)) { text = "X" };
            remove.AddToClassList("btn-check-dangerous1");
            remove.style.width = 32;

            time.RegisterValueChangedCallback(evt => OnColorTimeChanged(index, evt.newValue));
            color.RegisterValueChangedCallback(evt => OnColorChanged(index, evt.newValue));

            row.Add(time);
            row.Add(color);
            row.Add(remove);
            return row;
        }
        private VisualElement CreateAlphaRow(int index)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1 } };
            var key = _currentAlphas[index];

            var time = new FloatField("Time") { value = key.Time, isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            var alpha = new FloatField("Alpha") { value = key.Alpha, isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            var remove = new Button(() => OnRemoveAlphaClicked(index)) { text = "X" };
            remove.AddToClassList("btn-check-dangerous1");
            remove.style.width = 32;

            time.RegisterValueChangedCallback(evt => OnAlphaTimeChanged(index, evt.newValue));
            alpha.RegisterValueChangedCallback(evt => OnAlphaChanged(index, evt.newValue));

            row.Add(time);
            row.Add(alpha);
            row.Add(remove);
            return row;
        }

        private void OnColorTimeChanged(int index, float newTime)
        {
            var clamped = Mathf.Clamp(newTime, ValueRules.MinGradientTime, ValueRules.MaxGradientTime);
            _currentColors[index] = new GradientColorKeyValue(_currentColors[index].ColorHDR, clamped);
            Commit();
        }
        private void OnColorChanged(int index, Vector4 newColor)
        {
            var c = Clamp01(newColor);
            _currentColors[index] = new GradientColorKeyValue(new ColorValue(c.x, c.y, c.z, c.w), _currentColors[index].Time);
            Commit();
        }
        private void OnAlphaTimeChanged(int index, float newTime)
        {
            var clamped = Mathf.Clamp(newTime, ValueRules.MinGradientTime, ValueRules.MaxGradientTime);
            _currentAlphas[index] = new GradientAlphaKeyValue { Alpha = _currentAlphas[index].Alpha, Time = clamped };
            Commit();
        }
        private void OnAlphaChanged(int index, float newAlpha)
        {
            var clamped = Mathf.Clamp01(newAlpha);
            _currentAlphas[index] = new GradientAlphaKeyValue { Alpha = clamped, Time = _currentAlphas[index].Time };
            Commit();
        }
        private void OnAddColorClicked()
        {
            if (!IsBind || _currentColors.Count >= ValueRules.MaxGradientKeys) return;
            _currentColors.Add(new GradientColorKeyValue(ColorValue.white, 0f));
            RebuildColors();
            Commit();
        }
        private void OnRemoveColorClicked(int index)
        {
            if (!IsBind) return;
            _currentColors.RemoveAt(index);
            RebuildColors();
            Commit();
        }
        private void OnAddAlphaClicked()
        {
            if (!IsBind || _currentAlphas.Count >= ValueRules.MaxGradientKeys) return;
            _currentAlphas.Add(new GradientAlphaKeyValue { Alpha = 1f, Time = 0f });
            RebuildAlphas();
            Commit();
        }
        private void OnRemoveAlphaClicked(int index)
        {
            if (!IsBind) return;
            _currentAlphas.RemoveAt(index);
            RebuildAlphas();
            Commit();
        }
        private void OnEnumChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;
            Commit();
        }

        private static Vector4 Clamp01(Vector4 value) => new(
            Mathf.Clamp01(value.x), Mathf.Clamp01(value.y), Mathf.Clamp01(value.z), Mathf.Clamp01(value.w));

        private void Commit()
        {
            var mode = (GradientInterpolationMode)Enum.Parse(typeof(GradientInterpolationMode), _mode.value);
            var colorSpace = (GradientColorSpace)Enum.Parse(typeof(GradientColorSpace), _colorSpace.value);
            _valueChanged.OnNext(new GradientValue(_currentColors.CopyList(), _currentAlphas.CopyList(), mode, colorSpace));
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _valueChanged.Dispose();
        }
    }
}
