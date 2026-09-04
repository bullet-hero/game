using BH.Core.Services;
using BH.SDK.Models.Audio;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // Lifted out of AudioTimelineView when the Beat window's strip grew an audio lane of its own.
    // Two timelines now draw the same waveform for the same track, and the mapping below is the
    // inverse of BuildAudioJob's - a second, hand-copied version of it would be a second thing to
    // keep in step with playback, which is the pairing this project refuses everywhere else
    // (TimelineBeatMath's header makes the same argument about the beat grid).
    //
    // What stays with each view is only how it finds the track: AudioTimelineView goes through its
    // id bindings, the beat strip reads the level's track list directly.

    /// <summary> Paints one audio track's waveform into a timeline clip's content element. </summary>
    public static class AudioWaveformPainter
    {
        /// <summary>
        /// Fills in a clip's waveform, respecting LevelTrack.OffsetTime/Speed and the clip's own
        /// length - the same mapping BuildAudioJob plays back: at frame f (relative to the track's
        /// span start) the track has travelled OffsetTime + f/framerate * |Speed| seconds into the
        /// clip from its own starting edge, which is the clip's start forwards and the clip's END
        /// backwards. That's only valid while the resulting position sits inside [0, clip.length] -
        /// a negative OffsetTime means playback doesn't reach that edge until some frames into the
        /// track (silence before that, nothing drawn), and if the clip runs out before the track's
        /// own span ends, nothing is drawn past that either. A reversed track therefore draws the
        /// same range mirrored; Speed 0 freezes the playhead on one instant, which has no waveform.
        /// Draws nothing (Clear) if the track has no resource, the resource's clip can't be found, or
        /// the clip's samples can't be read (see AudioWaveformCache.TryGetPeaks).
        /// </summary>
        public static void Draw(VisualElement content, LevelTrack track, int framerate,
            RegistryManager registryManager, AudioWaveformCache cache, Color color)
        {
            var waveform = content.Q<AudioWaveformElement>();
            if (waveform == null)
            {
                waveform = new AudioWaveformElement();
                content.Add(waveform);
            }

            if (track == null || !track.AudioResourceId.IsValid() ||
                !registryManager.Audios.TryGetClip(track.AudioResourceId, out var clip) ||
                !cache.TryGetPeaks(clip, out var peaks))
            {
                waveform.ClearWaveform();
                return;
            }

            var trackFrames = (float)track.Span.FrameDuration;
            var speed = track.Speed;
            if (speed == 0f)
            {
                waveform.ClearWaveform();
                return;
            }

            // Inverse of BuildAudioJob's mapping, and it is direction-agnostic: what advances with
            // the track is the distance travelled from its own starting edge of the clip, which
            // grows at |Speed| either way. Only which edge that is differs, and ToClipTime below is
            // where that lands.
            var framesPerClipSecond = framerate / math.abs(speed);
            var frameAtClipStart = -track.OffsetTime * framesPerClipSecond;
            var frameAtClipEnd = (clip.length - track.OffsetTime) * framesPerClipSecond;

            var validStartFrame = math.max(0f, frameAtClipStart);
            var validEndFrame = math.min(trackFrames, frameAtClipEnd);
            if (validStartFrame >= validEndFrame)
            {
                waveform.ClearWaveform();
                return;
            }

            var startFrac = validStartFrame / trackFrames;
            var endFrac = validEndFrame / trackFrames;

            // Descending for a reversed track - the waveform is drawn mirrored, which is what it
            // actually sounds like (AudioWaveformElement orders its buckets for exactly this).
            var startClipTime = ToClipTime(track.OffsetTime + validStartFrame / framerate * math.abs(speed));
            var endClipTime = ToClipTime(track.OffsetTime + validEndFrame / framerate * math.abs(speed));

            float ToClipTime(float travelled) => speed < 0f ? clip.length - travelled : travelled;

            waveform.SetData(peaks, startFrac, endFrac, startClipTime, endClipTime, color);
        }

        /// <summary> Clears whatever a clip's content element was showing, creating the element on
        /// demand exactly as <see cref="Draw"/> does - a caller with no track to draw still has to
        /// leave the pooled element empty rather than showing the previous clip's samples. </summary>
        public static void Clear(VisualElement content)
        {
            var waveform = content.Q<AudioWaveformElement>();
            if (waveform == null)
            {
                waveform = new AudioWaveformElement();
                content.Add(waveform);
            }
            waveform.ClearWaveform();
        }
    }
}
