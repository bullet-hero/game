using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>name</c>: the editor-facing label of an object. </summary>
    public sealed class NameStep : AgentStep
    {
        public AgentObjectRef Target;
        public string Value;

        public override string Verb => "name";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out _, out error)) return false;

            var operation = ctx.Pool.Get<OpLevelObjectName>();
            operation.Init(id, ClampText(ctx, "name", Value ?? string.Empty, ValueRules.MaxEditorName));
            children.Add(operation);
            ctx.Touch(id);
            return true;
        }
    }
}
