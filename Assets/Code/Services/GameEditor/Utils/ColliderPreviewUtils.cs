using System.Collections.Generic;
using BH.Core;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Shared;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Resolves a colliderId to its triangle geometry / display name, for read-only preview via
    /// ColliderPreviewCanvas and inspector/picker labels. Game-defined shapes
    /// (GameResources.CompositeShapes) are a small IReadOnlyList (linear-scanned) matched by
    /// equality; user-defined ones (the current level's Resources.CompositeShapes) are a
    /// Dictionary&lt;ColliderId,...&gt; (direct lookup) — unlike the old int-based ColliderId there's
    /// no id-range shortcut to pick a bucket ahead of time, so game-defined is always tried first.
    /// Only called when a preview/label needs (re)drawing, never per-frame.
    /// </summary>
    public static class ColliderPreviewUtils
    {
        public static IEnumerable<(Vector2 P1, Vector2 P2, Vector2 P3)> GetTriangles(
            GameResources gameResources, GameData gameData, ColliderId colliderId)
        {
            foreach (var shape in gameResources.CompositeShapes)
            {
                if (shape.ColliderId != colliderId) continue;

                // Shapes whose VisualPivot isn't the box center (0.5, 0.5) are authored with
                // triangle coordinates that extend outside [-0.5, 0.5] by design — at real
                // gameplay/render time that's fine, the object's own pivot is set to match and
                // everything lines up. This preview has no such pivot to apply, so shift the
                // triangles back by the same offset to keep the shape centered in the canvas.
                var offsetX = shape.VisualPivot.x - 0.5f;
                var offsetY = shape.VisualPivot.y - 0.5f;
                foreach (var t in shape.Triangles)
                    yield return (
                        new Vector2(t.point1.x + offsetX, t.point1.y + offsetY),
                        new Vector2(t.point2.x + offsetX, t.point2.y + offsetY),
                        new Vector2(t.point3.x + offsetX, t.point3.y + offsetY));
                yield break;
            }

            if (!gameData.ValidLevel) yield break;
            if (!gameData.Level.Resources.CompositeShapes.TryGetValue(colliderId, out var collider)) yield break;

            foreach (var t in collider.Triangles)
                yield return (new Vector2(t.Point1.X, t.Point1.Y), new Vector2(t.Point2.X, t.Point2.Y), new Vector2(t.Point3.X, t.Point3.Y));
        }

        // A raw ColliderId is a Guid string - not something a small inspector/picker label can show
        // readably, so resolve it to whatever name is actually available: the game-defined
        // ScriptableObject's own asset name, or the user-defined CompositeCollider's authored
        // ColliderName.
        public static string GetDisplayName(GameResources gameResources, GameData gameData, ColliderId colliderId)
        {
            if (!colliderId.IsEnabled()) return "(none)";

            foreach (var shape in gameResources.CompositeShapes)
                if (shape.ColliderId == colliderId) return shape.name;

            if (gameData.ValidLevel && gameData.Level.Resources.CompositeShapes.TryGetValue(colliderId, out var collider))
                return string.IsNullOrEmpty(collider.ColliderName) ? "(unnamed)" : collider.ColliderName;

            return "(missing)";
        }
    }
}
