using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Audio;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>audioset</c>: the fields of an audio track that were given; the rest stay. A span number is
    /// a global frame count like every other time. </summary>
    public sealed class AudioSetStep : AgentStep
    {
        public AgentObjectRef Target;
        public string Name;
        public int? Start;
        public int? Duration;
        public int? Layer;
        public int? Resource;

        /// <summary> The resource by name instead: the file a level audio came from, or a game preset's name.
        /// </summary>
        public string ResourceName;
        public float? Offset;
        public float? Speed;
        public float? Volume;

        /// <summary> Fit the span to the clip once the resource is set: a new track with no duration. </summary>
        public bool FitToClip;

        public override string Verb => "audioset";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;
            if (!ctx.TryResolveAudio(Target, level, out var id, out var track, out error)) return false;

            if (Name != null)
            {
                var name = ctx.Pool.Get<OpLevelAudioTrackName>();
                name.Init(id, ClampText(ctx, "name", Name, ValueRules.MaxEditorName));
                children.Add(name);
            }

            if (Start.HasValue || Duration.HasValue)
            {
                var start = Start.HasValue
                    ? Clamp(ctx, "start", Start.Value, FrameRules.MinFrame, FrameRules.MaxFrame)
                    : track.Span.StartFrame;
                var duration = Duration.HasValue
                    ? Clamp(ctx, "duration", Duration.Value, FrameRules.MinFrameDuration,
                        FrameRules.MaxFrameDuration)
                    : track.Span.FrameDuration;

                var span = ctx.Pool.Get<OpLevelAudioTrackSpan>();
                span.Init(id, new FrameSpan(start, duration));
                children.Add(span);
            }

            if (Layer.HasValue)
            {
                var layer = ctx.Pool.Get<OpLevelAudioTrackLayer>();
                layer.Init(id, Clamp(ctx, "layer", Layer.Value, AudioRules.MinAudioLayer, AudioRules.MaxAudioLayer));
                children.Add(layer);
            }

            if (ResourceName != null)
            {
                if (!TryFindAudio(ctx, level, ResourceName, out var found, out error)) return false;
                Resource = found.value;
            }

            if (Resource.HasValue)
            {
                var resource = new AudioResourceId(Resource.Value);
                if (Resource.Value < 0 && !level.Resources.Audios.ContainsKey(resource))
                {
                    error = $"audio resource {Resource.Value} is not in the level; resources_list audios prints them.";
                    return false;
                }

                var operation = ctx.Pool.Get<OpLevelAudioTrackResourceId>();
                operation.Init(id, resource);
                children.Add(operation);
            }

            if (Offset.HasValue)
            {
                var offset = ctx.Pool.Get<OpLevelAudioTrackOffsetTime>();
                var seconds = ClampFloat(ctx, "offset", Offset.Value, AudioRules.MinOffsetTime,
                    AudioRules.MaxOffsetTime);
                offset.Init(id, seconds);
                children.Add(offset);
                if (seconds < 0f)
                    ctx.Warn($"{Target}: offset {seconds.ToString("0.###", CultureInfo.InvariantCulture)} s starts the " +
                             $"clip {(-seconds).ToString("0.###", CultureInfo.InvariantCulture)} s after the " +
                             "track does; the track is silent until then.");
            }

            if (Speed.HasValue)
            {
                var speed = ctx.Pool.Get<OpLevelAudioTrackSpeed>();
                var rate = ClampFloat(ctx, "speed", Speed.Value, AudioRules.MinSpeed, AudioRules.MaxSpeed);
                speed.Init(id, rate);
                children.Add(speed);
                if (rate == 0f)
                    ctx.Warn($"{Target}: speed 0 freezes the track: it plays nothing, and music_* cannot map its " +
                             "frames to the clip.");
                else if (rate < 0f)
                    ctx.Warn($"{Target}: a negative speed plays the clip backwards; music_* cannot follow a " +
                             "reversed track.");
            }

            if (Volume.HasValue)
            {
                var volume = ctx.Pool.Get<OpLevelAudioTrackVolume>();
                volume.Init(id, ClampFloat(ctx, "volume", Volume.Value, AudioRules.MinVolume, AudioRules.MaxVolume));
                children.Add(volume);
            }

            if (FitToClip && Resource.HasValue && (Speed ?? track.Speed) != 0f)
            {
                var length = ctx.ClipLength?.Invoke(new AudioResourceId(Resource.Value));
                if (length is > 0f)
                {
                    var fit = ctx.Pool.Get<OpLevelAudioTrackSpanFit>();
                    fit.Init(id, length.Value);
                    children.Add(fit);
                    WarnCutByLevelEnd(ctx, level, track, length.Value);
                }
                else
                    ctx.Warn($"{Target}: the clip of audio resource {Resource.Value} is not loaded, so the track " +
                             "keeps its default length; give duration.");
            }

            return true;
        }

        // The fit stops at the level's end, so a clip longer than what is left plays only up to there.
        private void WarnCutByLevelEnd(AgentStepContext ctx, Level level, LevelTrack track, float clipLength)
        {
            var fps = level.Settings.Fps;
            var start = Start ?? track.Span.StartFrame;
            var speed = System.Math.Abs(Speed ?? track.Speed);
            var clipFrames = (int)System.Math.Ceiling((clipLength - (Offset ?? track.OffsetTime)) / speed * fps);
            var available = FrameRules.EndBoundaryOf(level.Settings.FrameDuration) - start;
            if (clipFrames <= available) return;

            ctx.Warn($"{Target}: the clip runs to f{start + clipFrames - 1}, past the level's last frame " +
                     $"f{level.Settings.FrameDuration}, so the track was cut to end with the level; setting " +
                     "duration lengthens the level.");
        }

        /// <summary> A level audio by the file it came from, or a game preset by name. </summary>
        public static bool TryFindAudio(AgentStepContext ctx, Level level, string text, out AudioResourceId id,
            out string error)
        {
            error = null;
            var named = level.Resources.Audios
                .Where(p => string.Equals(ShapeStep.FileName(p.Value), text, StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Key)
                .Concat(ctx.GameAudios.Where(p => AgentStepContext.IsPresetNamed(p.Value, text))
                    .Select(p => p.Key))
                .ToList();
            id = named.Count == 1 ? named[0] : AudioResourceId.Null;
            if (named.Count == 1) return true;

            error = named.Count > 1
                ? $"{named.Count} audio resources are named \"{text}\"; give the id."
                : $"no audio resource is named \"{text}\"; resources_list audios prints them.";
            return false;
        }
    }
}
