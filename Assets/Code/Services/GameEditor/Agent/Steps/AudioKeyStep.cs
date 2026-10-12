using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>audiokey</c>: sets a volume or stereo pan key. The frame given is GLOBAL; the file stores it
    /// local to the track's span. A bare number is a plain value, clamped to the track's range. </summary>
    public sealed class AudioKeyStep : AgentStep
    {
        public AgentObjectRef Target;
        public KeyTrack Track;
        public int Frame;
        public JToken Value;
        public EaseType? Ease;

        public override string Verb => "audiokey";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;
            if (!ctx.TryResolveAudio(Target, level, out var id, out var track, out error)) return false;

            var local = track.Span.ToLocalFrame(Frame);
            if (local < FrameRules.MinFrame)
            {
                error = $"frame {Frame} is before {Target} starts (frame {track.Span.StartFrame}).";
                return false;
            }

            local = Clamp(ctx, "frame", local, FrameRules.MinFrame, FrameRules.MaxFrame);
            var list = AgentAudioTracks.GetList(track, Track);
            var existing = Find(list, local);
            if (existing == null && list.Count >= LevelRules.MaxAudioKeys)
            {
                error = $"{Target} already has {LevelRules.MaxAudioKeys} keys on this track.";
                return false;
            }

            // Lockstep: LevelKeyStep's warning; a lone later key holds back to the track's start too.
            if (list.Count == 0 && local > FrameRules.MinFrame)
            {
                var name = Track == KeyTrack.Volume ? "volume" : "stereoPan";
                var start = track.Span.StartFrame;
                ctx.Warn($"audio track {Target} {name} had no keys, so this one at f{Frame} also holds on frames " +
                         $"{start}-{Frame - 1}; key f{start} with the value the start should keep.");
            }

            try
            {
                var value = Plain(ctx);
                var key = AgentKeyTracks.Build(typeof(FloatKey), value, local,
                    Ease ?? existing?.Ease ?? FrameRules.DefaultEase);

                if (existing == null)
                {
                    var add = (IAudioKeyframeOperation)ctx.Pool.Get(AudioKeyOperationTypes.GetStructural(Track));
                    add.InitAdd(id, local);
                    children.Add((LevelEditorOperation)add);
                }

                var set = (IAudioKeyframeValueOperation)ctx.Pool.Get(AudioKeyOperationTypes.GetValue(Track));
                set.Init(id, local, key);
                children.Add((LevelEditorOperation)set);
            }
            catch (AgentValueException exception)
            {
                error = exception.Message;
                return false;
            }

            ctx.Hint(AgentHintKey.LocalKeyframes);
            return true;
        }

        internal static FloatKey Find(List<FloatKey> list, int local)
        {
            foreach (var key in list)
                if (key.Frame == local)
                    return key;

            return null;
        }

        // A number becomes the plain float value, pulled into the track's own range.
        private JToken Plain(AgentStepContext ctx)
        {
            if (Value.Type != JTokenType.Integer && Value.Type != JTokenType.Float) return Value;

            var min = Track == KeyTrack.Volume ? AudioRules.MinVolume : AudioRules.MinStereoPan;
            var max = Track == KeyTrack.Volume ? AudioRules.MaxVolume : AudioRules.MaxStereoPan;
            var number = ClampFloat(ctx, "value", Value.Value<float>(), min, max);
            return new JObject { [AgentValueCodec.KindKey] = "FloatValue", ["value"] = number };
        }
    }
}