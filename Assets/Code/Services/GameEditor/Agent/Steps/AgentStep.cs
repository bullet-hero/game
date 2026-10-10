using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> The shared shape of a verb step: a name for the failure message, an optional hook, and the
    /// clamp every range-checked input goes through. </summary>
    public abstract class AgentStep : IAgentStep
    {
        public abstract string Verb { get; }

        public abstract bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error);

        public virtual void Applied(AgentStepContext ctx, IReadOnlyList<LevelEditorOperation> children)
        {
        }

        /// <summary> Refuses a level-wide verb while a template is the scope: audio, level keys and settings
        /// belong to the level, whatever Prefab Mode is open. </summary>
        protected static bool RefuseInTemplate(AgentStepContext ctx, string verb, out string error)
        {
            error = null;
            if (ctx.Scope is not Prefab) return false;

            error = $"{verb} edits the level, not a template; call prefab_mode_exit first.";
            return true;
        }

        /// <summary> Refuses a verb that is not the template root's to take: its span, layer, activity and
        /// parent are the placement's own, and it cannot be deleted. </summary>
        protected static bool RefuseRoot(ObjectId id, AgentObjectRef reference, string verb, out string error)
        {
            error = null;
            if (id != ObjectId.PrefabRoot) return false;

            error = $"{reference} is the template's root; {verb} does not apply to it.";
            return true;
        }

        /// <summary> Pulls <paramref name="value"/> into [min, max] and says so as <c>field: old -> new</c>.
        /// </summary>
        protected static int Clamp(AgentStepContext ctx, string field, int value, int min, int max)
        {
            var clamped = value < min ? min : value > max ? max : value;
            if (clamped != value) ctx.Warn($"{field}: {value} -> {clamped} (allowed {min} to {max}).");
            return clamped;
        }

        /// <summary> <see cref="Clamp"/> for a float, reported with the number as given. </summary>
        protected static float ClampFloat(AgentStepContext ctx, string field, float value, float min, float max)
        {
            var clamped = value < min ? min : value > max ? max : value;
            if (clamped != value) ctx.Warn($"{field}: {value} -> {clamped} (allowed {min} to {max}).");
            return clamped;
        }

        /// <summary> Cuts a text to <paramref name="max"/> characters and says so. </summary>
        protected static string ClampText(AgentStepContext ctx, string field, string value, int max)
        {
            if (value == null || value.Length <= max) return value;

            ctx.Warn($"{field}: {value.Length} characters -> {max} (the most it holds).");
            return value.Substring(0, max);
        }
    }
}
