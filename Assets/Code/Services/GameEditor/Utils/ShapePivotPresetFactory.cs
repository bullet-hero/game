using System.Collections.Generic;
using BH.GameEditor.Composites.Values;
using BH.SDK.Models.Data;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using BH.SDK.Services.Shapes;
using BH.SDK.Utils;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared.ShapeMesh;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    // Lives here because AlignmentPresetsView is in GameEditor, which has no reference to Services.GameEditor
    // and cannot reach ShapePreviewCanvas; the view takes a factory. Geometry comes from the CATALOGUE, not
    // the generated library (six small shapes cost nothing, and the column draws before generation).

    /// <summary> The "pivot on this form's centre of mass" buttons, for AlignmentPresetsView. </summary>
    public static class ShapePivotPresetFactory
    {
        // A looser tolerance than the form column's Mathf.Approximately, on purpose: built-in geometry lands
        // on its box centre exactly, a level shape's corners were dragged by hand. A thousandth off the
        // centre cell is a duplicate.

        /// <summary> How far a shape has to balance from its box centre to earn a button. </summary>
        private const float BoxCentreEpsilon = 1e-3f;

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
                        var canvas = new ShapePreviewCanvas(settings.ShapeEditor);
                        canvas.SetTriangles(triangles);
                        return canvas;
                    }));
            }

            _cached = presets;
            return _cached;
        }

        // BOTH shape fields are read: the pivot is one point shared by renderer and narrowphase
        // (CollisionUtils.LocalToGlobalFast). A built-in shape is NOT collected: it is game-defined (decided
        // by the collection the id resolves in) and the form column already carries the off-centre ones.

        /// <summary> The level-defined shapes these objects use that are worth a centre-of-mass
        /// button, in first-seen order. Clears <paramref name="result"/> first. </summary>
        public static void CollectPivotShapes(IReadOnlyList<RectObject> objects,
            LevelResources resources, List<CompositeShape> result)
        {
            result.Clear();
            if (objects == null || resources?.CompositeShapes == null) return;

            for (var i = 0; i < objects.Count; i++)
            {
                if (objects[i] is not ShapeObject shape) continue;
                TryCollect(shape.ShapeId, resources, result);
                TryCollect(shape.ColliderId, resources, result);
            }
        }

        private static void TryCollect(ShapeId shapeId, LevelResources resources,
            List<CompositeShape> result)
        {
            if (!shapeId.IsEnabled()) return;
            if (!resources.CompositeShapes.TryGetValue(shapeId, out var shape) || shape == null) return;

            for (var i = 0; i < result.Count; i++)
                if (result[i].ShapeId == shapeId) return;

            var pivot = ShapeGeometryUtils.GetCentroidPivot(shape);
            if (math.abs(pivot.X - 0.5f) < BoxCentreEpsilon &&
                math.abs(pivot.Y - 0.5f) < BoxCentreEpsilon) return;

            result.Add(shape);
        }

        // THE LEVEL'S OWN SHAPES ARE APPENDED, never substituted for the forms, and they are not
        // cached: the forms are the same on every selection while these are whatever is
        // selected right now (see InspectorKeyPivotView).

        /// <summary> The form buttons plus one per level-defined shape handed in. </summary>
        public static IReadOnlyList<ShapePivotPreset> Build(EditorSettings settings,
            IReadOnlyList<CompositeShape> levelShapes)
        {
            var forms = Build(settings);
            if (levelShapes == null || levelShapes.Count == 0) return forms;

            var presets = new List<ShapePivotPreset>(forms.Count + levelShapes.Count);
            presets.AddRange(forms);

            foreach (var shape in levelShapes)
            {
                var pivot = ShapeGeometryUtils.GetCentroidPivot(shape);
                var triangles = BuildTriangles(shape);
                presets.Add(new ShapePivotPreset(new float2(pivot.X, pivot.Y), shape.ShapeName,
                    () =>
                    {
                        var canvas = new ShapePreviewCanvas(settings.ShapeEditor);
                        canvas.SetTriangles(triangles);
                        return canvas;
                    }));
            }

            return presets;
        }

        private static List<(Vector2 P1, Vector2 P2, Vector2 P3)> BuildTriangles(ShapeForm form)
            => BuildTriangles(ShapeCatalogService.Build(new ShapeParameters(form)));

        private static List<(Vector2 P1, Vector2 P2, Vector2 P3)> BuildTriangles(CompositeShape shape)
        {
            var result = new List<(Vector2, Vector2, Vector2)>();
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
