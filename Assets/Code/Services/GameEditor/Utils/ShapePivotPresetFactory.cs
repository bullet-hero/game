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
        // A LOOSER TOLERANCE THAN THE FORM COLUMN'S Mathf.Approximately, on purpose: a built-in
        // form's geometry is generated and lands on its box centre exactly, while a level shape's
        // corners were dragged by hand. A button a thousandth of the rect away from the grid's
        // own centre cell is a duplicate of it, not a second answer.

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
                        var canvas = new ShapePreviewCanvas(settings);
                        canvas.SetTriangles(triangles);
                        return canvas;
                    }));
            }

            _cached = presets;
            return _cached;
        }

        // BOTH SHAPE FIELDS ARE READ, not just the drawn one. The pivot is a single point and
        // the renderer and the narrowphase are mapped through the same one
        // (CollisionUtils.LocalToGlobalFast), so "spin this about its balance point" is the same
        // request whether the author is looking at the silhouette or at the hitbox.
        //
        // A BUILT-IN SHAPE IS DELIBERATELY NOT COLLECTED. It is game-defined - which is decided
        // by which collection the id resolves in, never by the id's own value - and the form
        // column beside the grid already carries every built-in form whose centre of mass is
        // not its box centre.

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
                        var canvas = new ShapePreviewCanvas(settings);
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
