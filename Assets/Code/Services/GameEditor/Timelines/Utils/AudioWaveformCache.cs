using System.Collections.Generic;
using BH.Shared.Logging;
using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Downsampled min/max peaks for one AudioClip, every channel folded into ONE band (per-bucket
    /// min/max across all channels; a downmix could cancel out-of-phase content). Each bucket covers
    /// SamplesPerBucket samples. </summary>
    public sealed class AudioWaveformPeaks
    {
        public readonly int Frequency;
        public readonly int SamplesPerBucket;
        public readonly int BucketCount;
        public readonly float[] Min;
        public readonly float[] Max;

        public AudioWaveformPeaks(int frequency, int samplesPerBucket, int bucketCount, float[] min, float[] max)
        {
            Frequency = frequency;
            SamplesPerBucket = samplesPerBucket;
            BucketCount = bucketCount;
            Min = min;
            Max = max;
        }
    }

    /// <summary> Lazily builds and caches AudioWaveformPeaks per AudioClip, failures too, so a broken clip
    /// is not retried every Draw. Owned by AudioTimelineView and cleared on every level load, so unloaded
    /// clips are not kept alive by its keys. </summary>
    public sealed class AudioWaveformCache
    {
        // ~5ms of audio per bucket at 48kHz - fine-grained enough that even a fully zoomed-in
        // clip still shows real shape, coarse enough that a multi-minute track's peak arrays stay
        // small (a 3-minute 48kHz track is ~34k buckets, i.e. a few hundred KB total).
        private const int SamplesPerBucket = 256;

        private readonly Dictionary<AudioClip, AudioWaveformPeaks> _peaks = new();
        private readonly HashSet<AudioClip> _failed = new();

        public void Clear()
        {
            _peaks.Clear();
            _failed.Clear();
        }

        public bool TryGetPeaks(AudioClip clip, out AudioWaveformPeaks peaks)
        {
            if (_peaks.TryGetValue(clip, out peaks)) return true;
            if (_failed.Contains(clip)) return false;

            peaks = BuildPeaks(clip);
            if (peaks == null)
            {
                _failed.Add(clip);
                return false;
            }

            _peaks[clip] = peaks;
            return true;
        }

        // One GetData call (transient buffer the size of the clip; once per clip, cached). Null on no data
        // or failure, in practice a clip held COMPRESSED (AudioLoadPlanner). Do NOT diagnose by loadType
        // alone: it reports an importer default for a clip Unity did not import (BUILTIN_LEVELS_HISTORY.md).
        private static AudioWaveformPeaks BuildPeaks(AudioClip clip)
        {
            var channels = clip.channels;
            var totalSamples = clip.samples;
            if (channels <= 0 || totalSamples <= 0)
            {
                LogUnreadable(clip, channels, totalSamples, "it carries no samples");
                return null;
            }

            var raw = new float[totalSamples * channels];
            if (!clip.GetData(raw, 0))
            {
                LogUnreadable(clip, channels, totalSamples, "GetData refused - the samples are not resident");
                return null;
            }

            var bucketCount = Mathf.Max((totalSamples + SamplesPerBucket - 1) / SamplesPerBucket, 1);
            var min = new float[bucketCount];
            var max = new float[bucketCount];

            for (var s = 0; s < totalSamples; s++)
            {
                var bucket = s / SamplesPerBucket;
                var baseIndex = s * channels;
                for (var c = 0; c < channels; c++)
                {
                    var value = raw[baseIndex + c];
                    if (value < min[bucket]) min[bucket] = value;
                    if (value > max[bucket]) max[bucket] = value;
                }
            }

            return new AudioWaveformPeaks(clip.frequency, SamplesPerBucket, bucketCount, min, max);
        }

        /// <summary> Says once per clip why it has no waveform - the caller remembers the failure,
        /// so this cannot repeat per repaint. </summary>
        private static void LogUnreadable(AudioClip clip, int channels, int totalSamples, string reason)
        {
            BHLogger.LogWarning<AudioWaveformCache>(
                $"No waveform for '{clip.name}': {reason} " +
                $"(channels {channels}, samples {totalSamples}, loadState {clip.loadState}, " +
                $"loadType {clip.loadType} - which lies for a clip Unity did not import)");
        }
    }
}
