using System.Collections.Generic;
using BH.Services.GameEditor.Settings;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Read-only square canvas mapping its content rect to world space [-0.5, 0.5] x [-0.5, 0.5]
    /// (same convention as ShapeMeshCanvas, Y flipped so +Y is up), drawing every triangle
    /// filled + outlined via Painter2D. No selection/dragging/picking here — used anywhere a
    /// colliderId's actual collision shape needs to be shown instead of its matching texture,
    /// since base colliders implement custom collision shapes for the base textures
    /// (colliderId == textureId by convention) and a texture-based preview would misrepresent it.
    /// </summary>
    public class ShapePreviewCanvas : VisualElement
    {
        private readonly EditorSettings _settings;
        private readonly List<(Vector2 P1, Vector2 P2, Vector2 P3)> _triangles = new();

        public ShapePreviewCanvas(EditorSettings settings)
        {
            _settings = settings;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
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

            var painter = ctx.painter2D;
            painter.strokeColor = _settings.ShapeDimColor;
            painter.fillColor = _settings.ShapePreviewFillColor;
            painter.lineWidth = 1f;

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
