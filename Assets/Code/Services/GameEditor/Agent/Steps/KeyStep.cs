using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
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

        /// <summary> The space <see cref="Value"/> is given in; world exists for position only. </summary>
        public AgentSpace Space;

        /// <summary> Answers a world-space position; set by the runner, null in a test that needs none.
        /// </summary>
        public IAgentWorldSpace WorldSpace;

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

            IKeyframe key;
            try
            {
                key = AgentKeyTracks.Build(AgentKeyTracks.KeyframeTypeOf(Track, obj), Value, local,
                    Ease ?? existing?.Ease ?? FrameRules.DefaultEase);
            }
            catch (AgentValueException exception)
            {
                var form = Read.AgentKeyForms.OfObjectTrack(Track, obj);
                error = form == null
                    ? exception.Message
                    : $"{exception.Message} A {AgentKeyTracks.NameOf(Track)} value reads like " +
                      $"{form.ToString(Newtonsoft.Json.Formatting.None)} (keys_get shows the forms).";
                return false;
            }

            if (Track == KeyTrack.Rotation) WarnDegreesAsRadians(ctx, $"{Target} rotation", Frame, Value);
            if (ReadsTheme(Value) && AgentLevelTracks.Get(level, KeyTrack.Theme).Count == 0)
                ctx.Hint(AgentHintKey.ThemeUnset);

            if (Space == AgentSpace.World
                && !AgentWorldSpace.TryApply(WorldSpace, ctx.Scope is Prefab, obj, Frame, key, ref state, out error))
                return false;

            if (existing == null)
            {
                var add = (IKeyframeOperation)ctx.Pool.Get(KeyOperationTypes.GetStructural(Track, obj));
                add.InitAdd(id, local);
                children.Add((LevelEditorOperation)add);
            }

            var valueOperation = (IKeyframeValueOperation)ctx.Pool.Get(KeyOperationTypes.GetValue(Track, obj));
            valueOperation.Init(id, local, key);
            children.Add((LevelEditorOperation)valueOperation);

            ctx.Touch(id);
            ctx.Hint(AgentHintKey.LocalKeyframes);
            return true;
        }

        private static bool ReadsTheme(JToken value)
            => value is JContainer container && container.DescendantsAndSelf().OfType<JProperty>()
                .Any(property => property.Name == AgentValueCodec.ThemeKey);
    }
}