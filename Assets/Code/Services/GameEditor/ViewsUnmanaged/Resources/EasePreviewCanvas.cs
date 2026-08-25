using System.Collections.Generic;
using BH.Services.GameEditor.Settings;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Read-only square canvas drawing an EasePresetScriptable's baked curve via Painter2D - same
    /// normalized-square + Painter2D pattern as ShapePreviewCanvas, but a polyline instead of
    /// filled triangles. X (time, [0,1]) maps directly across the square; Y is normalized against
    /// a fixed [YMin, YMax] range wide enough to show Back/Elastic overshoot without clipping.
    /// </summary>
    public class EasePreviewCanvas : VisualElement
    {
        private const float YMin = -0.6f;
        private const float YMax = 1.6f;

        private readonly EditorSettings _settings;
        private readonly List<Vector2> _points = new();

        // Same size-dependence, and the same picker, as ShapePreviewCanvas - see its constructor for
        // why a canvas filled before its panel is shown draws nothing without this.
        public EasePreviewCanvas(EditorSettings settings)
        {
            _settings = settings;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
        }

        public void SetPoints(IEnumerable<Vector2> points)
        {
            _points.Clear();
            _points.AddRange(points);
            MarkDirtyRepaint();
        }

        private Vector2 WorldToLocal(Vector2 p)
        {
            var size = contentRect.size;
            var normX = p.x - 0.5f;
            var normY = (p.y - YMin) / (YMax - YMin) - 0.5f;
            return new Vector2((normX + 0.5f) * size.x, (0.5f - normY) * size.y);
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            if (_points.Count < 2) return;

            var painter = ctx.painter2D;
            painter.strokeColor = _settings.ShapeEditor.DimColor;
            painter.lineWidth = 2f;

            painter.BeginPath();
            painter.MoveTo(WorldToLocal(_points[0]));
            for (var i = 1; i < _points.Count; i++)
                painter.LineTo(WorldToLocal(_points[i]));
            painter.Stroke();
        }
    }
}
