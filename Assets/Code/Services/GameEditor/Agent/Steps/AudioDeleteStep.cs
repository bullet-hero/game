using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Audio;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>audiodelete</c>: removes audio tracks with their keys; an undo brings them back. </summary>
    public sealed class AudioDeleteStep : AgentStep
    {
        public List<AgentObjectRef> Ids = new();

        public override string Verb => "audiodelete";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;

            var seen = new HashSet<AudioId>();
            foreach (var reference in Ids)
            {
                if (!ctx.TryResolveAudio(reference, level, out var id, out _, out error)) return false;
                if (!seen.Add(id)) continue;

                var operation = ctx.Pool.Get<OpLevelDeleteAudioTrack>();
                operation.Init(id);
                children.Add(operation);
            }

            return true;
        }
    }
}
