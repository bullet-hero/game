using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;

namespace BH.GameEditor.Agent
{
    /// <summary> One atomic verb of an AI batch: pure data, parsed by the runner, that rents and initialises
    /// the operations applying it. <see cref="OpAgentBatch"/> runs them one at a time. </summary>
    public interface IAgentStep
    {
        /// <summary> The verb this step came from, for the failure message. </summary>
        string Verb { get; }

        /// <summary> Validates against the level AS EARLIER STEPS LEFT IT, then rents and initialises the
        /// child operations into <paramref name="children"/>. False names the reason in
        /// <paramref name="error"/>; whatever it already rented is released by the batch. </summary>
        bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error);

        /// <summary> Called once every child of this step has been applied, so a creation can name what it
        /// made for the steps after it. </summary>
        void Applied(AgentStepContext ctx, IReadOnlyList<LevelEditorOperation> children);
    }
}
