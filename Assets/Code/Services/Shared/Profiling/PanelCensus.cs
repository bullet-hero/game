using System.Collections.Generic;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Profiling
{
    // The metric a timer cannot produce: the engine's UpdatePanels walk visits every element, `display: none`
    // subtrees included, and no marker of ours wraps it. Counting attributes it. Pure, separate from its
    // driving service (no test assembly there). Numbers: Docs/PROFILING.md

    /// <summary> What one view's subtree costs the panel walk. </summary>
    public readonly struct ViewCensusEntry
    {
        /// <summary> The view's type name. </summary>
        public readonly string ViewName;

        /// <summary> Elements in this view's subtree, itself included. </summary>
        public readonly int Elements;

        /// <summary> How many of those sit inside a subtree that is <c>display: none</c>. </summary>
        public readonly int HiddenElements;

        /// <summary> Whether this view's subtree is currently out of the panel entirely. </summary>
        public readonly bool Detached;

        public ViewCensusEntry(string viewName, int elements, int hiddenElements, bool detached)
        {
            ViewName = viewName;
            Elements = elements;
            HiddenElements = hiddenElements;
            Detached = detached;
        }
    }

    /// <summary> Counts what the UI Toolkit panel walk has to visit. </summary>
    public static class PanelCensus
    {
        /// <summary>
        /// Counts every element under <paramref name="root"/>, and how many of them are inside a
        /// subtree hidden with <c>display: none</c>. A hidden element's own children all count as
        /// hidden, whatever their own display says - the walk reaches them the same way.
        /// </summary>
        public static void Count(VisualElement root, out int total, out int hidden)
        {
            total = 0;
            hidden = 0;
            if (root == null) return;

            CountInto(root, false, ref total, ref hidden);
        }

        // `resolvedStyle` rather than `style`, because a subtree hidden by a USS class carries
        // nothing inline - and it is just as hidden, and just as walked.
        private static void CountInto(VisualElement element, bool insideHidden, ref int total, ref int hidden)
        {
            var isHidden = insideHidden || element.resolvedStyle.display == DisplayStyle.None;

            total++;
            if (isHidden) hidden++;

            var count = element.hierarchy.childCount;
            for (var i = 0; i < count; i++)
                CountInto(element.hierarchy[i], isHidden, ref total, ref hidden);
        }

        /// <summary>
        /// One entry per registered view. Subtrees NEST, so the numbers must not be summed.
        /// </summary>
        public static void Collect(IEnumerable<View> views, List<ViewCensusEntry> buffer)
        {
            buffer.Clear();
            if (views == null) return;

            foreach (var view in views)
            {
                if (view?.Root == null) continue;

                Count(view.Root, out var total, out var hidden);
                buffer.Add(new ViewCensusEntry(view.ViewName, total, hidden, view.IsDetached));
            }
        }
    }
}
