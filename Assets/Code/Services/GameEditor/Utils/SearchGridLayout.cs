using System;

namespace BH.Services.GameEditor.Utils
{
    // The search grid's wrapping as arithmetic: a wrapping container cannot be virtualized and the shape
    // domain is 497 cells with a Painter2D preview each. SearchPickerView draws a ListView of ROWS; both
    // answers are pure numbers (Tests/SearchGridLayoutTests) since UI Toolkit lays out only on a live panel.

    /// <summary> How many fixed-width cells fit one viewport, and how many rows they take. </summary>
    public static class SearchGridLayout
    {
        // One is the FLOOR: the width is unknown before the first layout (NaN, or 0 while the modal is
        // display:none) and a one-cell row is corrected by the geometry callback. Zero columns would divide
        // by zero.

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
