using System.Collections.Generic;
using BH.GameEditor.Services;

namespace BH.Services.GameEditor.Utils
{
    /// <summary> A branch line leaving <see cref="FromLane"/> and joining <see cref="ToLane"/> on the
    /// row it is drawn on - the fork, seen from below. </summary>
    public readonly struct HistoryCurve
    {
        public readonly int FromLane;
        public readonly int ToLane;

        public HistoryCurve(int fromLane, int toLane)
        {
            FromLane = fromLane;
            ToLane = toLane;
        }
    }

    /// <summary> One drawn line of the history: a node, plus every lane that merely passes through. </summary>
    public sealed class HistoryRow
    {
        public OperationNode Node;

        /// <summary> The column this node's marker sits in. </summary>
        public int Lane;

        /// <summary> Lanes crossing this row top to bottom, belonging to branches whose next node is
        /// further down. </summary>
        public readonly List<int> StraightLanes = new();

        /// <summary> Branch lines joining this row's node from another lane. </summary>
        public readonly List<HistoryCurve> Curves = new();

        /// <summary> This node's own lane continues above it (something was applied on top of it). </summary>
        public bool HasLineUp;

        /// <summary> It continues below it (the state it was applied to is still in the history). </summary>
        public bool HasLineDown;

        public bool IsCurrent;
        public bool IsSaved;
        public bool IsRoot;
    }

    // ROWS ARE NEWEST FIRST, LIKE EVERY GIT LOG, and that ordering is what makes the drawing work at
    // all: a node's parent is always BELOW it, because a parent is always older and ids are handed out
    // in application order. So one top-to-bottom pass can carry "this lane is still looking for that
    // node" downward and never has to look back.
    //
    // Nothing here is a VisualElement, and that is deliberate - logic living inside one is untestable
    // in EditMode by construction (the rule ShapeMeshGraph's and GeneratorFormBuilder's headers both
    // record). The cell that paints a row reads these numbers and decides nothing.
    //
    // A LANE IS NEVER COMPACTED. Which column a branch draws in is `OperationNode.Lane`, assigned once
    // when the branch was created and kept for the session, so a graph glanced at twice looks the same
    // both times even if a branch between them was evicted. That leaves gaps in the lane numbering,
    // which is exactly what is being paid for.

    /// <summary> Turns the operation tree into the flat, newest-first row list the history tab draws. </summary>
    public static class HistoryGraphLayout
    {
        /// <summary> Rebuilds <paramref name="rows"/> from <paramref name="graph"/>, reusing the row
        /// objects already in it. Returns the highest lane any row touches. </summary>
        public static int Build(OperationGraph graph, List<HistoryRow> rows)
        {
            if (graph == null)
            {
                rows.Clear();
                return 0;
            }

            var nodes = graph.Nodes;
            var current = graph.Current;
            var saved = graph.SavedNode;

            // lane -> the node that lane's line is running down to meet. One entry per lane at most:
            // a fork always takes a NEW lane, so two chains can never share a column.
            var waiting = new Dictionary<int, OperationNode>(8);
            var maxLane = 0;

            // Grown to fit and trimmed afterwards rather than cleared and refilled: the rows are
            // rebuilt on every edit while the tab is open, and reusing them is the same call every
            // drawer in Timelines/ makes about its own elements.
            while (rows.Count < nodes.Count) rows.Add(new HistoryRow());

            for (var i = nodes.Count - 1; i >= 0; i--)
            {
                var node = nodes[i];
                var row = rows[nodes.Count - 1 - i];

                row.Node = node;
                row.Lane = node.Lane;
                row.IsCurrent = node == current;
                row.IsSaved = node == saved;
                row.IsRoot = node.IsRoot;
                row.StraightLanes.Clear();
                row.Curves.Clear();

                if (node.Lane > maxLane) maxLane = node.Lane;

                // Everything that was looking for this node arrives here: its own lane as a straight
                // line from above, every other lane as a curve joining it.
                row.HasLineUp = waiting.TryGetValue(node.Lane, out var ownWait) && ownWait == node;
                if (row.HasLineUp) waiting.Remove(node.Lane);

                foreach (var pair in waiting)
                {
                    if (pair.Value != node) continue;
                    row.Curves.Add(new HistoryCurve(pair.Key, node.Lane));
                }
                for (var c = 0; c < row.Curves.Count; c++)
                    waiting.Remove(row.Curves[c].FromLane);

                // Read AFTER the arrivals and BEFORE this node's own departure, so the straights are
                // exactly the lanes with nothing to do on this row.
                foreach (var pair in waiting)
                {
                    row.StraightLanes.Add(pair.Key);
                    if (pair.Key > maxLane) maxLane = pair.Key;
                }
                row.StraightLanes.Sort();

                row.HasLineDown = node.Parent != null;
                if (row.HasLineDown) waiting[node.Lane] = node.Parent;
            }

            if (rows.Count > nodes.Count)
                rows.RemoveRange(nodes.Count, rows.Count - nodes.Count);

            return maxLane;
        }
    }
}
