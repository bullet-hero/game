using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Values;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>text</c>: what a text object says. A plain string is a single-language value. </summary>
    public sealed class TextStep : AgentStep
    {
        public AgentObjectRef Target;
        public string Plain;
        public IString Value;

        public override string Verb => "text";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out var obj, out error)) return false;
            if (obj is not TextObject)
            {
                error = $"{Target} is not a text object.";
                return false;
            }

            var value = Value ?? new StringValue
            {
                Value = ClampText(ctx, "text", Plain ?? string.Empty, ValueRules.MaxGameString),
            };

            var operation = ctx.Pool.Get<OpLevelObjectText>();
            operation.Init(id, value);
            children.Add(operation);
            return true;
        }
    }
}
