using System.Collections.Generic;
using BH.GameEditor.Composites.Values;
using BH.SDK.Services.Shapes;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    // WHY THIS LIVES HERE AND NOT BESIDE THE VIEW IT FEEDS: AlignmentPresetsView is in GameEditor,
    // which is engine-and-UI-agnostic editing logic and has no reference to Services.GameEditor - so
    // it cannot reach ShapePreviewCanvas, the one thing in the project that can draw a shape into a
    // VisualElement. The view therefore takes a factory and this supplies it, which keeps the
    // dependency pointing the way the assemblies already do.
    //
    // The geometry is built from the CATALOGUE rather than read out of the generated library, and
    // that is deliberate: six small shapes built once when an inspector opens costs nothing, and it
    // means the preset column draws correctly in a project whose library has not been generated yet
    // - which is exactly the state somebody debugging the generator is in.

    /// <summary> The "pivot on this form's centre of mass" buttons, for AlignmentPresetsView. </summary>
    public static class ShapePivotPresetFactory
    {
        private static IReadOnlyList<ShapePivotPreset> _cached;

        public static IReadOnlyList<ShapePivotPreset> Build(EditorSettings settings)
        {
            if (_cached != null) return _cached;

            var presets = new List<ShapePivotPreset>(8);
            foreach (var form in ShapeCatalogService.EnumerateForms())
            {
                var pivot = ShapeCatalogService.GetCentroidPivot(form);
                if (Mathf.Approximately(pivot.X, 0.5f) && Mathf.Approximately(pivot.Y, 0.5f)) continue;

                var triangles = BuildTriangles(form);
                presets.Add(new ShapePivotPreset(new float2(pivot.X, pivot.Y), form.Name,
                    () =>
                    {
                        var canvas = new ShapePreviewCanvas(settings);
                        canvas.SetTriangles(triangles);
                        return canvas;
                    }));
            }

            _cached = presets;
            return _cached;
        }

        private static List<(Vector2 P1, Vector2 P2, Vector2 P3)> BuildTriangles(ShapeForm form)
        {
            var result = new List<(Vector2, Vector2, Vector2)>();

            var shape = ShapeCatalogService.Build(new ShapeParameters(form));
            if (shape == null) return result;

            var vertices = shape.Vertices;
            var indices = shape.Indices;
            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                var a = vertices[indices[i]];
                var b = vertices[indices[i + 1]];
                var c = vertices[indices[i + 2]];

                result.Add((new Vector2(a.X, a.Y), new Vector2(b.X, b.Y), new Vector2(c.X, c.Y)));
            }
            return result;
        }
    }
}
