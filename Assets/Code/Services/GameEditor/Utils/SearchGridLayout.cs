using System;

namespace BH.Services.GameEditor.Utils
{
    // The wrapping the search picker's grid used to get from `flex-wrap` on a ScrollView's content
    // container, done as arithmetic instead - because a wrapping container cannot be virtualized and
    // the shape domain is 497 cells, each carrying a Painter2D preview. SearchPickerView draws the
    // grid as a ListView of ROWS, and this is the only part of that with anything to get wrong.
    //
    // It is a static class for the reason ShapeMeshGraph's header records: UI Toolkit only lays an
    // element out on a live panel, so anything decided inside a VisualElement is out of EditMode's
    // reach by construction. Here both answers are pure numbers (Tests/SearchGridLayoutTests).

    /// <summary> How many fixed-width cells fit one viewport, and how many rows they take. </summary>
    public static class SearchGridLayout
    {
        // ONE IS THE FLOOR, and it is not a defensive check: the width is genuinely unknown before the
        // first layout pass (NaN, or 0 while the modal is display:none), and a row of one cell is a
        // grid the geometry callback then corrects. Zero columns would be a division by zero one
        // caller down, and a negative count is not expressible.

        /// <summary> Cells of <paramref name="cellWidth"/> that fit <paramref name="viewportWidth"/>. </summary>
        public static int Columns(float viewportWidth, float cellWidth)
        {
            if (float.IsNaN(viewportWidth) || viewportWidth <= 0f) return 1;
            if (float.IsNaN(cellWidth) || cellWidth <= 0f) return 1;

            return Math.Max(1, (int)(viewportWidth / cellWidth));
        }

        /// <summary> Rows <paramref name="total"/> cells take, the last one short. </summary>
        public static int Rows(int total, int columns)
        {
            if (total <= 0) return 0;

            var perRow = Math.Max(1, columns);
            return (total + perRow - 1) / perRow;
        }
    }
}
