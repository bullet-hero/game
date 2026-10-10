using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>unkey</c>: removes the keyframe on a GLOBAL frame; there must be one. </summary>
    public sealed class UnkeyStep : AgentStep
    {
        public AgentObjectRef Target;
        public KeyTrack Track;
        public int Frame;

        public override string Verb => "unkey";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out var obj, out error)) return false;

            error = AgentKeyTracks.WhyNotOn(Track, obj);
            if (error != null) return false;

            var local = AgentStepContext.ToLocalFrame(obj, Frame);
            if (local < FrameRules.MinFrame || AgentKeyTracks.Find(AgentKeyTracks.GetList(Track, obj), local) == null)
            {
                error = $"{Target} has no {Track} key on frame {Frame}.";
                return false;
            }

            var remove = (IKeyframeOperation)ctx.Pool.Get(KeyOperationTypes.GetStructural(Track, obj));
            remove.InitRemove(id, local);
            children.Add((LevelEditorOperation)remove);
            ctx.Touch(id);
            ctx.Hint(AgentHintKey.LocalKeyframes);
            return true;
        }
    }
}
