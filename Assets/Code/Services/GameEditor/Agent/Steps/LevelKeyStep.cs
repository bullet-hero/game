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
    /// <summary> <c>levelkey</c>: sets the value of a level-wide key (camera, game events, player, post
    /// processing) on a global frame. A new frame is added, then given its value. </summary>
    public sealed class LevelKeyStep : AgentStep
    {
        public string Owner;
        public string TrackName;
        public int Frame;
        public JToken Value;
        public EaseType? Ease;

        public override string Verb => "levelkey";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;
            if (!AgentLevelTracks.TryParse(Owner, TrackName, out var track))
            {
                error = $"{Owner} has no track {TrackName}.";
                return false;
            }

            var frame = Clamp(ctx, "frame", Frame, FrameRules.MinFrame, FrameRules.MaxFrame);
            var model = AgentLevelTracks.Get(level, track);
            var existing = model.Find(frame);
            if (existing == null && model.Count >= AgentLevelTracks.MaxKeys(track))
            {
                error = $"{Owner} {TrackName} already has {AgentLevelTracks.MaxKeys(track)} keys.";
                return false;
            }

            try
            {
                var ease = Ease ?? (existing as IKeyframe)?.Ease ?? FrameRules.DefaultEase;
                var key = AgentKeyTracks.BuildFrame(AgentLevelTracks.KeyframeTypeOf(track), Value, frame, ease);

                if (existing == null)
                {
                    var add = (ILevelKeyframeOperation)ctx.Pool.Get(LevelKeyOperationTypes.GetStructural(track));
                    add.InitAdd(frame);
                    children.Add((LevelEditorOperation)add);
                }

                var value = (ILevelKeyframeValueOperation)ctx.Pool.Get(LevelKeyValueOperationTypes.GetValue(track));
                value.Init(frame, key);
                children.Add((LevelEditorOperation)value);
            }
            catch (AgentValueException exception)
            {
                error = exception.Message;
                return false;
            }

            return true;
        }
    }
}
