using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    // ONE ELEMENT PER CLIP IS A COST THAT GROWS WITH THE LEVEL, and past a few thousand clips it is
    // the whole frame budget - paid in a paused editor with nothing moving, since a VisualElement
    // costs style resolution, layout, a clipping context and its own draw range whether or not it
    // changed. This element is the other half of the answer: everything too small to be read,
    // hovered or grabbed is drawn here as a flat rectangle in ONE mesh, and only what the author can
    // actually interact with keeps an element of its own (TimelineItemsDrawer.NeedsElement).
    //
    // What changes is the UNIT COST, not the count: both paths still walk whatever the viewport
    // query returned. A clip here is four vertices written into a buffer and nothing else, where an
    // element is a style resolution, a layout entry, a clipping context and a draw range that go on
    // costing something every frame after the one that created them. The count only stops mattering
    // because of what the count is multiplied by.
    //
    // What is given up, deliberately: rounded corners, borders, the :hover and :checked pseudo-
    // classes, and the label. None of them mean anything at three pixels wide, and a SELECTED clip
    // is always drawn as a real element, so selection never has to be expressed here.

    /// <summary>
    /// Draws timeline clips too small to own a VisualElement as flat rectangles in a single mesh.
    /// Rebuilt per <see cref="TimelineItemsDrawer"/> draw: <see cref="BeginFrame"/>, one
    /// <see cref="AddQuad"/> per clip, <see cref="EndFrame"/>.
    /// </summary>
    public sealed class TimelineItemsMesh : VisualElement
    {
        /// <summary> USS class this element is styled by - see TimelineStyle.uss. </summary>
        public const string ClassName = "timeline-items-mesh";

        // A custom USS property rather than a literal here, so a mesh-drawn clip and a real one are
        // the same colour by construction. It resolves only while TimelineStyle.uss is attached to
        // the panel this element lives in (EditorScreen.uxml references it for that reason, the same
        // way FrameHierarchyStyle.uss is attached to both a row template and the screen); the field
        // default below is what a panel without it falls back to, and is --color-background2's own
        // shipped value.
        private static readonly CustomStyleProperty<Color> FillProperty = new("--item-fill");

        // MeshGenerationContext.Allocate is capped at 65535 vertices, i.e. 16383 quads, per call -
        // the same cap AudioWaveformElement's header records for Painter2D. More than that is
        // several allocations rather than a refusal, since what is drawn here is bounded by the
        // viewport and not by the level.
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

        // Unconditional rather than "did anything change": the drawer's Draw itself runs only when
        // the view was marked dirty (a scroll, a zoom, an edit), so a paused editor with nothing
        // happening repaints nothing, and comparing two thousand-rectangle lists to find that out
        // would cost more than the repaint it saves.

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
