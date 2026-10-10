using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Audio;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>audiotrack</c>: one blank audio track, named by a <c>$ref</c> for the steps after it. Its
    /// name, span, lane and the rest are <see cref="AudioSetStep"/>s on the same ref. </summary>
    public sealed class AudioTrackStep : AgentStep
    {
        public string Ref;
        public int Start;

        public override string Verb => "audiotrack";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;
            if (ctx.IsRefDefined(Ref))
            {
                error = $"{Ref} is already used by an earlier create.";
                return false;
            }

            if (level.Audio.Tracks.Count >= LevelRules.MaxAudioTracks)
            {
                error = $"the level already holds {LevelRules.MaxAudioTracks} audio tracks.";
                return false;
            }

            var start = Clamp(ctx, "start", Start, FrameRules.MinFrame, FrameRules.MaxFrame);
            var create = ctx.Pool.Get<OpLevelCreateAudioTrack>();
            create.Init(start, AudioRules.MinAudioLayer);
            children.Add(create);
            return true;
        }

        public override void Applied(AgentStepContext ctx, IReadOnlyList<LevelEditorOperation> children)
            => ctx.TryDefineAudioRef(Ref, ((OpLevelCreateAudioTrack)children[0]).CreatedAudioId);
    }
}
