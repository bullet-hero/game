using System.Collections.Generic;
using BH.Core;
using BH.Services.Shared;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Resolves a colliderId (0..N game-defined presets matching GameResources.CompositeShapes,
    /// or a negative user-defined id from the current level's Resources.CompositeShapes) to its
    /// triangle geometry, for read-only preview via ColliderPreviewCanvas. Linear-scans both
    /// small lists (tens of entries) — only called when a preview needs (re)drawing, never per-frame.
    /// </summary>
    public static class ColliderPreviewUtils
    {
        public static IEnumerable<(Vector2 P1, Vector2 P2, Vector2 P3)> GetTriangles(
            GameResources gameResources, GameData gameData, int colliderId)
        {
            if (colliderId >= 0)
            {
                foreach (var shape in gameResources.CompositeShapes)
                {
                    if (shape.ColliderId != colliderId) continue;
                    foreach (var t in shape.Triangles)
                        yield return (new Vector2(t.point1.x, t.point1.y), new Vector2(t.point2.x, t.point2.y), new Vector2(t.point3.x, t.point3.y));
                    yield break;
                }
                yield break;
            }

            if (!gameData.ValidLevel) yield break;
            foreach (var collider in gameData.Level.Resources.CompositeShapes)
            {
                if (collider.ColliderId != colliderId) continue;
                foreach (var t in collider.Triangles)
                    yield return (new Vector2(t.Point1.X, t.Point1.Y), new Vector2(t.Point2.X, t.Point2.Y), new Vector2(t.Point3.X, t.Point3.Y));
                yield break;
            }
        }
    }
}
