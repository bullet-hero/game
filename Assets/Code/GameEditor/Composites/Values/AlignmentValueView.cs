using System;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared;
using BH.Shared.Extensions;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// IValueView&lt;IVector2&gt; for alignment-shaped fields (Pivot/AnchorMin/AnchorMax/CameraPivot) -
    /// wraps a plain Vector2ValueView (Value/RandomRect/RandomRectStep/RandomCircle, unchanged) and
    /// adds a 3x3 predefined-alignment grid below it, same "click a cell to pick" convention as
    /// InspectorTextView's TextAlignmentGridWrapper (Assets/Code/Services/GameEditor/Inspector/
    /// TextAlignmentGridWrapper.cs), just emitting one of the 9 BH.Shared.alignment float2 presets
    /// (Value variant) instead of a (Horizontal, Vertical) enum pair. Clicking a preset always seeds
    /// a plain Vector2Value - Random variants have no single point to snap, so the grid only ever
    /// shows a cell as :checked when the bound value IS a Vector2Value matching that preset exactly.
    /// The "alignment-presets-extra" container below the grid is intentionally left empty - reserved
    /// for author-added custom presets later.
    /// </summary>
    public class AlignmentValueView : VisualElement, IValueView<IVector2>
    {
        private static readonly float2[] Presets =
        {
            alignment.left_top, alignment.center_top, alignment.right_top,
            alignment.left_middle, alignment.center_middle, alignment.right_middle,
            alignment.left_bottom, alignment.center_bottom, alignment.right_bottom,
        };

        private readonly Vector2ValueView _inner;
        private readonly Button[] _presetButtons = new Button[9];

        private readonly CompositeDisposable _disposables = new(10);
        private readonly Subject<IVector2> _valueChanged = new();
        public IObservable<IVector2> ValueChanged => _valueChanged;

        public bool IsBind { get; private set; }

        public AlignmentValueView(VisualTreeAsset template, VisualTreeAsset vector2Template, float dirtyFieldDelay)
        {
            if (template != null) template.CloneTree(this);

            var container = this.Q<VisualElement>("vector2-container");
            _inner = new Vector2ValueView(vector2Template, dirtyFieldDelay) { style = { flexGrow = 1 } };
            container.Add(_inner);
            _inner.ValueChanged.Subscribe(OnInnerValueChanged).AddTo(_disposables);

            _presetButtons[0] = this.Q<Button>("alignment-preset-LT");
            _presetButtons[1] = this.Q<Button>("alignment-preset-CT");
            _presetButtons[2] = this.Q<Button>("alignment-preset-RT");
            _presetButtons[3] = this.Q<Button>("alignment-preset-LM");
            _presetButtons[4] = this.Q<Button>("alignment-preset-CM");
            _presetButtons[5] = this.Q<Button>("alignment-preset-RM");
            _presetButtons[6] = this.Q<Button>("alignment-preset-LB");
            _presetButtons[7] = this.Q<Button>("alignment-preset-CB");
            _presetButtons[8] = this.Q<Button>("alignment-preset-RB");

            for (var i = 0; i < _presetButtons.Length; i++)
            {
                var preset = Presets[i];
                _disposables.Add(_presetButtons[i].SubscribeCallback<ClickEvent>(_ => OnPresetClicked(preset)));
            }
        }

        public void Bind(IVector2 value)
        {
            IsBind = true;
            _inner.Bind(value);
            RefreshPresetHighlight(value);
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
            RefreshPresetHighlight(value);
            _valueChanged.OnNext(value);
        }

        private void RefreshPresetHighlight(IVector2 value)
        {
            var point = value is Vector2Value v ? new float2(v.X, v.Y) : (float2?)null;
            for (var i = 0; i < _presetButtons.Length; i++)
                _presetButtons[i].SetCheckedPseudoState(point.HasValue && ApproximatelyEqual(point.Value, Presets[i]));
        }

        private static bool ApproximatelyEqual(float2 a, float2 b) =>
            Mathf.Approximately(a.x, b.x) && Mathf.Approximately(a.y, b.y);

        public void Dispose()
        {
            _disposables.Dispose();
            _inner.Dispose();
            _valueChanged.Dispose();
        }
    }
}
