using System;
using BH.GameEditor.Composites.Fields;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using UniRx;
using Unity.Mathematics;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// IValueView&lt;IVector2&gt; for alignment-shaped fields (Pivot/AnchorMin/AnchorMax/CameraPivot) -
    /// wraps a plain Vector2ValueView (Value/RandomRect/RandomRectStep/RandomCircle, unchanged) and
    /// an AlignmentPresetsView (the preset-button grid, its own dedicated template/view - see that
    /// class) below it, same "click a cell to pick" convention as InspectorTextView's
    /// TextAlignmentGridWrapper (Assets/Code/Services/GameEditor/Inspector/TextAlignmentGridWrapper.cs),
    /// just emitting one of AlignmentPresetsView's float2 presets (Value variant) instead of a
    /// (Horizontal, Vertical) enum pair. Clicking a preset always seeds a plain Vector2Value -
    /// Random variants have no single point to snap, so the grid only ever shows a cell as :checked
    /// when the bound value IS a Vector2Value matching that preset exactly.
    /// </summary>
    public class AlignmentValueView : VisualElement, IValueView<IVector2>, IMixedAware
    {
        private readonly Vector2ValueView _inner;
        private readonly AlignmentPresetsView _presets;

        private readonly CompositeDisposable _disposables = new(4);
        private readonly Subject<IVector2> _valueChanged = new();
        public IObservable<IVector2> ValueChanged => _valueChanged;

        public bool IsBind { get; private set; }

        public AlignmentValueView(VisualTreeAsset template, VisualTreeAsset vector2Template,
            VisualTreeAsset presetsTemplate, float dirtyFieldDelay, ILocalizedText text,
            ValueRange range, string fieldPath = null,
            System.Collections.Generic.IReadOnlyList<ShapePivotPreset> shapePresets = null)
        {
            if (template != null) template.CloneTree(this);

            var container = this.Q<VisualElement>("vector2-container");
            _inner = new Vector2ValueView(vector2Template, dirtyFieldDelay, text, range, fieldPath) { style = { flexGrow = 1 } };
            container.Add(_inner);
            _inner.ValueChanged.Subscribe(OnInnerValueChanged).AddTo(_disposables);

            var presetsContainer = this.Q<VisualElement>("alignment-presets-container");
            _presets = new AlignmentPresetsView(presetsTemplate, shapePresets);
            presetsContainer.Add(_presets);
            _presets.Picked.Subscribe(OnPresetClicked).AddTo(_disposables);
        }

        /// <summary> Replaces the preset grid's shape column - see AlignmentPresetsView.
        /// Call it BEFORE Bind: a fresh button starts unhighlighted, and Bind is what puts the
        /// :checked state back onto whichever cell the bound value sits on. </summary>
        public void SetShapePresets(System.Collections.Generic.IReadOnlyList<ShapePivotPreset> presets)
            => _presets.SetShapePresets(presets);

        public void Bind(IVector2 value)
        {
            IsBind = true;
            _inner.Bind(value);
            RefreshPresetHighlight(value);
        }
        // Forwarded straight to the inner Vector2 editor, and the preset grid clears: a 13-cell
        // grid has no cell meaning "several answers", so none highlighted is the honest reading -
        // AlignmentPresetsView.SetCurrent(null) already expressed exactly that.
        public void SetMixed(ValueMixedMask mask)
        {
            _inner.SetMixed(mask);
            if (mask != ValueMixedMask.None) _presets.SetCurrent(null);
        }

        public void Unbind()
        {
            IsBind = false;
            _inner.Unbind();
        }

        private void OnInnerValueChanged(IVector2 value)
        {
            RefreshPresetHighlight(value);
            _valueChanged.OnNext(value);
        }

        private void OnPresetClicked(float2 preset)
        {
            if (!IsBind) return;

            var value = new Vector2Value(preset.x, preset.y);
            _inner.Bind(value); // re-displays the inner view's dropdown/X-Y fields for the new value
            _presets.SetCurrent(preset);
            _valueChanged.OnNext(value);
        }

        private void RefreshPresetHighlight(IVector2 value)
        {
            var point = value is Vector2Value v ? new float2(v.X, v.Y) : (float2?)null;
            _presets.SetCurrent(point);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _inner.Dispose();
            _presets.Dispose();
            _valueChanged.Dispose();
        }
    }
}
