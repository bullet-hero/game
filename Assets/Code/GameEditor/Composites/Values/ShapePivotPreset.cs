using System;
using Unity.Mathematics;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Values
{
    // Only forms whose two centres differ belong here: an odd-sided polygon's centre of mass is not its box
    // centre (it wobbles instead of spinning), while even polygons and the circle balance on it. The icon is
    // a FACTORY: the drawing ShapePreviewCanvas lives a layer up, in Services.GameEditor.

    /// <summary> One "pivot on this form's centre of mass" button in an AlignmentPresetsView. </summary>
    public readonly struct ShapePivotPreset
    {
        /// <summary> The pivot value the button emits. </summary>
        public readonly float2 Pivot;

        /// <summary> The form's name, shown as the button's tooltip. </summary>
        public readonly string Name;

        /// <summary> Builds the button's contents. Null draws the name instead. </summary>
        public readonly Func<VisualElement> IconFactory;

        public ShapePivotPreset(float2 pivot, string name, Func<VisualElement> iconFactory = null)
        {
            Pivot = pivot;
            Name = name;
            IconFactory = iconFactory;
        }
    }
}
