using System.Collections.Generic;
using UnityEngine;

namespace BH.Services.Shared.UI
{
    // WHICH ELEMENT LIES IN A DIRECTION, as arithmetic over rectangles and nothing else - no panel,
    // no layout pass, no input, so every rule below is unit-testable with plain `Rect`s.
    //
    // WHY THIS EXISTS AT ALL, since the engine ships `NavigateFocusRing.FindBestInDirection`: that
    // type is `internal`, and reaching it is not the problem anyway. The problem is that the engine's
    // ring is consulted by `ScrollView.OnNavigationMove` FIRST - a ScrollView asks "is there anything
    // focusable that way", and on `false` scrolls a whole PAGE instead. On a settings page that
    // answer is false constantly: its rows are a label, a control, sometimes a `?`, and holes where
    // a text field used to be before text entry left navigation. The ring appeared to crawl and gave
    // control back the moment the scroll hit its end.
    //
    // Owning the search is what lets the move be CONSUMED before a ScrollView ever sees it. The
    // first attempt at that consumed the move and walked the tree in document order instead, which
    // fixed the settings column and broke every ROW: in the level browser's filter chips, "down"
    // became "the next chip to the right". Geometry is right for a row and a grid; document order is
    // right only as a LAST RESORT, when geometry genuinely finds nothing - which is exactly the hole
    // case, and exactly where the engine would have scrolled a page.

    /// <summary> The four directions a focus move can take. </summary>
    public enum NavDirection : byte
    {
        Up = 0,
        Down = 1,
        Left = 2,
        Right = 3,
    }

    /// <summary>
    /// Which candidate rectangle a directional move lands on.
    /// </summary>
    public static class NavigationGeometry
    {
        // How much sideways offset counts against distance along the direction of travel. Above one,
        // so a column of controls stays a column: a candidate slightly nearer but well off to the
        // side loses to one further along and lined up.
        public const float CrossAxisWeight = 2f;

        // Rectangles that share an edge are extremely common in a UI (a row of chips, a stack of
        // rows), and floating-point layout makes "share" mean "within a hair of". Without a
        // tolerance an element flush against the current one counts as neither ahead nor overlapping
        // and drops out of the search entirely.
        public const float EdgeTolerance = 0.5f;

        /// <summary> Index of the best candidate, or -1 when nothing lies that way. </summary>
        public static int FindBest(in Rect from, IReadOnlyList<Rect> candidates, NavDirection direction)
        {
            if (candidates == null) return -1;

            var best = -1;
            var bestScore = float.PositiveInfinity;

            for (var i = 0; i < candidates.Count; i++)
            {
                var score = Score(from, candidates[i], direction);
                if (float.IsPositiveInfinity(score)) continue;

                if (score >= bestScore) continue;

                bestScore = score;
                best = i;
            }

            return best;
        }

        // The NEAR edge of the candidate against the FAR edge of the origin, so an element merely
        // overlapping the current one is never "below" it. A row's own controls overlap vertically
        // and must not be reachable by pressing Down.

        /// <summary> Whether <paramref name="to"/> lies in <paramref name="direction"/> from
        /// <paramref name="from"/> at all. </summary>
        public static bool IsInDirection(in Rect from, in Rect to, NavDirection direction) => direction switch
        {
            NavDirection.Down => to.yMin >= from.yMax - EdgeTolerance,
            NavDirection.Up => to.yMax <= from.yMin + EdgeTolerance,
            NavDirection.Right => to.xMin >= from.xMax - EdgeTolerance,
            NavDirection.Left => to.xMax <= from.xMin + EdgeTolerance,
            _ => false,
        };

        /// <summary> Lower is better; positive infinity when the candidate does not lie that way. </summary>
        public static float Score(in Rect from, in Rect to, NavDirection direction)
        {
            if (!IsInDirection(from, to, direction)) return float.PositiveInfinity;

            var horizontal = direction is NavDirection.Left or NavDirection.Right;

            var axis = horizontal
                ? direction == NavDirection.Right ? to.xMin - from.xMax : from.xMin - to.xMax
                : direction == NavDirection.Down ? to.yMin - from.yMax : from.yMin - to.yMax;

            // Zero while the two overlap on the cross axis, which is what keeps a column a column
            // and a row a row: everything lined up with the origin is judged on travel distance
            // alone, and only genuinely offset candidates pay the weight.
            var cross = horizontal
                ? Separation(from.yMin, from.yMax, to.yMin, to.yMax)
                : Separation(from.xMin, from.xMax, to.xMin, to.xMax);

            return Mathf.Max(axis, 0f) + cross * CrossAxisWeight;
        }

        private static float Separation(float aMin, float aMax, float bMin, float bMax)
        {
            if (bMin > aMax) return bMin - aMax;
            if (aMin > bMax) return aMin - bMax;

            return 0f;
        }
    }
}
