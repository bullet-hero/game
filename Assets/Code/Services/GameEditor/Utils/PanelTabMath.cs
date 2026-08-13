using System;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// The selection half of "hide a tab that has nothing to show" (<see cref="Services
    /// .EditorPanelsService"/>), kept out of the service for the reason <see cref="PanelLayoutMath"/>
    /// is: it is a decision over a handful of booleans, and inside a class that needs a live
    /// <c>TabView</c> it could only be exercised by standing the whole editor up.
    /// </summary>
    public static class PanelTabMath
    {
        // Staying put whenever the current tab is still available is the whole point: the author's
        // own choice of tab outranks the order they are declared in, and moving off a perfectly good
        // tab because an unrelated one became available would fight them.

        /// <summary> Which tab index should be selected, given per-tab availability and what is
        /// selected now: the current one while it is available, otherwise the first that is.
        /// -1 when nothing is available at all. </summary>
        public static int ResolveSelection(ReadOnlySpan<bool> available, int selected)
        {
            var first = -1;
            for (var i = 0; i < available.Length; i++)
            {
                if (!available[i]) continue;
                first = i;
                break;
            }

            if (first < 0) return -1;
            if (selected >= 0 && selected < available.Length && available[selected]) return selected;
            return first;
        }
    }
}
