using System.Collections.Generic;
using BH.Shared.Logging;
using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// Downsampled min/max amplitude "peaks" for one AudioClip, with every channel folded into a
    /// single waveform - each bucket's Min/Max is the overall min/max across ALL of the clip's
    /// channels for that span (not just channel 0, and not an averaged/summed downmix, which could
    /// cancel out of-phase content). AudioWaveformElement draws this as one bipolar band using both
    /// sides of its rect: top for positive peaks, bottom for negative. Each bucket covers
    /// SamplesPerBucket consecutive samples.
    /// </summary>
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

    /// <summary>
    /// Lazily builds and caches AudioWaveformPeaks per AudioClip, so every LevelTrack referencing
    /// the same AudioResourceId (clip) reuses one computation instead of re-reading samples every
    /// repaint. Clips this failed to read from (see BuildPeaks) are remembered too, so a broken
    /// clip isn't retried on every Draw. Owned by AudioTimelineView - Clear() on every level load,
    /// since a closed level's AudioClips get unregistered/unloaded and shouldn't be kept alive by
    /// this cache's dictionary keys.
    /// </summary>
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

        // Reads the clip's full sample data in one GetData call - simplest correct implementation
        // (no chunk-boundary bookkeeping) at the cost of a transient buffer as large as the clip's
        // raw sample data; acceptable since this runs once per clip (cached after) in an editor-only
        // tool, not per frame. Every channel is folded into the same Min/Max (see AudioWaveformPeaks
        // doc comment). Returns null if the clip has no channel/sample data, or GetData fails.
        //
        // THE ONE WAY THIS FAILS IN PRACTICE IS A CLIP HELD COMPRESSED. GetData answers nothing for
        // a clip whose samples are not resident, and a level's music is loaded under whatever
        // Core's AudioLoadPlanner resolved - so an editor session that somehow came up on
        // AudioLoadMode.CompressedInMemory has no waveform anywhere and no way to find out why. It
        // used to return null in silence and be remembered as failed, which is how that went
        // unnoticed for a month.
        //
        // DO NOT DIAGNOSE THIS BY loadType. For a clip Unity did not import, the property reports an
        // importer default rather than what the clip actually holds - measured, both ways round, in
        // Docs/Issues/BUILTIN_LEVELS_HISTORY.md. It is logged beside loadState because the pair is
        // still worth having in a bug report, not because either can be trusted alone.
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
