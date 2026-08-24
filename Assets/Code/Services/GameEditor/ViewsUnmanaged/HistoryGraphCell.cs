using BH.Services.GameEditor.Utils;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // ONE CELL PER ROW, WHICH IS WHERE THE VIRTUALIZATION COMES FROM. Drawing the whole graph into a
    // single tall canvas would mean painting hundreds of rows nobody is looking at, and Painter2D
    // tessellates each Fill/Stroke into a mesh capped at 65535 vertices (the limit
    // AudioWaveformElement's header records). A cell belongs to a ListView row instead, so it is
    // pooled with the row, it draws only while on screen, and no single mesh ever grows past a
    // handful of lines.
    //
    // It decides nothing. Every lane, curve and flag is computed by Utils/HistoryGraphLayout, which is
    // a plain static class precisely so it can be tested without a live panel.
    //
    // The palette lives here as consts rather than on the EditorSettings asset, the same call
    // GizmosShapeFactory makes about handle geometry: these are the colours that make branches
    // distinguishable from one another, not a look anyone tunes per project.

    /// <summary> The lane column of one history row - the dot, its line, and every branch crossing it. </summary>
    public sealed class HistoryGraphCell : VisualElement
    {
        /// <summary> Horizontal distance between two lanes, in points. </summary>
        public const float LaneStep = 16f;

        private const float LineWidth = 2f;
        private const float DotRadius = 4.5f;
        private const float CurrentRingRadius = 7f;
        private const float SavedRingRadius = 8.5f;

        // Deliberately not the theme tokens: a lane's colour has to differ from its neighbour's, which
        // is a property of the SET rather than of any one of them.
        private static readonly Color[] LaneColors =
        {
            new(0.42f, 0.66f, 0.95f), // blue - lane 0, the main line
            new(0.45f, 0.78f, 0.48f), // green
            new(0.93f, 0.62f, 0.34f), // orange
            new(0.72f, 0.55f, 0.90f), // violet
            new(0.90f, 0.45f, 0.52f), // red
            new(0.40f, 0.80f, 0.79f), // teal
            new(0.88f, 0.80f, 0.40f), // yellow
            new(0.60f, 0.60f, 0.66f), // grey
        };

        private static readonly Color CurrentColor = new(0.98f, 0.98f, 0.98f);
        private static readonly Color SavedColor = new(0.55f, 0.85f, 0.60f);

        private HistoryRow _row;

        // THE CELL HAS TO BE SIZED EXPLICITLY, AND THAT IS THE BUG THIS SHIPPED WITH. It has no
        // children, so under the row's `align-items: center` it laid out at ZERO height, contentRect
        // came back empty and `Painter2D` drew nothing at all - the graph column was simply absent.
        // `align-self: stretch` is what opts one child out of the row's centring, and the explicit
        // height is the belt to that brace: the lanes have to reach both edges of the row EXACTLY,
        // since a line one pixel short leaves a visible break between one row and the next, and a
        // broken line is the one thing a graph like this may not do.
        public HistoryGraphCell()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;

            style.flexShrink = 0f;
            style.flexGrow = 0f;
            style.alignSelf = Align.Stretch;
        }

        /// <summary> Points a cell at a row and repaints it. <paramref name="rowHeight"/> is the
        /// list's own <c>fixedItemHeight</c>, so the lanes span the row edge to edge. </summary>
        public void Bind(HistoryRow row, int laneCount, float rowHeight)
        {
            _row = row;

            var width = Mathf.Max(1, laneCount) * LaneStep;
            style.width = width;
            style.minWidth = width;
            style.maxWidth = width;
            if (rowHeight > 0f) style.height = rowHeight;

            MarkDirtyRepaint();
        }

        private static Color LaneColor(int lane) => LaneColors[lane % LaneColors.Length];

        private static float LaneX(int lane) => lane * LaneStep + LaneStep * 0.5f;

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            if (_row == null) return;

            var painter = context.painter2D;

            // `contentRect` is NaN until the first layout pass, and 0 while the row is being
            // recycled - both mean "there is nothing to draw on yet", not "draw a degenerate line".
            var height = contentRect.height;
            if (float.IsNaN(height) || height <= 0f) return;

            var middle = height * 0.5f;

            painter.lineWidth = LineWidth;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;

            // Back to front: lanes merely passing through, then this node's own line, then the
            // branches bending into it, then the marker on top of all of them.
            for (var i = 0; i < _row.StraightLanes.Count; i++)
                DrawStraight(painter, _row.StraightLanes[i], 0f, height);

            var x = LaneX(_row.Lane);

            // Drawn to the row's edges rather than to the dot, so consecutive rows meet with no seam.
            // The marker is filled over the top of the line, which is what makes it read as sitting
            // ON the branch instead of beside it.
            if (_row.HasLineUp) DrawStraight(painter, _row.Lane, 0f, middle);
            if (_row.HasLineDown) DrawStraight(painter, _row.Lane, middle, height);

            for (var i = 0; i < _row.Curves.Count; i++)
                DrawCurve(painter, _row.Curves[i], middle);

            DrawDot(painter, x, middle);
        }

        private static void DrawStraight(Painter2D painter, int lane, float fromY, float toY)
        {
            var x = LaneX(lane);
            painter.strokeColor = LaneColor(lane);
            painter.BeginPath();
            painter.MoveTo(new Vector2(x, fromY));
            painter.LineTo(new Vector2(x, toY));
            painter.Stroke();
        }

        // The branch comes down its own lane and bends into the node's at the last moment, which is
        // what makes a fork readable as one line leaving rather than as two lines meeting: the whole
        // vertical run above belongs to the branch, and only the bend belongs to the parent.
        private static void DrawCurve(Painter2D painter, HistoryCurve curve, float middle)
        {
            var fromX = LaneX(curve.FromLane);
            var toX = LaneX(curve.ToLane);

            // One cubic from the row's top edge straight into the marker, with both control points
            // VERTICAL - the tangent leaves the branch's lane going down and arrives in the parent's
            // going down, so the bend never overshoots sideways into a neighbouring column. A corner
            // would be cheaper and is what this replaced: at a 16pt lane step two corners a row apart
            // read as a zigzag rather than as one line changing column.
            painter.strokeColor = LaneColor(curve.FromLane);
            painter.BeginPath();
            painter.MoveTo(new Vector2(fromX, 0f));
            painter.BezierCurveTo(
                new Vector2(fromX, middle * 0.55f),
                new Vector2(toX, middle * 0.45f),
                new Vector2(toX, middle));
            painter.Stroke();
        }

        private void DrawDot(Painter2D painter, float x, float y)
        {
            var center = new Vector2(x, y);

            if (_row.IsSaved) StrokeCircle(painter, center, SavedRingRadius, SavedColor, LineWidth);

            // The current node is a RING rather than a brighter dot, the same shape a git GUI gives
            // HEAD: a colour difference has to be learned, an outline is read at a glance.
            if (_row.IsCurrent) StrokeCircle(painter, center, CurrentRingRadius, CurrentColor, LineWidth);

            painter.fillColor = _row.IsRoot ? CurrentColor : LaneColor(_row.Lane);
            painter.BeginPath();
            painter.Arc(center, DotRadius, 0f, 360f);
            painter.ClosePath();
            painter.Fill();
        }

        private static void StrokeCircle(Painter2D painter, Vector2 center, float radius, Color color, float width)
        {
            painter.strokeColor = color;
            painter.lineWidth = width;
            painter.BeginPath();
            painter.Arc(center, radius, 0f, 360f);
            painter.ClosePath();
            painter.Stroke();
        }
    }
}