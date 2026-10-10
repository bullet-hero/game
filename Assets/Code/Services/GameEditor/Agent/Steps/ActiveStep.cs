using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>active</c>: whether an object takes part at all, with its whole subtree. </summary>
    public sealed class ActiveStep : AgentStep
    {
        public AgentObjectRef Target;
        public bool Value;

        public override string Verb => "active";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out _, out error)) return false;

            if (RefuseRoot(id, Target, "active", out error)) return false;

            var operation = ctx.Pool.Get<OpLevelObjectActive>();
            operation.Init(id, Value);
            children.Add(operation);
            return true;
        }
    }
}
