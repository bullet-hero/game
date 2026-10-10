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
    /// <summary> <c>audiounkey</c>: removes the audio key on a GLOBAL frame; there must be one. </summary>
    public sealed class AudioUnkeyStep : AgentStep
    {
        public AgentObjectRef Target;
        public KeyTrack Track;
        public int Frame;

        public override string Verb => "audiounkey";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;
            if (!ctx.TryResolveAudio(Target, level, out var id, out var track, out error)) return false;

            var local = track.Span.ToLocalFrame(Frame);
            if (local < FrameRules.MinFrame || AudioKeyStep.Find(AgentAudioTracks.GetList(track, Track), local) == null)
            {
                error = $"{Target} has no {Track} key on frame {Frame}.";
                return false;
            }

            var remove = (IAudioKeyframeOperation)ctx.Pool.Get(AudioKeyOperationTypes.GetStructural(Track));
            remove.InitRemove(id, local);
            children.Add((LevelEditorOperation)remove);
            ctx.Hint(AgentHintKey.LocalKeyframes);
            return true;
        }
    }
}
