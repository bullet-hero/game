using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> Marks the level AI-generated, in the same undo step as the batch that first touched it. The
    /// runner adds it; it adds nothing when the flag already says yes. </summary>
    public sealed class AiGeneratedStep : AgentStep
    {
        public override string Verb => "ai-generated";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            error = null;
            if (meta.LevelAiGenerated == AiGeneration.Yes) return true;

            var operation = ctx.Pool.Get<OpMetaLevelAiGenerated>();
            operation.Init(AiGeneration.Yes);
            children.Add(operation);
            return true;
        }
    }
}
