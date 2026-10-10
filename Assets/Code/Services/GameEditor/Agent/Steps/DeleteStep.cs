using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>delete</c>: each named object with its whole subtree, children first so an undo
    /// restores a
    /// parent before its child - what the editor's own delete does. </summary>
    public sealed class DeleteStep : AgentStep
    {
        public List<AgentObjectRef> Ids = new();

        public override string Verb => "delete";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            var roots = new List<ObjectId>(Ids.Count);
            foreach (var reference in Ids)
            {
                if (!ctx.TryResolveObject(reference, out var id, out _, out error)) return false;
                if (RefuseRoot(id, reference, "delete", out error)) return false;
                roots.Add(id);
            }

            var targets = new List<ObjectId>();
            ObjectSubtreeUtils.CollectIds(ctx.Scope, roots, targets);

            for (var i = targets.Count - 1; i >= 0; i--)
            {
                var operation = ctx.Pool.Get<OpLevelDeleteObject>();
                operation.Init(targets[i]);
                children.Add(operation);
            }

            error = null;
            return true;
        }
    }
}
