using System;
using System.Collections.Generic;
using BH.SDK;
using BH.Shared;
using BH.Shared.Extensions;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Values
{
    /// <summary>
    /// Preset grid for alignment-shaped IVector2 fields: nine anchors plus centre-of-mass presets (<see
    /// cref="ShapePivotPreset"/>). Emits only preset points (SetCurrent/Picked).
    /// </summary>
    public class AlignmentPresetsView : VisualElement, IDisposable
    {
        // The anchor grid is fixed (nine anchors a rectangle HAS); the shape column is built from data, as
        // the built-in forms grew from four to six.
        private static readonly float2[] AnchorPresets =
        {
            alignment.left_top, alignment.center_top, alignment.right_top,
            alignment.left_middle, alignment.center_middle, alignment.right_middle,
            alignment.left_bottom, alignment.center_bottom, alignment.right_bottom,
        };

        private static readonly string[] AnchorButtonNames =
        {
            "alignment-preset-LT", "alignment-preset-CT", "alignment-preset-RT",
            "alignment-preset-LM", "alignment-preset-CM", "alignment-preset-RM",
            "alignment-preset-LB", "alignment-preset-CB", "alignment-preset-RB",
        };

        /// <summary> How many shape buttons sit on one row before the column wraps. </summary>
        private const int ShapeColumns = 2;

        private readonly List<Button> _buttons = new(16);
        private readonly List<float2> _values = new(16);
        private readonly CompositeDisposable _disposables = new(16);
        private readonly CompositeDisposable _shapeDisposables = new(8);
        private readonly Subject<float2> _picked = new();

        // The anchor grid's entries always come first and never move, so one count is the whole
        // bookkeeping a rebuild needs - everything at or past it belongs to the shape column and is
        // what SetShapePresets replaces.
        private int _anchorCount;

        /// <summary> Fires whenever a preset button is clicked, with that preset's fixed float2 value. </summary>
        public IObservable<float2> Picked => _picked;

        public AlignmentPresetsView(VisualTreeAsset template,
            IReadOnlyList<ShapePivotPreset> shapePresets = null)
        {
            if (template != null) template.CloneTree(this);

            for (var i = 0; i < AnchorButtonNames.Length; i++)
            {
                var button = this.Q<Button>(AnchorButtonNames[i]);
                if (button == null) continue;

                Register(button, AnchorPresets[i]);
            }

            _anchorCount = _buttons.Count;
            SetShapePresets(shapePresets);
        }

        // The shape column is not fixed for the session: a level's OWN shape gets a button only while an
        // object using it is selected.

        /// <summary> Replaces the shape column. Null or empty leaves the anchor grid alone with no
        /// column beside it, which is what a selection using only built-in shapes gets. </summary>
        public void SetShapePresets(IReadOnlyList<ShapePivotPreset> presets)
        {
            _shapeDisposables.Clear();
            if (_buttons.Count > _anchorCount)
            {
                _buttons.RemoveRange(_anchorCount, _buttons.Count - _anchorCount);
                _values.RemoveRange(_anchorCount, _values.Count - _anchorCount);
            }

            BuildShapeColumn(presets);
        }

        private void BuildShapeColumn(IReadOnlyList<ShapePivotPreset> presets)
        {
            var container = this.Q<VisualElement>("alignment-presets-shapes");
            if (container == null) return;

            container.Clear();
            if (presets == null || presets.Count == 0) return;

            VisualElement row = null;
            for (var i = 0; i < presets.Count; i++)
            {
                if (i % ShapeColumns == 0)
                {
                    row = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                    container.Add(row);
                }

                var preset = presets[i];
                var button = new Button { tooltip = preset.Name };
                button.AddToClassList("btn-icon1");
                button.style.flexShrink = 0f;

                var icon = preset.IconFactory?.Invoke();
                if (icon != null)
                {
                    icon.pickingMode = PickingMode.Ignore;
                    icon.style.flexGrow = 1f;
                    button.Add(icon);
                }
                else button.text = preset.Name.Length > 0 ? preset.Name[..1] : "?";

                row?.Add(button);
                Register(button, preset.Pivot, _shapeDisposables);
            }
        }

        private void Register(Button button, float2 value) => Register(button, value, _disposables);

        private void Register(Button button, float2 value, CompositeDisposable disposables)
        {
            _buttons.Add(button);
            _values.Add(value);
            disposables.Add(button.SubscribeCallback<ClickEvent>(_ => OnClicked(value)));
        }

        /// <summary> Refreshes which cell shows :checked to match the bound value - call on Bind and after every external change. Pass null to clear all highlights (e.g. a Random* variant is bound, which has no single point to snap). </summary>
        public void SetCurrent(float2? value)
        {
            for (var i = 0; i < _buttons.Count; i++)
                _buttons[i].SetCheckedPseudoState(value.HasValue && ApproximatelyEqual(value.Value, _values[i]));
        }

        private void OnClicked(float2 preset)
        {
            SetCurrent(preset);
            _picked.OnNext(preset);
        }

        private static bool ApproximatelyEqual(float2 a, float2 b) =>
            Mathf.Approximately(a.x, b.x) && Mathf.Approximately(a.y, b.y);

        public void Dispose()
        {
            _shapeDisposables.Dispose();
            _disposables.Dispose();
            _picked.Dispose();
        }
    }
}
