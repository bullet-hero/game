using System;
using Unity.Mathematics;
using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Values
{
    // ONLY FORMS WHOSE TWO CENTRES DIFFER belong in this list. Every built-in shape is centred on
    // its bounding box, so the ordinary pivot (0.5, 0.5) already sits on the box centre - what an
    // author drags, sizes and aligns against. A polygon's CENTRE OF MASS is a different point for
    // an odd side count, and rotating about the box centre instead makes such a shape wobble rather
    // than spin. Every even-sided polygon and the circle balance on their box centre exactly, so
    // their preset would be the centre cell of the grid beside it and offering a second button for
    // the same value would only raise the question of which one to press.
    //
    // The icon is a FACTORY rather than a Sprite because the thing that can draw a shape - a
    // ShapePreviewCanvas - lives a layer above this one, in Services.GameEditor. That layering is
    // worth keeping: this assembly is engine-and-UI-agnostic editing logic and has no business
    // knowing how a shape is rasterized. Before this, the buttons carried hand-picked cells of a
    // texture atlas that no longer exists.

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
