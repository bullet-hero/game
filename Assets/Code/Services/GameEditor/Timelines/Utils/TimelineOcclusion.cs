using System;
using System.Collections.Generic;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // WHAT IS ENTIRELY BEHIND SOMETHING ELSE IS NOT DRAWN AT ALL. A level whose objects collapse
    // onto a handful of effective layers puts most of its clips on the same lane, on top of each
    // other, and every one of them that is wide enough to be read costs a real VisualElement - a
    // style resolution, a layout entry, a clipping context and a draw range, every frame, to render
    // nothing. See Docs/Plans/TIMELINE_ELEMENT_COST_PLAN_COMPLETED.md for the measurement that led here.
    //
    // THE Z-ORDER HAD TO BE SPECIFIED BEFORE ANYTHING COULD BE CULLED. Clip elements are siblings
    // in one layer, so their z-order was their pool rental order - arbitrary, and unstable across
    // sessions. Culling needs to name the winner of an overlap, so Order below IS that rule now.
    // A WIDER CLIP LIES UNDER A NARROWER ONE, which is the half that carries information: a short
    // clip inside a long one is the thing an author is looking for, and it must never be the thing
    // that disappears. Pinned items (selected, or inside the gesture in flight) sit on top of their
    // whole lane and are never culled - selection feedback outranks every saving here.
    //
    // ELEMENTS AND MESH QUADS ARE TWO Z-CLASSES, not one. `timeline-items-mesh-layer` is registered
    // before `timeline-items-layer`, so every quad is under every element: an element may be culled
    // only by elements, a quad by any surviving element or by a quad above it.
    //
    // THE TEST IS DELIBERATELY CONSERVATIVE - it culls less than a perfect one would, never more.
    // A clip's container rounds by --radius-small, so its four corners are not filled and a clip
    // strictly inside another could show through those arcs. Two things are therefore accepted as
    // proof of complete cover, and nothing else is: an occluder with the EXACT same span (its arcs
    // land in exactly the same places, so there is nothing to show through), or a candidate lying
    // entirely inside the merged SOLID interiors of the occluders above it - each occluder's span
    // shrunk by CornerClearancePx at both ends. Every missed cull costs one element and nothing
    // else; a wrong cull would lose a pixel the author authored, which is the trade this takes.
    //
    // Vertical geometry needs no such rule: every item on a lane has the same top and the same
    // height, so the arcs always line up on that axis.

    /// <summary> One item as the occlusion sweep sees it - a lane, a pixel span, and which of the
    /// two z-classes it is drawn in. </summary>
    public struct TimelineOcclusionItem
    {
        /// <summary> The item's own id, as the drawer and the segment tree know it. </summary>
        public int Id;

        /// <summary> The lane it is drawn on. Lanes are independent: nothing on one hides anything
        /// on another. </summary>
        public int Lane;

        /// <summary> Left edge, in the content-pixel space the drawer positions in. </summary>
        public float LeftPx;

        /// <summary> Right edge, same space. </summary>
        public float RightPx;

        /// <summary> Drawn as a real VisualElement, i.e. above every mesh quad. </summary>
        public bool IsElement;

        /// <summary> Selected, or part of the gesture in flight: sorted to the top of its lane and
        /// never culled. </summary>
        public bool Pinned;

        /// <summary> Fills its whole rect opaquely. False for a point marker, whose icon is mostly
        /// transparent - such an item neither hides anything nor is hidden by anything. </summary>
        public bool Occludes;
    }

    /// <summary> The per-lane occlusion sweep behind <c>TimelineItemsDrawer</c>: sorts the visible
    /// items into a defined draw order and answers which of them nothing would show. </summary>
    public static class TimelineOcclusion
    {
        /// <summary> The corner radius a clip's container rounds by - a copy of `--radius-small`
        /// (Style.uss), which is what TimelineStyle.uss gives `.timeline-item`. The two must stay
        /// in lockstep: a larger radius here culls less, a smaller one culls a corner away. </summary>
        public const float CornerClearancePx = 4f;

        // Cached so the sort allocates no delegate per draw - this runs on every scroll step.
        private static readonly Comparison<TimelineOcclusionItem> Order = Compare;

        // Reused across calls for the same reason. The sweep is single-threaded (UI dispatch) and
        // never re-entered, so one set of scratch buffers is enough for every timeline.
        private static readonly HashSet<(float Left, float Right)> ExactSpans = new();
        private static readonly List<(float From, float To)> Solid = new(16);

        /// <summary>
        /// Sorts <paramref name="items"/> into draw order - lanes grouped, bottom to top within a
        /// lane - and fills <paramref name="culled"/> with the ids that nothing would show. Both
        /// collections belong to the caller and are reused between draws; <paramref name="culled"/>
        /// is cleared here.
        /// </summary>
        public static void Cull(List<TimelineOcclusionItem> items, HashSet<int> culled)
        {
            culled.Clear();
            if (items == null || items.Count == 0) return;

            items.Sort(Order);

            var laneStart = 0;
            for (var i = 1; i <= items.Count; i++)
            {
                if (i < items.Count && items[i].Lane == items[laneStart].Lane) continue;

                CullLane(items, laneStart, i, culled);
                laneStart = i;
            }
        }

        // One lane, [start, end). Two passes over it, top to bottom: the element class first, then
        // the mesh class on top of whatever coverage the surviving elements left behind - which is
        // exactly the z-relationship between the two layers.
        private static void CullLane(List<TimelineOcclusionItem> items, int start, int end,
            HashSet<int> culled)
        {
            ExactSpans.Clear();
            Solid.Clear();

            Sweep(items, start, end, culled, elements: true);
            Sweep(items, start, end, culled, elements: false);
        }

        private static void Sweep(List<TimelineOcclusionItem> items, int start, int end,
            HashSet<int> culled, bool elements)
        {
            for (var i = end - 1; i >= start; i--)
            {
                var item = items[i];
                if (item.IsElement != elements) continue;

                // A marker is an icon rather than a rectangle: it hides nothing, and nothing here
                // is allowed to decide that it is hidden.
                if (!item.Occludes) continue;

                if (!item.Pinned && IsCovered(item.LeftPx, item.RightPx))
                {
                    culled.Add(item.Id);
                    continue; // a culled item draws nothing, so it occludes nothing either
                }

                AddOccluder(item.LeftPx, item.RightPx);
            }
        }

        private static bool IsCovered(float left, float right)
        {
            if (ExactSpans.Contains((left, right))) return true;

            var index = FindInterval(left);
            return index >= 0 && Solid[index].To >= right;
        }

        private static void AddOccluder(float left, float right)
        {
            ExactSpans.Add((left, right));

            var from = left + CornerClearancePx;
            var to = right - CornerClearancePx;
            if (to <= from) return; // narrower than its own two corners: no solid interior at all

            Insert(from, to);
        }

        // Merged, disjoint, sorted by From. Linear insert: a lane's covered set collapses to one or
        // two intervals in the case this exists for (a pile of clips sharing a span), so the walk
        // is over a list that does not grow with the item count.
        private static void Insert(float from, float to)
        {
            var i = 0;
            while (i < Solid.Count && Solid[i].To < from) i++;

            var insertAt = i;
            while (i < Solid.Count && Solid[i].From <= to)
            {
                from = Math.Min(from, Solid[i].From);
                to = Math.Max(to, Solid[i].To);
                i++;
            }

            Solid.RemoveRange(insertAt, i - insertAt);
            Solid.Insert(insertAt, (from, to));
        }

        // The interval that could contain `value` - the last one starting at or before it.
        private static int FindInterval(float value)
        {
            var low = 0;
            var high = Solid.Count - 1;
            var found = -1;

            while (low <= high)
            {
                var mid = (low + high) / 2;
                if (Solid[mid].From <= value)
                {
                    found = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return found;
        }

        // Ascending IS bottom-to-top. Total by construction, so an unstable sort cannot make the
        // result depend on the order the viewport query happened to return.
        private static int Compare(TimelineOcclusionItem a, TimelineOcclusionItem b)
        {
            if (a.Lane != b.Lane) return a.Lane.CompareTo(b.Lane);
            if (a.Pinned != b.Pinned) return a.Pinned ? 1 : -1;

            var widthA = a.RightPx - a.LeftPx;
            var widthB = b.RightPx - b.LeftPx;
            if (!widthA.Equals(widthB)) return widthB.CompareTo(widthA); // wider first, i.e. lower

            if (!a.LeftPx.Equals(b.LeftPx)) return a.LeftPx.CompareTo(b.LeftPx);
            return a.Id.CompareTo(b.Id);
        }
    }
}
