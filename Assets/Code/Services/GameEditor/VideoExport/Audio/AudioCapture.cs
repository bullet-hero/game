using System;
using System.Collections.Generic;
using BH.Core.Models;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GamePlayer.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Services.GameEditor.VideoExport.Models;
using BH.Shared.Utils;
using Unity.Collections;

namespace BH.Services.GameEditor.VideoExport.Audio
{
    // THE MAIN-THREAD HALF OF THE OFFLINE MIX: everything that touches Unity happens here, once, at the
    // start of an export - AudioClip.GetData (main thread only) and the game's own FrameMath over the
    // volume and pan keyframes (the same evaluation BuildAudioJob runs, random keys and easing
    // included). What comes out is plain arrays, and OfflineAudioMixer mixes them on the encoder
    // thread at the end.
    //
    // GetData works because an editor session always decodes audio on load (Core's AudioLoadPlanner);
    // a track whose clip is missing or undecodable is SILENT, which is what the game plays for it too.

    /// <summary> Gathers a level's tracks for <see cref="OfflineAudioMixer"/>. </summary>
    public static class AudioCapture
    {
        public const int SampleRate = 48_000;

        /// <summary> Every track that can sound inside the timeline, with envelopes sampled at each
        /// output frame. <paramref name="hasDspEffects"/> tells the window to warn that those are not
        /// in the export. Main thread. </summary>
        public static List<MixTrack> Prepare(Level level, RegistryManager registry, VideoExportTimeline timeline,
            int levelFps, uint seed, out bool hasDspEffects)
        {
            hasDspEffects = false;
            var tracks = new List<MixTrack>();
            if (level?.Audio?.Tracks == null) return tracks;

            foreach (var track in level.Audio.Tracks.Values)
            {
                if (track == null) continue;
                if (track.Effects != null && track.Effects.Active) hasDspEffects = true;

                var start = FrameTime(track.Span.StartFrame, levelFps);
                var end = FrameTime(track.Span.EndFrame, levelFps);
                if (end <= timeline.StartTime || start >= timeline.EndTime) continue;
                if (!registry.Audios.TryGetClip(track.AudioResourceId, out var clip) || clip == null) continue;

                var samples = new float[clip.samples * clip.channels];
                if (samples.Length == 0 || !clip.GetData(samples, 0)) continue;

                tracks.Add(new MixTrack
                {
                    Samples = samples,
                    Channels = clip.channels,
                    Frequency = clip.frequency,
                    StartTime = start,
                    EndTime = end,
                    OffsetTime = track.OffsetTime,
                    Speed = track.Speed,
                    Gain = Envelope(track, track.Effects?.Volumes, timeline, levelFps, seed, RandomTracks.Audio_Volume,
                        AudioRules.VolumeDefault, track.Volume),
                    Pan = Envelope(track, track.Effects?.StereoPans, timeline, levelFps, seed,
                        RandomTracks.Audio_StereoPan, AudioRules.StereoPanDefault, 1f),
                });
            }

            return tracks;
        }

        private static float[] Envelope(LevelTrack track, List<FloatKey> keys, VideoExportTimeline timeline,
            int levelFps, uint seed, int randomTrack, float fallback, float scale)
        {
            var values = new float[timeline.FrameCount + 1];
            if (keys == null || keys.Count == 0)
            {
                for (var i = 0; i < values.Length; i++) values[i] = fallback * scale;
                return values;
            }

            var states = new NativeArray<FloatKeyState>(keys.Count, Allocator.Persistent);
            try
            {
                for (var i = 0; i < keys.Count; i++) states[i] = new FloatKeyState(keys[i], levelFps);

                var slice = new NativeSlice<FloatKeyState>(states);
                var instance = new AudioInstance(track, levelFps);
                var src = RandomSource.ForTrack(seed, track.AudioLayer, track.Span.StartFrame);
                var lastFrame = Math.Max(FrameRules.MinFrame, track.Span.EndFrame - 1);

                for (var k = 0; k < values.Length; k++)
                {
                    var time = (float)timeline.TimeOf(k);
                    var frame = FrameUtils.ToFrame(time, levelFps);
                    frame = Math.Min(Math.Max(frame, track.Span.StartFrame), lastFrame);
                    values[k] = FrameMath.GetGlobalFloat(frame, time, ref instance, ref slice, src, randomTrack,
                        fallback) * scale;
                }
            }
            finally
            {
                states.Dispose();
            }

            return values;
        }

        // FrameUtils.ToTime's formula, in double: a span's END is a boundary, which ToTime asserts is
        // not a frame when it is one past the last.
        private static double FrameTime(int frame, int levelFps) => (double)(frame - FrameRules.MinFrame) / levelFps;
    }
}
