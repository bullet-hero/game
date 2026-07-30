using System;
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
    /// right_bottom) plus 4 extra "shape default" presets (BH.Shared.alignment.equilateral3/5/7/9 -
    /// the geometric centroid of a regular N-gon inscribed in its bounding box, for pivoting a
    /// triangle/pentagon/heptagon/nonagon-shaped object around its true visual center instead of
    /// its bounding box's center). Extracted out of AlignmentValueView (which composes this
    /// instead of building the grid inline) so the preset grid itself can be reused/tested/laid
    /// out independently of the Vector2 numeric fields above it.
    ///
    /// Deliberately compact, NOT stretched to fill its parent's width (see AlignmentPresetsView.uxml's
    /// own comment) - unlike a plain IValueView&lt;IVector2&gt; this only ever emits one of its 13 fixed
    /// preset points (never an arbitrary value), so it exposes SetCurrent/Picked (mirrors
    /// Services.GameEditor.Inspector.TextAlignmentGridWrapper's shape) rather than Bind/Unbind/ValueChanged.
    /// </summary>
    public class AlignmentPresetsView : VisualElement, IDisposable
    {
        private static readonly float2[] Presets =
        {
            alignment.left_top, alignment.center_top, alignment.right_top,
            alignment.left_middle, alignment.center_middle, alignment.right_middle,
            alignment.left_bottom, alignment.center_bottom, alignment.right_bottom,
            alignment.equilateral3, alignment.equilateral5, alignment.equilateral7, alignment.equilateral9,
        };

        private readonly Button[] _presetButtons = new Button[13];
        private readonly CompositeDisposable _disposables = new(13);
        private readonly Subject<float2> _picked = new();

        /// <summary> Fires whenever a preset button is clicked, with that preset's fixed float2 value. </summary>
        public IObservable<float2> Picked => _picked;

        private float2? _current;

        public AlignmentPresetsView(VisualTreeAsset template)
        {
            if (template != null) template.CloneTree(this);

            _presetButtons[0] = this.Q<Button>("alignment-preset-LT");
            _presetButtons[1] = this.Q<Button>("alignment-preset-CT");
            _presetButtons[2] = this.Q<Button>("alignment-preset-RT");
            _presetButtons[3] = this.Q<Button>("alignment-preset-LM");
            _presetButtons[4] = this.Q<Button>("alignment-preset-CM");
            _presetButtons[5] = this.Q<Button>("alignment-preset-RM");
            _presetButtons[6] = this.Q<Button>("alignment-preset-LB");
            _presetButtons[7] = this.Q<Button>("alignment-preset-CB");
            _presetButtons[8] = this.Q<Button>("alignment-preset-RB");
            _presetButtons[9] = this.Q<Button>("alignment-preset-triangle");
            _presetButtons[10] = this.Q<Button>("alignment-preset-pentagon");
            _presetButtons[11] = this.Q<Button>("alignment-preset-heptagon");
            _presetButtons[12] = this.Q<Button>("alignment-preset-nonagon");

            for (var i = 0; i < _presetButtons.Length; i++)
            {
                var preset = Presets[i];
                _disposables.Add(_presetButtons[i].SubscribeCallback<ClickEvent>(_ => OnClicked(preset)));
            }
        }

        /// <summary> Refreshes which cell shows :checked to match the bound value - call on Bind and after every external change. Pass null to clear all highlights (e.g. a Random* variant is bound, which has no single point to snap). </summary>
        public void SetCurrent(float2? value)
        {
            _current = value;
            for (var i = 0; i < _presetButtons.Length; i++)
                _presetButtons[i].SetCheckedPseudoState(value.HasValue && ApproximatelyEqual(value.Value, Presets[i]));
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
            _disposables.Dispose();
            _picked.Dispose();
        }
    }
}
