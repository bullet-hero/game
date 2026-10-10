using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>key</c>: sets the value of a keyframe on a GLOBAL frame. The file stores the frame local
    /// to the object's span, so it is converted here. A new frame is added, then given its value. </summary>
    public sealed class KeyStep : AgentStep
    {
        public AgentObjectRef Target;
        public KeyTrack Track;
        public int Frame;
        public JToken Value;
        public EaseType? Ease;

        public override string Verb => "key";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out var obj, out error)) return false;

            error = AgentKeyTracks.WhyNotOn(Track, obj);
            if (error != null) return false;

            var local = AgentStepContext.ToLocalFrame(obj, Frame);
            if (local < FrameRules.MinFrame)
            {
                error = $"frame {Frame} is before {Target} starts (frame {obj.Span.StartFrame}).";
                return false;
            }

            local = Clamp(ctx, "frame", local, FrameRules.MinFrame, FrameRules.MaxFrame);

            var list = AgentKeyTracks.GetList(Track, obj);
            var existing = AgentKeyTracks.Find(list, local);
            if (existing == null && list.Count >= LevelRules.MaxObjectKeys)
            {
                error = $"{Target} already has {LevelRules.MaxObjectKeys} keys on this track.";
                return false;
            }

            IKeyframeValueOperation valueOperation;
            try
            {
                var key = AgentKeyTracks.Build(AgentKeyTracks.KeyframeTypeOf(Track, obj), Value, local,
                    Ease ?? existing?.Ease ?? FrameRules.DefaultEase);

                if (existing == null)
                {
                    var add = (IKeyframeOperation)ctx.Pool.Get(KeyOperationTypes.GetStructural(Track, obj));
                    add.InitAdd(id, local);
                    children.Add((LevelEditorOperation)add);
                }

                valueOperation = (IKeyframeValueOperation)ctx.Pool.Get(KeyOperationTypes.GetValue(Track, obj));
                valueOperation.Init(id, local, key);
                children.Add((LevelEditorOperation)valueOperation);
            }
            catch (AgentValueException exception)
            {
                error = exception.Message;
                return false;
            }

            ctx.Touch(id);
            ctx.Hint(AgentHintKey.LocalKeyframes);
            return true;
        }
    }
}
