using System.Collections.Generic;
using BH.Core;
using BH.SDK.Models.Primitives;
using BH.Services.Shared;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Resolves a ShapeId to its triangle geometry / display name, for read-only preview via
    /// ShapePreviewCanvas and inspector/picker labels. Both tiers are dictionary lookups now -
    /// game-defined against ShapePresetLibraryScriptable's own index, user-defined against the
    /// level's Resources.CompositeShapes. It used to LINEAR-SCAN the game-defined list, which was
    /// survivable while that list was 78 entries long and is not at 497. A Guid id has no range
    /// shortcut to pick a tier ahead of time, so game-defined is always tried first.
    /// </summary>
    public static class ShapePreviewUtils
    {
        // Neither branch applies an offset of its own, and that is the fix rather than an omission.
        // This used to shift a built-in preset by VisualPivot - 0.5, so the preview showed a shape
        // sitting somewhere neither the renderer nor collision put it. Both now read the authored
        // coordinates, which is exactly what the mesh is built from.
        //
        // Nothing draws outside the canvas's box any more either: a built-in shape is AABB-centred
        // and inside [-0.5, 0.5] by construction, and a level's own geometry is clamped into the
        // same box by ShapeGeometryUtils.Sanitize.

        public static IEnumerable<(Vector2 P1, Vector2 P2, Vector2 P3)> GetTriangles(
            GameResources gameResources, GameData gameData, ShapeId shapeId)
        {
            var presets = gameResources.ShapePresets;
            if (presets != null && presets.TryGet(shapeId, out var preset))
            {
                foreach (var t in preset.Triangles)
                    yield return (
                        new Vector2(t.point1.x, t.point1.y),
                        new Vector2(t.point2.x, t.point2.y),
                        new Vector2(t.point3.x, t.point3.y));
                yield break;
            }

            if (!gameData.ValidLevel) yield break;
            if (!gameData.Level.Resources.CompositeShapes.TryGetValue(shapeId, out var composite)) yield break;

            var vertices = composite.Vertices;
            var indices = composite.Indices;
            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                var a = indices[i];
                var b = indices[i + 1];
                var c = indices[i + 2];
                if (a < 0 || b < 0 || c < 0) continue;
                if (a >= vertices.Count || b >= vertices.Count || c >= vertices.Count) continue;

                yield return (
                    new Vector2(vertices[a].X, vertices[a].Y),
                    new Vector2(vertices[b].X, vertices[b].Y),
                    new Vector2(vertices[c].X, vertices[c].Y));
            }
        }

        // A raw ShapeId is a Guid string - not something a small inspector/picker label can show
        // readably, so resolve it to whatever name is actually available: the generated catalogue
        // name (Hexagon_S4_2_T8_I, which decodes what the shape IS), or the user-defined
        // CompositeShape's authored ShapeName.
        public static string GetDisplayName(GameResources gameResources, GameData gameData, ShapeId shapeId)
        {
            if (!shapeId.IsEnabled()) return "(none)";

            var presets = gameResources.ShapePresets;
            if (presets != null && presets.TryGet(shapeId, out var preset)) return preset.Name;

            if (gameData.ValidLevel && gameData.Level.Resources.CompositeShapes.TryGetValue(shapeId, out var composite))
                return string.IsNullOrEmpty(composite.ShapeName) ? "(unnamed)" : composite.ShapeName;

            return "(missing)";
        }

        // The same two lookups, minus the placeholder answers. Those belong to a PICKER CELL, which
        // draws the shape beside them - "(unnamed)" next to a preview is enough to pick by. A caller
        // with no preview (a picker button's own text) needs the id instead, and false is what lets
        // it fall back to one; see ReferenceNameService.

        /// <summary> The shape's own name, when it has one - the catalogue name for a game-defined
        /// preset, the authored ShapeName for a level's own. </summary>
        public static bool TryGetName(GameResources gameResources, GameData gameData, ShapeId shapeId,
            out string name)
        {
            name = null;
            if (!shapeId.IsEnabled()) return false;

            var presets = gameResources?.ShapePresets;
            if (presets != null && presets.TryGet(shapeId, out var preset))
            {
                name = preset.Name;
                return !string.IsNullOrEmpty(name);
            }

            if (gameData == null || !gameData.ValidLevel) return false;
            if (!gameData.Level.Resources.CompositeShapes.TryGetValue(shapeId, out var composite)) return false;

            name = composite.ShapeName;
            return !string.IsNullOrEmpty(name);
        }
    }
}
