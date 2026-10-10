using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>levelunkey</c>: removes the level-wide key on a global frame; there must be one. </summary>
    public sealed class LevelUnkeyStep : AgentStep
    {
        public string Owner;
        public string TrackName;
        public int Frame;

        public override string Verb => "levelunkey";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;
            if (!AgentLevelTracks.TryParse(Owner, TrackName, out var track))
            {
                error = $"{Owner} has no track {TrackName}.";
                return false;
            }

            if (AgentLevelTracks.Get(level, track).Find(Frame) == null)
            {
                error = $"{Owner} {TrackName} has no key on frame {Frame}.";
                return false;
            }

            var remove = (ILevelKeyframeOperation)ctx.Pool.Get(LevelKeyOperationTypes.GetStructural(track));
            remove.InitRemove(Frame);
            children.Add((LevelEditorOperation)remove);
            return true;
        }
    }
}
