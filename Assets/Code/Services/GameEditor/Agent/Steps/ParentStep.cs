using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>parent</c>: moves an object under another, or to the root. The operation re-solves the
    /// local layer, so the effective one stays where it was. </summary>
    public sealed class ParentStep : AgentStep
    {
        public AgentObjectRef Target;
        public bool ToRoot;
        public AgentObjectRef Parent;

        public override string Verb => "parent";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out _, out error)) return false;

            if (RefuseRoot(id, Target, "parent", out error)) return false;

            var parentId = ObjectId.Null;
            if (!ToRoot && !TryResolveParent(ctx, Parent, out parentId, out error)) return false;

            // An object cannot sit under itself or under its own descendant.
            var guard = ctx.Scope.Objects.Count;
            for (var cursor = parentId; guard-- > 0 && ctx.Scope.Objects.TryGetValue(cursor, out var above);
                 cursor = above.ParentObjectId)
            {
                if (cursor != id) continue;

                error = $"{Target} cannot be parented under {Parent}: that would make a cycle.";
                return false;
            }

            if (HierarchyMath.WouldExceedDepth(ctx.Scope, id, parentId))
            {
                error = $"under {Parent} the hierarchy would be deeper than {LevelRules.MaxObjectDepth}.";
                return false;
            }

            var operation = ctx.Pool.Get<OpLevelObjectParent>();
            operation.Init(id, parentId);
            children.Add(operation);
            ctx.Touch(id);
            ctx.MarkLane(id);
            return true;
        }
    }
}
