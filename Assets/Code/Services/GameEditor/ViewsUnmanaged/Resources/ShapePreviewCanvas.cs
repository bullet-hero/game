using System.Collections.Generic;
using BH.Services.GameEditor.Settings;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Read-only square canvas drawing every triangle filled and outlined (Painter2D, as ShapeMeshCanvas).
    /// Shows a collider's real shape: base colliders are custom, which a texture preview misrepresents.
    /// </summary>
    public class ShapePreviewCanvas : VisualElement
    {
        private readonly EditorSettings _settings;
        private readonly List<(Vector2 P1, Vector2 P2, Vector2 P3)> _triangles = new();

        // Points are measured against contentRect, and a canvas filled while its panel is hidden gets a 0x0
        // rect (frozen layout): SearchPickerView.Open binds every cell BEFORE Show(). So it repaints on the
        // geometry event.
        public ShapePreviewCanvas(EditorSettings settings)
        {
            _settings = settings;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
        }

        /// <param name="triangles">Null means "nothing to preview" - the inspector passes it when
        /// several selected objects disagree about which shape they use, where drawing the first
        /// one would read as "this is what they all are".</param>
        public void SetTriangles(IEnumerable<(Vector2 P1, Vector2 P2, Vector2 P3)> triangles)
        {
            _triangles.Clear();
            if (triangles != null) _triangles.AddRange(triangles);
            MarkDirtyRepaint();
        }

        private Vector2 WorldToLocal(Vector2 p)
        {
            var size = contentRect.size;
            return new Vector2((p.x + 0.5f) * size.x, (0.5f - p.y) * size.y);
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            if (_triangles.Count == 0) return;

            // A canvas generated before layout measures a 0x0 rect: a full mesh that draws nothing. Refusing
            // it makes the geometry-event repaint the ONLY pass (the picker binds 497 before Show()).
            var size = contentRect.size;
            if (size.x <= 0f || size.y <= 0f) return;

            var painter = ctx.painter2D;
            painter.strokeColor = _settings.ShapeEditor.DimColor;
            painter.fillColor = _settings.ShapeEditor.PreviewFillColor;
            painter.lineWidth = 1f;

            // One path PER triangle: a single batched path leaves holes along shared edges (interior edges
            // are traversed twice and antialias against each other; not the fill rule: 0 of 497 presets mix
            // winding). The picker grid is virtualized (SearchPickerView).
            for (var i = 0; i < _triangles.Count; i++)
            {
                var (p1, p2, p3) = _triangles[i];
                painter.BeginPath();
                painter.MoveTo(WorldToLocal(p1));
                painter.LineTo(WorldToLocal(p2));
                painter.LineTo(WorldToLocal(p3));
                painter.ClosePath();
                painter.Fill();
                painter.Stroke();
            }
        }
    }
}
