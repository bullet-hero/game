using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    // The grid is infinite and the viewport is not, which is the whole of this file: what gets drawn
    // is the intersection, recomputed every frame from the camera's own rect. Nothing here allocates
    // and nothing here iterates the grid - a line's index maps to its world coordinate by
    // multiplication, so panning ten thousand cells costs exactly what panning one does.
    //
    // The count is CLAMPED rather than the grid being thinned automatically: zooming out far enough
    // makes cells smaller than a pixel, where more lines is strictly less information for strictly
    // more overdraw. The cap is what the caller then reports as "the grid stopped being drawable",
    // instead of quietly turning the viewport into a flat fill.

    /// <summary>
    /// Which lines of an infinite world-space grid a camera rect actually contains - the
    /// virtualization behind the editor's viewport grid.
    /// </summary>
    public static class GridMath
    {
        // Half a cell, not a whole one, and that is the point of having the grid drive the step at
        // all: an author lines content up on the INTERSECTIONS and on the CELL CENTRES in equal
        // measure (a square filling one cell is centred, a corner marker is on the crossing), and a
        // full-cell step makes whichever of the two the object did not start on unreachable.

        /// <summary> Step a position drag snaps onto while the grid is on. </summary>
        public static float SnapStep(float cell) => cell * 0.5f;

        /// <summary>
        /// Index of the first grid line at or after <paramref name="min"/>. Multiply by
        /// <paramref name="cell"/> for its world coordinate.
        /// </summary>
        public static int FirstLineIndex(float min, float cell)
        {
            if (cell <= 0f) return 0;
            return (int)math.ceil(min / cell);
        }

        /// <summary>
        /// How many grid lines fall inside <c>[min, max]</c>. Zero when the range is empty or
        /// inverted; never negative.
        /// </summary>
        public static int LineCount(float min, float max, float cell)
        {
            if (cell <= 0f || max < min) return 0;

            var first = FirstLineIndex(min, cell);
            var last = (int)math.floor(max / cell);
            return math.max(0, last - first + 1);
        }

        /// <summary>
        /// World coordinate of the <paramref name="index"/>-th line of the run that starts at
        /// <paramref name="firstIndex"/>.
        /// </summary>
        public static float LinePosition(int firstIndex, int index, float cell)
            => (firstIndex + index) * cell;

        /// <summary>
        /// Lines to draw for one axis, given the camera's own extent on it. False means the grid is
        /// not drawable there (no cell size, or so many lines that the axis would read as a fill) -
        /// in which case nothing is drawn at all rather than a truncated half of it.
        /// </summary>
        public static bool TryResolveAxis(float min, float max, float cell, int maxLines,
            out int firstIndex, out int count)
        {
            firstIndex = 0;
            count = 0;
            if (cell <= 0f || maxLines <= 0) return false;

            var lines = LineCount(min, max, cell);
            if (lines <= 0 || lines > maxLines) return false;

            firstIndex = FirstLineIndex(min, cell);
            count = lines;
            return true;
        }

        // Both axes answer together, and a failure on either drops both: half a grid reads as a bug
        // in the grid rather than as a limit being hit, and the author cannot tell a missing axis
        // from one whose lines happen to be off screen.

        /// <summary> Both axes' runs for a camera rect, or false if the grid isn't drawable. </summary>
        public static bool TryResolve(float2 center, float2 halfSize, float cell, int maxLines,
            out int2 firstIndex, out int2 count)
        {
            firstIndex = int2.zero;
            count = int2.zero;

            var min = center - math.abs(halfSize);
            var max = center + math.abs(halfSize);

            if (!TryResolveAxis(min.x, max.x, cell, maxLines, out var firstX, out var countX)) return false;
            if (!TryResolveAxis(min.y, max.y, cell, maxLines, out var firstY, out var countY)) return false;

            firstIndex = new int2(firstX, firstY);
            count = new int2(countX, countY);
            return true;
        }
    }
}
