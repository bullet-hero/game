using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>layer</c>: the EFFECTIVE draw order. The file stores one relative to the parent, so the
    /// parent chain's sum comes off. </summary>
    public sealed class LayerStep : AgentStep
    {
        public AgentObjectRef Target;
        public int Value;

        public override string Verb => "layer";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out var obj, out error)) return false;

            if (RefuseRoot(id, Target, "layer", out error)) return false;

            var parentLayer = LayerMath.GetGlobalLayer(obj.ParentObjectId, ctx.Scope);
            var local = Value - parentLayer;
            var clamped = local < ValueRules.MinLayer ? ValueRules.MinLayer
                : local > ValueRules.MaxLayer ? ValueRules.MaxLayer : local;
            if (clamped != local)
                ctx.Warn($"layer: {Value} -> {clamped + parentLayer} (its own layer allows " +
                         $"{ValueRules.MinLayer} to {ValueRules.MaxLayer} beside the parent chain's {parentLayer}).");

            var operation = ctx.Pool.Get<OpLevelObjectLayer>();
            operation.Init(id, clamped);
            children.Add(operation);
            ctx.Touch(id);
            ctx.Hint(AgentHintKey.EffectiveLayer);
            return true;
        }
    }
}
