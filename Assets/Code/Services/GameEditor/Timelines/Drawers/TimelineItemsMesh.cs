using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    // Clips too small to read, hover or grab are drawn here as flat quads in ONE mesh; what drops is the
    // unit cost, not the count. It gives up corners, borders, :hover, :checked and the label; a SELECTED
    // clip is always a real element (Docs/Editor/TIMELINES.md, "Drawing a lot of clips").

    /// <summary> Draws clips too small for a VisualElement as flat rectangles in one mesh: BeginFrame, one
    /// AddQuad per clip, EndFrame. </summary>
    public sealed class TimelineItemsMesh : VisualElement
    {
        /// <summary> USS class this element is styled by - see TimelineStyle.uss. </summary>
        public const string ClassName = "timeline-items-mesh";

        // A custom USS property so a mesh clip and a real one share a colour; it resolves only while
        // TimelineStyle.uss is attached to the panel (EditorScreen.uxml references it), else the field
        // default (--color-background2's).
        private static readonly CustomStyleProperty<Color> FillProperty = new("--item-fill");

        // Allocate caps at 65535 vertices; more is several allocations, since what is drawn is bounded by
        // the viewport and not by the level.
        private const int MaxQuadsPerAllocation = 16000;

        // A clip narrower than one pixel is either invisible or flickers as it crosses a pixel
        // boundary while panning. Widening it to one pixel is what makes a dense cluster read as a
        // solid band, which is the honest picture of what is there.
        private const float MinQuadWidthPx = 1f;

        private readonly List<Quad> _quads = new(256);
        private Color _fill = new(30f / 255f, 30f / 255f, 30f / 255f, 1f);

        public TimelineItemsMesh()
        {
            AddToClassList(ClassName);

            // Hit testing is a point query against the segment tree (TimelineItemsDrawer
            // .TryResolveItemAt) and never an element pick, so this layer must not swallow a press
            // meant for the timeline's own pan/select gesture underneath it.
            pickingMode = PickingMode.Ignore;

            style.position = Position.Absolute;
            style.left = 0f;
            style.top = 0f;
            style.right = 0f;
            style.bottom = 0f;

            generateVisualContent += OnGenerateVisualContent;
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyleResolved);
        }

        /// <summary> Drops last draw's rectangles. </summary>
        public void BeginFrame() => _quads.Clear();

        /// <summary> One clip, in this layer's own content-pixel space - the same space
        /// TimelineItemsDrawer translates its elements in. Null tint = the styled fill. </summary>
        public void AddQuad(float x, float y, float width, float height, Color? tint)
        {
            _quads.Add(new Quad
            {
                Rect = new Rect(x, y, Mathf.Max(width, MinQuadWidthPx), height),
                Tint = tint,
            });
        }

        // Unconditional: Draw runs only when the view was marked dirty, and diffing two thousand-rectangle
        // lists would cost more than the repaint.

        /// <summary> Commits the rectangles added since <see cref="BeginFrame"/>. </summary>
        public void EndFrame() => MarkDirtyRepaint();

        private void OnCustomStyleResolved(CustomStyleResolvedEvent e)
        {
            if (!e.customStyle.TryGetValue(FillProperty, out var fill)) return;

            _fill = fill;
            MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            for (var start = 0; start < _quads.Count; start += MaxQuadsPerAllocation)
            {
                var count = Mathf.Min(MaxQuadsPerAllocation, _quads.Count - start);
                var mesh = context.Allocate(count * 4, count * 6);

                for (var i = 0; i < count; i++)
                    WriteQuad(mesh, _quads[start + i], i * 4);
            }
        }

        // Indices are relative to this allocation's own vertex block, so baseVertex is the quad's
        // index within the batch and not within _quads.
        private void WriteQuad(MeshWriteData mesh, in Quad quad, int baseVertex)
        {
            var rect = quad.Rect;
            var color = quad.Tint ?? _fill;

            mesh.SetNextVertex(Corner(rect.xMin, rect.yMin, color));
            mesh.SetNextVertex(Corner(rect.xMax, rect.yMin, color));
            mesh.SetNextVertex(Corner(rect.xMax, rect.yMax, color));
            mesh.SetNextVertex(Corner(rect.xMin, rect.yMax, color));

            mesh.SetNextIndex((ushort)(baseVertex + 0));
            mesh.SetNextIndex((ushort)(baseVertex + 1));
            mesh.SetNextIndex((ushort)(baseVertex + 2));
            mesh.SetNextIndex((ushort)(baseVertex + 2));
            mesh.SetNextIndex((ushort)(baseVertex + 3));
            mesh.SetNextIndex((ushort)(baseVertex + 0));
        }

        private static Vertex Corner(float x, float y, Color color) => new()
        {
            position = new Vector3(x, y, Vertex.nearZ),
            tint = color,
        };

        private struct Quad
        {
            public Rect Rect;
            public Color? Tint;
        }
    }
}
