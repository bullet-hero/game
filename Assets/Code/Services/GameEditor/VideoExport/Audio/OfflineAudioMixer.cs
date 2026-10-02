using System;
using System.Collections.Generic;

namespace BH.Services.GameEditor.VideoExport.Audio
{
    // BRANCH 6B OF THE PLAN: the level's audio is RE-MIXED here rather than recorded from the engine.
    // An AudioSource does not follow Time.captureDeltaTime, so what the engine plays during an offline
    // render is not the level's sound at the level's time; and the alternative, AudioRenderer, needed
    // a spike in an IL2CPP player that the author chose not to wait for. This reproduces
    // GamePlayer's BuildAudioJob + AudioProvider per output sample:
    //
    //   travelled = OffsetTime + clamp(t - Start, 0, End - Start) * |Speed|      (BuildAudioJob)
    //   clipTime  = Speed < 0 ? clipLength - travelled : travelled               (AudioProvider.ToClipTime)
    //   silent outside [Start, End), outside [0, clipLength), and at Speed 0     (IsValidLocalTime, pitch 0)
    //   gain      = Volumes keyframes x Volume                                    (job; GameVolume is 1 here)
    //
    // The keyframed volume and pan are evaluated by the caller with the game's own FrameMath, once per
    // ENVELOPE STEP (an output video frame), and interpolated linearly between steps here - the game
    // applies them once per rendered frame too, so this is no coarser than what a player hears.
    //
    // NOT REPRODUCED, and said so in the export window: DSP effects (LevelTrackEffects slots behind
    // Effects.Active), which run in an AudioMixer pure C# cannot reach.
    //
    // THE PAN LAW IS AN APPROXIMATION, unverified against Unity: AudioSource.panStereo is applied as
    // a linear BALANCE on a stereo clip (the opposite channel fades to zero at full pan) and as
    // constant-power panning on a mono clip. Unity's documentation does not state its law; if a
    // stereo export sounds wider or narrower than the game, this is the line to measure.

    /// <summary> One level track as the mixer needs it: decoded samples plus the track's timing and
    /// its per-step gain and pan envelopes. </summary>
    public sealed class MixTrack
    {
        /// <summary> Interleaved samples, <see cref="Channels"/> per frame. </summary>
        public float[] Samples;

        public int Channels;
        public int Frequency;

        /// <summary> Level time the track's span starts and ends (half-open), seconds. </summary>
        public double StartTime;

        public double EndTime;

        /// <summary> Clip seconds skipped at the start; not scaled by speed. </summary>
        public double OffsetTime;

        public float Speed;

        /// <summary> Gain at envelope step i (volume keyframes x Volume). </summary>
        public float[] Gain;

        /// <summary> Stereo pan at envelope step i, -1..1. </summary>
        public float[] Pan;

        public double ClipLength => Frequency > 0 && Channels > 0 ? (double)Samples.Length / Channels / Frequency : 0d;
    }

    /// <summary> Mixes <see cref="MixTrack"/>s into interleaved stereo float samples. Pure C#. </summary>
    public static class OfflineAudioMixer
    {
        public const int OutputChannels = 2;

        /// <summary> Renders level time [<paramref name="t0"/>, <paramref name="t1"/>) at
        /// <paramref name="sampleRate"/> into <paramref name="sink"/>, in blocks of interleaved stereo.
        /// The envelopes start at <paramref name="t0"/> and advance one step per
        /// 1/<paramref name="envelopeRate"/> seconds. </summary>
        public static void Render(IReadOnlyList<MixTrack> tracks, double t0, double t1, int sampleRate,
            double envelopeRate, Action<float[], int> sink, Func<bool> cancelled = null)
        {
            const int block = 4096;
            var buffer = new float[block * OutputChannels];
            var total = (long)Math.Round((t1 - t0) * sampleRate);

            for (long start = 0; start < total; start += block)
            {
                if (cancelled != null && cancelled()) return;

                var count = (int)Math.Min(block, total - start);
                Array.Clear(buffer, 0, count * OutputChannels);

                foreach (var track in tracks) MixInto(track, buffer, start, count, t0, sampleRate, envelopeRate);

                sink(buffer, count * OutputChannels);
            }
        }

        private static void MixInto(MixTrack track, float[] buffer, long firstSample, int count, double t0,
            int sampleRate, double envelopeRate)
        {
            if (track.Samples == null || track.Samples.Length == 0 || track.Speed == 0f || track.Frequency <= 0) return;

            var clipLength = track.ClipLength;
            var spanLength = track.EndTime - track.StartTime;
            var speed = Math.Abs(track.Speed);
            var reverse = track.Speed < 0f;
            var frames = track.Samples.Length / track.Channels;

            for (var i = 0; i < count; i++)
            {
                var t = t0 + (double)(firstSample + i) / sampleRate;
                if (t < track.StartTime || t >= track.EndTime) continue;

                var local = Math.Min(Math.Max(t - track.StartTime, 0d), spanLength);
                var travelled = track.OffsetTime + local * speed;
                var clipTime = reverse ? clipLength - travelled : travelled;
                if (clipTime < 0d || clipTime >= clipLength) continue;

                var envelope = (t - t0) * envelopeRate;
                var gain = Envelope(track.Gain, envelope, 1f);
                if (gain == 0f) continue;
                var pan = Math.Max(-1f, Math.Min(1f, Envelope(track.Pan, envelope, 0f)));

                var position = clipTime * track.Frequency;
                var index = (int)position;
                var frac = (float)(position - index);
                var next = Math.Min(index + 1, frames - 1);

                float left, right;
                if (track.Channels == 1)
                {
                    var mono = Lerp(track.Samples[index], track.Samples[next], frac) * gain;
                    var angle = (pan + 1f) * (float)Math.PI * 0.25f;
                    left = mono * (float)Math.Cos(angle);
                    right = mono * (float)Math.Sin(angle);
                }
                else
                {
                    var c = track.Channels;
                    left = Lerp(track.Samples[index * c], track.Samples[next * c], frac) * gain;
                    right = Lerp(track.Samples[index * c + 1], track.Samples[next * c + 1], frac) * gain;
                    if (pan > 0f) left *= 1f - pan;
                    else if (pan < 0f) right *= 1f + pan;
                }

                buffer[i * OutputChannels] += left;
                buffer[i * OutputChannels + 1] += right;
            }
        }

        /// <summary> The envelope at a fractional step, linear between steps, held past either end. </summary>
        public static float Envelope(float[] values, double step, float fallback)
        {
            if (values == null || values.Length == 0) return fallback;
            if (step <= 0d) return values[0];

            var last = values.Length - 1;
            if (step >= last) return values[last];

            var index = (int)step;
            return Lerp(values[index], values[index + 1], (float)(step - index));
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
