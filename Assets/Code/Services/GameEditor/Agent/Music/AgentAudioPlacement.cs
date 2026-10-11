using System;
using System.Collections.Generic;
using System.Globalization;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Music
{
    // Speed keyframes are not followed: the track's own Speed is the whole mapping, as at its first frame.

    /// <summary> Where an analysed clip sits on the level's timeline: clip seconds to level frames and back,
    /// through the track that plays it (its start, its <c>OffsetTime</c>, its speed). </summary>
    public sealed class AgentAudioPlacement
    {
        /// <summary> The frame the clip's <see cref="OffsetSeconds"/> plays at. </summary>
        public int StartFrame { get; }

        /// <summary> The clip second heard at <see cref="StartFrame"/>. </summary>
        public double OffsetSeconds { get; }

        /// <summary> Clip seconds per level second, positive. </summary>
        public double Speed { get; }

        /// <summary> The level's framerate. </summary>
        public int Framerate { get; }

        /// <summary> The frame after the track's last one; null for a clip no track plays. </summary>
        public int? EndFrame { get; }

        /// <summary> One sentence saying where the mapping came from. </summary>
        public string Description { get; }

        public AgentAudioPlacement(int startFrame, double offsetSeconds, double speed, int framerate,
            int? endFrame, string description)
        {
            if (!(speed > 0)) throw new ArgumentOutOfRangeException(nameof(speed), speed, "Must be positive.");
            if (framerate <= 0) throw new ArgumentOutOfRangeException(nameof(framerate), framerate, "Must be positive.");

            StartFrame = startFrame;
            OffsetSeconds = offsetSeconds;
            Speed = speed;
            Framerate = framerate;
            EndFrame = endFrame;
            Description = description;
        }

        /// <summary> The earliest track playing <paramref name="resource"/> (ties: lowest audio id), or the
        /// clip from the level's first frame when none does. Null with <paramref name="error"/> when that
        /// track plays reversed or frozen, which has no forward mapping. </summary>
        public static AgentAudioPlacement Of(Level level, AudioResourceId resource, out string error)
        {
            error = null;
            var framerate = level.Settings.Fps;
            var track = FirstTrack(level, resource);
            if (track == null)
                return new AgentAudioPlacement(FrameRules.MinFrame, 0, 1, framerate, null,
                    $"no track plays resource {resource.value}; the clip is read as starting at frame " +
                    $"{FrameRules.MinFrame}");

            if (!(track.Speed > 0f))
            {
                error = $"audio#{track.AudioId.value} plays resource {resource.value} at speed {Number(track.Speed)}; " +
                        "only a track playing forward maps the clip onto frames.";
                return null;
            }

            return new AgentAudioPlacement(track.Span.StartFrame, track.OffsetTime, track.Speed, framerate,
                track.Span.EndFrame,
                $"audio#{track.AudioId.value} \"{track.Name}\" starts at f{track.Span.StartFrame}, " +
                $"clip offset {Number(track.OffsetTime)} s, speed {Number(track.Speed)}");
        }

        /// <summary> The resource of the earliest track that has one (ties: lowest audio id), or
        /// <see cref="AudioResourceId.Null"/>. </summary>
        public static AudioResourceId MainResource(Level level)
        {
            LevelTrack best = null;
            foreach (var track in Tracks(level))
                if (track.AudioResourceId.value != AudioResourceId.NullValue && IsBefore(track, best))
                    best = track;

            return best?.AudioResourceId ?? AudioResourceId.Null;
        }

        /// <summary> The frame whose time range holds clip second <paramref name="clipSeconds"/>. </summary>
        public int FrameOf(double clipSeconds)
        {
            var levelSeconds = (StartFrame - FrameRules.MinFrame) / (double)Framerate
                               + (clipSeconds - OffsetSeconds) / Speed;
            return (int)Math.Floor(levelSeconds * Framerate + FrameRules.DeltaFramerate) + FrameRules.MinFrame;
        }

        /// <summary> Clip second <paramref name="clipSeconds"/> as a fractional frame that rounds (half away
        /// from zero, as <c>BeatMath</c> does) to <see cref="FrameOf"/>. </summary>
        public double FramePosition(double clipSeconds)
            => StartFrame + (clipSeconds - OffsetSeconds) / Speed * Framerate - 0.5 + PositionNudge;

        // Keeps a time on a frame boundary off the exact half, which BeatMath rounds away from zero.
        private const double PositionNudge = 1e-6;

        /// <summary> The clip second heard at the start of <paramref name="frame"/>. </summary>
        public double ClipSecondsOf(int frame) => OffsetSeconds + (frame - StartFrame) / (double)Framerate * Speed;

        /// <summary> A clip tempo as the level hears it. </summary>
        public double LevelBpm(double clipBpm) => clipBpm * Speed;

        private static LevelTrack FirstTrack(Level level, AudioResourceId resource)
        {
            LevelTrack best = null;
            foreach (var track in Tracks(level))
                if (track.AudioResourceId.value == resource.value && IsBefore(track, best))
                    best = track;

            return best;
        }

        private static IEnumerable<LevelTrack> Tracks(Level level)
        {
            var tracks = level.Audio?.Tracks;
            if (tracks == null) yield break;
            foreach (var track in tracks.Values)
                if (track != null)
                    yield return track;
        }

        private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        private static bool IsBefore(LevelTrack track, LevelTrack best)
            => best == null || track.Span.StartFrame < best.Span.StartFrame
                            || (track.Span.StartFrame == best.Span.StartFrame && track.AudioId.value < best.AudioId.value);
    }
}
