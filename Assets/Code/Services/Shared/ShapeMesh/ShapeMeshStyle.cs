using System;
using UnityEngine;

namespace BH.Services.Shared.ShapeMesh
{
    // Field names are serialized data: EditorSettings stores one under _shapeEditor, so a rename loses it.

    /// <summary> How <see cref="ShapeMeshCanvas"/> and <see cref="ShapePreviewCanvas"/> draw: handle size,
    /// the colours, the snap grid. </summary>
    [Serializable]
    public class ShapeMeshStyle
    {
        [SerializeField] private float _pointHandleRadius = 6f;
        public float PointHandleRadius => _pointHandleRadius;

        [SerializeField] private Color _dimColor = new(0.6f, 0.6f, 0.6f, 1f);
        public Color DimColor => _dimColor;

        [SerializeField] private Color _selectedColor = new(1f, 0.85f, 0.2f, 1f);
        public Color SelectedColor => _selectedColor;

        [SerializeField] private Color _edgeColor = new(0.8f, 0.8f, 0.85f, 1f);
        public Color EdgeColor => _edgeColor;

        [SerializeField] private Color _triangleFillColor = new(0.35f, 0.55f, 1f, 0.28f);
        public Color TriangleFillColor => _triangleFillColor;

        // What a save is about to drop or repair - a point connected to nothing, an edge closing no
        // triangle - is drawn in this colour while editing. It never blocks.
        [SerializeField] private Color _invalidColor = new(0.95f, 0.35f, 0.3f, 1f);
        public Color InvalidColor => _invalidColor;

        // Grid a dragged point snaps to, in the shape's own [-0.5, 0.5] space. 0 disables snapping.
        [SerializeField] private float _gridSnapStep = 0.05f;
        public float GridSnapStep => _gridSnapStep;

        // Read-only previews: a light fill so tiny triangles stay legible, outlined in DimColor.
        [SerializeField] private Color _previewFillColor = new(0.6f, 0.6f, 0.6f, 0.35f);
        public Color PreviewFillColor => _previewFillColor;
    }
}
