using System.Collections.Generic;
using BH.Core;
using BH.SDK.Models.Primitives;
using BH.Services.Shared;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    /// <summary> Resolves a ShapeId to its triangle geometry or display name for read-only previews and
    /// labels. Both tiers are dictionary lookups (game-defined: the library's own index; user-defined:
    /// Resources.CompositeShapes). A Guid has no range shortcut for the tier, so game-defined is tried first.
    /// </summary>
    public static class ShapePreviewUtils
    {
        // Neither branch applies an offset of its own: renderer and collision both read the authored
        // coordinates. A built-in shape is AABB-centred inside [-0.5, 0.5] and a level's geometry is clamped
        // into it (Sanitize).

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

        // A raw ShapeId is a Guid string a label cannot show: resolve it to the generated catalogue name
        // (Hexagon_S4_2_T8_I decodes the shape) or the CompositeShape's authored ShapeName.
        public static string GetDisplayName(GameResources gameResources, GameData gameData, ShapeId shapeId)
        {
            if (!shapeId.IsEnabled()) return "(none)";

            var presets = gameResources.ShapePresets;
            if (presets != null && presets.TryGet(shapeId, out var preset)) return preset.Name;

            if (gameData.ValidLevel && gameData.Level.Resources.CompositeShapes.TryGetValue(shapeId, out var composite))
                return string.IsNullOrEmpty(composite.ShapeName) ? "(unnamed)" : composite.ShapeName;

            return "(missing)";
        }

        // The same lookups minus the placeholder answers, which belong to a PICKER CELL (it draws the shape
        // beside them). A caller with no preview (a picker button) needs the id instead; false lets it fall
        // back (ReferenceNameService).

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
