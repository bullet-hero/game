using BH.Core.Services;
using BH.SDK.Models.Audio;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // Shared with the Beat window's strip: the mapping is the inverse of BuildAudioJob's, and a hand-copied
    // second version would be a second thing to keep in step with playback. Each view only finds its own
    // track.

    /// <summary> Paints one audio track's waveform into a timeline clip's content element. </summary>
    public static class AudioWaveformPainter
    {
        /// <summary> Fills in a clip's waveform with BuildAudioJob's mapping: at frame f the track is
        /// OffsetTime + f/framerate*|Speed| seconds in from its starting edge (the clip's start forwards,
        /// its END backwards), drawn only inside [0, clip.length]. Speed 0 and unreadable clips draw nothing
        /// (Clear). </summary>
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

            // Inverse of BuildAudioJob's mapping, direction-agnostic: the distance from the track's own
            // starting edge grows at |Speed| either way, and ToClipTime below picks which edge.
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
