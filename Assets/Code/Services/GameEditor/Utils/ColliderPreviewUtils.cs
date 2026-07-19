using System.Collections.Generic;
using BH.Core;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Shared;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Resolves a colliderId (0..N game-defined presets matching GameResources.CompositeShapes,
    /// or a negative user-defined id from the current level's Resources.CompositeShapes) to its
    /// triangle geometry, for read-only preview via ColliderPreviewCanvas. Game-defined shapes are
    /// a small IReadOnlyList (linear-scanned), user-defined ones are a Dictionary&lt;ColliderId,...&gt;
    /// (direct lookup) — only called when a preview needs (re)drawing, never per-frame.
    /// </summary>
    public static class ColliderPreviewUtils
    {
        public static IEnumerable<(Vector2 P1, Vector2 P2, Vector2 P3)> GetTriangles(
            GameResources gameResources, GameData gameData, ColliderId colliderId)
        {
            if (colliderId.IsGameDefined())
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
                yield break;
            }

            if (!gameData.ValidLevel) yield break;
            if (!gameData.Level.Resources.CompositeShapes.TryGetValue(colliderId, out var collider)) yield break;

            foreach (var t in collider.Triangles)
                yield return (new Vector2(t.Point1.X, t.Point1.Y), new Vector2(t.Point2.X, t.Point2.Y), new Vector2(t.Point3.X, t.Point3.Y));
        }
    }
}
