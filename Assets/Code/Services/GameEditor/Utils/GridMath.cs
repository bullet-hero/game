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
    // instead of quietly turning the viewport into a flat fill. With the decades below that cap is
    // a guard rather than the working limit - the cell now follows the zoom, so the count stays in
    // one order of magnitude no matter how far the author travels.
    //
    // THE CELL IS NOT THE AUTHORED SIZE, it is that size moved by whole decades of zoom, copying
    // what Unity's own scene grid does: every 10x of zoom divides or multiplies the cell by ten,
    // and the two neighbouring decades are drawn AT ONCE - the coarse one at full strength, the
    // fine one fading in as the author zooms toward it. Two levels rather than one hard switch is
    // the whole reason the transition is invisible; a single snapped step changes the whole
    // viewport in one frame, which reads as the grid breaking rather than as the grid subdividing.
    //
    // The fade reaching zero BEFORE the decade boundary (FadeEnd, not 1) is doing two jobs at once:
    // nothing pops when the step finally moves, and the fine level - the expensive one, ten lines
    // per coarse one - is never drawn while it is too faint to read. That second job is what keeps
    // the object count off the shared inframe reserve.

    /// <summary>
    /// Which lines of an infinite world-space grid a camera rect actually contains, and which two
    /// decades of cell the current zoom is between - the virtualization behind the editor's
    /// viewport grid.
    /// </summary>
    public static class GridMath
    {
        /// <summary> How many fine cells make one coarse one. Ten, because the grid copies the
        /// decade behaviour of Unity's own scene grid; nothing here assumes any other value. </summary>
        public const int Decade = 10;

        /// <summary> Fraction of a decade the fine level stays fully opaque for. </summary>
        public const float FadeStart = 0.3f;

        /// <summary> Fraction of a decade by which the fine level has faded out completely. </summary>
        public const float FadeEnd = 0.85f;

        // Halfway through the fade rather than at its end: a drag lining up with lines the author
        // can barely see is the same defect as one ignoring lines they can - just the other way up.

        /// <summary> Opacity below which the fine level stops being what a drag snaps onto. </summary>
        public const float SnapVisibilityThreshold = 0.5f;

        /// <summary>
        /// The two decades of cell a zoom sits between: <see cref="CoarseCell"/> always drawn whole,
        /// <see cref="FineCell"/> at <see cref="FineOpacity"/> of the author's own.
        /// </summary>
        public readonly struct Levels
        {
            /// <summary> Cell of the finer of the two decades, in world units. </summary>
            public readonly float FineCell;

            /// <summary> Cell of the coarser decade - always ten fine ones. </summary>
            public readonly float CoarseCell;

            /// <summary> How far the fine level has faded in, as a multiplier of the author's own
            /// opacity. Zero means it is not drawn at all. </summary>
            public readonly float FineOpacity;

            public Levels(float fineCell, float coarseCell, float fineOpacity)
            {
                FineCell = fineCell;
                CoarseCell = coarseCell;
                FineOpacity = fineOpacity;
            }

            /// <summary> False when there is no grid to draw at all (no cell, no camera). </summary>
            public bool Drawable => FineCell > 0f;

            /// <summary> Whether the fine level is worth drawing this frame. </summary>
            public bool FineDrawn => Drawable && FineOpacity > 0f;

            /// <summary> Cell a drag lines up with: the fine one while it reads as a grid, the
            /// coarse one once it has faded past <see cref="SnapVisibilityThreshold"/>. </summary>
            public float SnapCell => FineOpacity >= SnapVisibilityThreshold ? FineCell : CoarseCell;
        }

        // The authored size is the cell at the DEFAULT zoom, which is the same anchor every other
        // on-screen size in the editor is stated against (CameraDragViewportSettings.DefaultSize).
        // So a level authored on a half-unit grid still opens on a half-unit grid, and only actually
        // zooming somewhere else moves it.

        /// <summary>
        /// The two decades the current zoom sits between, given the author's own cell size and the
        /// zoom every editor on-screen size is stated at.
        /// </summary>
        public static Levels ResolveLevels(float baseCell, float orthographicSize, float defaultSize)
        {
            if (baseCell <= 0f || orthographicSize <= 0f || defaultSize <= 0f) return default;

            var decade = math.log10(orthographicSize / defaultSize);
            var whole = math.floor(decade);
            var fraction = decade - whole;

            var fine = baseCell * math.pow(Decade, whole);
            var opacity = math.saturate((FadeEnd - fraction) / (FadeEnd - FadeStart));
            return new Levels(fine, fine * Decade, opacity);
        }

        /// <summary> Whether a fine line at this index is one a coarse line already draws. </summary>
        public static bool IsCoarseLine(int index) => index % Decade == 0;

        /// <summary>
        /// How many lines of a fine run are not already drawn by the coarse level - what the caller
        /// allocates, since drawing a line twice blends its colour twice.
        /// </summary>
        public static int MinorLineCount(int firstIndex, int count)
        {
            if (count <= 0) return 0;

            var coarse = FloorDivDecade(firstIndex + count - 1) - FloorDivDecade(firstIndex - 1);
            return count - coarse;
        }

        // C# integer division truncates toward zero, so -5 / 10 is 0 and the multiples below the
        // origin would all be counted against the wrong bucket.
        private static int FloorDivDecade(int value)
            => value >= 0 ? value / Decade : (value - (Decade - 1)) / Decade;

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
