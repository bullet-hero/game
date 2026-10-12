using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Resources;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>shapedelete</c>: removes level shapes no object draws or collides with, named, or every
    /// such one (<see cref="Unused"/>); one still in use is refused. An undo brings them back. </summary>
    public sealed class ShapeDeleteStep : AgentStep
    {
        public List<string> Shapes = new();
        public bool Unused;

        public override string Verb => "shapedelete";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;
            if (ctx.Registry == null)
            {
                error = "shapes can only be removed while the game runs the level.";
                return false;
            }

            var used = UsedShapes(level, null);
            var targets = new List<ShapeId>();
            foreach (var text in Shapes)
            {
                if (!ShapeStep.TryFindShape(level, text, out var id, out error, ctx)) return false;
                if (!level.Resources.CompositeShapes.ContainsKey(id))
                {
                    error = $"{text} is a built-in shape; only a level shape can be removed.";
                    return false;
                }

                if (used.Contains(id))
                {
                    error = $"{text} is still drawn or used as a collider; change those objects' shape first.";
                    return false;
                }

                if (!targets.Contains(id)) targets.Add(id);
            }

            if (Unused)
                foreach (var id in level.Resources.CompositeShapes.Keys)
                    if (!used.Contains(id) && !targets.Contains(id))
                        targets.Add(id);

            if (targets.Count == 0) ctx.Warn("shapedelete: no level shape is unused; nothing was removed.");

            foreach (var id in targets)
            {
                var remove = ctx.Pool.Get<OpLevelRemoveShapeResource>();
                remove.Init(id, ctx.Registry);
                children.Add(remove);
            }

            return true;
        }

        /// <summary> Every level shape an object of the level or of a template draws or collides with, the
        /// objects in <paramref name="ignore"/> left out. </summary>
        public static HashSet<ShapeId> UsedShapes(Level level, ICollection<ObjectId> ignore,
            IObjectScope ignoreScope = null)
        {
            var used = new HashSet<ShapeId>();
            Collect(level.Game, ignoreScope == level.Game ? ignore : null, used);
            foreach (var template in level.Resources.Prefabs.Values)
                Collect(template, ignoreScope == template ? ignore : null, used);
            return used;
        }

        private static void Collect(IObjectScope scope, ICollection<ObjectId> ignore, HashSet<ShapeId> used)
        {
            if (scope?.Objects == null) return;
            foreach (var pair in scope.Objects)
            {
                if (pair.Value is not ShapeObject shape || (ignore != null && ignore.Contains(pair.Key))) continue;
                used.Add(shape.ShapeId);
                used.Add(shape.ColliderId);
            }
        }
    }
}
