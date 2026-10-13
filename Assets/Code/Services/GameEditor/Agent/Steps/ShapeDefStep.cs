using System;
using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Resources;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>shapedef</c>: a level shape from one outline, fitted to its bounds and triangulated,
    /// drawn and hit at once. An outline the level already holds is reused, so repeats cost one shape. With
    /// <see cref="Replace"/> it rewrites that level shape instead. </summary>
    public sealed class ShapeDefStep : AgentStep
    {
        /// <summary> Corners closer than this in the fitted box count as the same when a shape is reused.
        /// </summary>
        private const float SameGeometry = 1e-4f;

        public string Ref;
        public string Name;
        public List<Vector2Value> Points = new();

        /// <summary> A level shape (guid, name or ref) whose geometry this rewrites; null to define one.
        /// </summary>
        public string Replace;

        /// <summary> The outline of a polygon <c>create</c>, named after its object rather than by the AI.
        /// </summary>
        public bool FromObject;

        /// <summary> The outline's bounds as given: the size and centre an object drawing it at scale 1
        /// takes. Set by <see cref="TryBuild"/>. </summary>
        public float CenterX, CenterY, Width, Height;

        public override string Verb => "shapedef";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (ctx.IsRefDefined(Ref))
            {
                error = $"{Ref} is already used by an earlier op.";
                return false;
            }

            if (!TryBuild(out var vertices, out var indices, out error)) return false;

            var name = ClampText(ctx, "name", string.IsNullOrWhiteSpace(Name) ? Ref.TrimStart('$') : Name,
                ValueRules.MaxEditorName);

            if (Replace != null)
            {
                if (!ShapeStep.TryFindShape(level, Replace, out var target, out error, ctx)) return false;
                if (!level.Resources.CompositeShapes.ContainsKey(target))
                {
                    error = $"{Replace} is a built-in shape; only a level shape can be rewritten.";
                    return false;
                }

                var update = ctx.Pool.Get<OpLevelUpdateShapeResource>();
                update.Init(target, ctx.Registry, name, vertices, indices);
                children.Add(update);
                ctx.DefineShape(Ref, target);
                return true;
            }

            var existing = FindSame(level, vertices, indices);
            if (existing.HasValue)
            {
                RenameSharedOutline(ctx, level, existing.Value, name, children);
                ctx.DefineShape(Ref, existing.Value);
                return true;
            }

            if (level.Resources.CompositeShapes.Count >= ResourceRules.MaxCompositeShapes)
            {
                error = $"the level already holds {ResourceRules.MaxCompositeShapes} shapes.";
                return false;
            }

            if (ctx.Registry == null)
            {
                error = "shapes can only be defined while the game runs the level.";
                return false;
            }

            var shape = new CompositeShape(ShapeId.NewGuid(), name, vertices, indices);
            var add = ctx.Pool.Get<OpLevelAddShapeResource>();
            add.Init(shape, ctx.Registry);
            children.Add(add);
            ctx.DefineShape(Ref, shape.ShapeId);
            return true;
        }

        /// <summary> The fitted, triangulated outline; false with a reason when it cannot be one shape.
        /// </summary>
        public bool TryBuild(out List<Vector2Value> vertices, out List<int> indices, out string error)
        {
            error = null;
            vertices = null;
            indices = null;

            if (Points.Count < 3 || Points.Count > ShapePolygonUtils.MaxOutlinePoints)
            {
                error = $"an outline has 3 to {ShapePolygonUtils.MaxOutlinePoints} points, not {Points.Count}.";
                return false;
            }

            vertices = ShapePolygonUtils.FitToBox(Points, out CenterX, out CenterY, out Width, out Height);
            if (Width <= 0f || Height <= 0f)
            {
                error = "the outline is a line: it needs extent on both axes.";
                return false;
            }

            if (!ShapePolygonUtils.TryTriangulate(vertices, out indices))
            {
                error = "the outline crosses itself or folds back" + Crossing(Points)
                                                                   + "; give the corners in order around the edge.";
                return false;
            }

            return true;
        }

        /// <summary> Where an outline goes wrong, as ": edge 2-3 crosses edge 5-6" (corners counted from 0),
        /// or empty when no pair of edges cuts through each other. </summary>
        public static string Crossing(IReadOnlyList<Vector2Value> points)
        {
            var count = points.Count;
            for (var i = 0; i < count; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % count];
                if (Math.Abs(a.X - b.X) < float.Epsilon && Math.Abs(a.Y - b.Y) < float.Epsilon)
                    return $": corners {i} and {(i + 1) % count} are the same point";

                for (var j = i + 2; j < count; j++)
                {
                    if (i == 0 && j == count - 1) continue;

                    var c = points[j];
                    var d = points[(j + 1) % count];
                    if (Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0)
                        return $": edge {i}-{(i + 1) % count} crosses edge {j}-{(j + 1) % count}";
                }
            }

            return "";
        }

        private static double Side(Vector2Value a, Vector2Value b, Vector2Value p)
            => ((double)b.X - a.X) * ((double)p.Y - a.Y) - ((double)b.Y - a.Y) * ((double)p.X - a.X);

        // A shape named after the first object that drew it reads as that object's everywhere it is reused,
        // so a second object reusing it renames it by its form. A name the AI gave a shapedef stays.
        private void RenameSharedOutline(AgentStepContext ctx, Level level, ShapeId id, string name,
            List<LevelEditorOperation> children)
        {
            if (!FromObject || ctx.Registry == null || ctx.Scope == null) return;
            if (!level.Resources.CompositeShapes.TryGetValue(id, out var shape) || shape.ShapeName == name) return;

            var namedAfterUser = false;
            foreach (var obj in ctx.Scope.Objects.Values)
                if (obj is ShapeObject user && user.ShapeId == id && user.Name == shape.ShapeName)
                    namedAfterUser = true;
            if (!namedAfterUser) return;

            var update = ctx.Pool.Get<OpLevelUpdateShapeResource>();
            update.Init(id, ctx.Registry, FormName(shape.Vertices.Count), new List<Vector2Value>(shape.Vertices),
                new List<int>(shape.Indices));
            children.Add(update);
        }

        /// <summary> The name a shared outline takes: what it is, not who drew it first. </summary>
        public static string FormName(int corners) => corners switch
        {
            3 => "triangle",
            4 => "quad",
            _ => "polygon " + corners,
        };

        private static ShapeId? FindSame(Level level, List<Vector2Value> vertices, List<int> indices)
        {
            foreach (var pair in level.Resources.CompositeShapes)
            {
                var shape = pair.Value;
                if (shape?.Vertices == null || shape.Indices == null) continue;
                if (shape.Vertices.Count != vertices.Count || shape.Indices.Count != indices.Count) continue;

                var same = true;
                for (var i = 0; i < vertices.Count && same; i++)
                    same = shape.Vertices[i] != null
                           && Math.Abs(shape.Vertices[i].X - vertices[i].X) < SameGeometry
                           && Math.Abs(shape.Vertices[i].Y - vertices[i].Y) < SameGeometry;
                for (var i = 0; i < indices.Count && same; i++)
                    same = shape.Indices[i] == indices[i];

                if (same) return pair.Key;
            }

            return null;
        }
    }
}