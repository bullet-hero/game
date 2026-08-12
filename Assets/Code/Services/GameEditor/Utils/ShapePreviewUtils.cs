using System.Collections.Generic;
using BH.Core;
using BH.SDK.Models.Primitives;
using BH.Services.Shared;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Resolves a ShapeId to its triangle geometry / display name, for read-only preview via
    /// ShapePreviewCanvas and inspector/picker labels. Game-defined shapes
    /// (GameResources.CompositeShapes) are a small IReadOnlyList (linear-scanned) matched by
    /// equality; user-defined ones (the current level's Resources.CompositeShapes) are a
    /// Dictionary&lt;ShapeId,...&gt; (direct lookup) — a Guid id has no range shortcut to pick a bucket
    /// ahead of time, so game-defined is always tried first. Only called when a preview/label needs
    /// (re)drawing, never per-frame.
    /// </summary>
    public static class ShapePreviewUtils
    {
        // Neither branch applies an offset of its own, and that is the fix rather than an omission.
        // This used to shift a built-in preset by VisualPivot - 0.5, so the preview showed a shape
        // sitting somewhere neither the renderer nor collision put it. Both now read the authored
        // coordinates, which is exactly what the mesh is built from.
        //
        // A preset reaching past [-0.5, 0.5] therefore draws slightly outside this canvas's box. That
        // is honest: it is where the shape actually is, and hiding it would put the preview back in
        // the business of disagreeing with the game.

        public static IEnumerable<(Vector2 P1, Vector2 P2, Vector2 P3)> GetTriangles(
            GameResources gameResources, GameData gameData, ShapeId shapeId)
        {
            foreach (var shape in gameResources.CompositeShapes)
            {
                if (shape == null || shape.ShapeId != shapeId) continue;

                foreach (var t in shape.Triangles)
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
        // readably, so resolve it to whatever name is actually available: the game-defined
        // ScriptableObject's own asset name, or the user-defined CompositeShape's authored ShapeName.
        public static string GetDisplayName(GameResources gameResources, GameData gameData, ShapeId shapeId)
        {
            if (!shapeId.IsEnabled()) return "(none)";

            foreach (var shape in gameResources.CompositeShapes)
                if (shape != null && shape.ShapeId == shapeId) return shape.name;

            if (gameData.ValidLevel && gameData.Level.Resources.CompositeShapes.TryGetValue(shapeId, out var composite))
                return string.IsNullOrEmpty(composite.ShapeName) ? "(unnamed)" : composite.ShapeName;

            return "(missing)";
        }
    }
}
