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
    /// Standalone preset-picker grid for alignment-shaped IVector2 fields (Pivot/AnchorMin/
    /// AnchorMax/CameraPivot) - the 9 rectangular anchor points (BH.Shared.alignment.left_top...
    /// right_bottom), plus a column of "centre of mass" presets for the built-in forms whose centre
    /// of mass is not their box centre (see <see cref="ShapePivotPreset"/>). Extracted out of
    /// AlignmentValueView (which composes this instead of building the grid inline) so the preset
    /// grid itself can be reused/tested/laid out independently of the Vector2 numeric fields above it.
    ///
    /// Deliberately compact, NOT stretched to fill its parent's width (see AlignmentPresetsView.uxml's
    /// own comment) - unlike a plain IValueView&lt;IVector2&gt; this only ever emits one of its fixed
    /// preset points (never an arbitrary value), so it exposes SetCurrent/Picked (mirrors
    /// Services.GameEditor.Inspector.TextAlignmentGridWrapper's shape) rather than Bind/Unbind/ValueChanged.
    /// </summary>
    public class AlignmentPresetsView : VisualElement, IDisposable
    {
        // THE ANCHOR GRID IS FIXED AND THE SHAPE COLUMN IS NOT, which is why only one of them is
        // spelled out in the template. Nine rectangular anchors is what a rectangle HAS; the shape
        // column is whatever the built-in library currently contains, and it grew from four entries
        // to six the first time a form was added. Building it from data is what stops that from
        // being an edit in three files - the view, the template, and a hand-kept array.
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

        // THE SHAPE COLUMN IS NOT FIXED FOR THE SESSION, which the constructor's own list could not
        // express. The built-in forms are the same on every selection, but a level's OWN shape is
        // only worth a button while an object using it is selected - a column carrying every shape
        // in the level would grow without bound and answer a question nobody asked.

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
