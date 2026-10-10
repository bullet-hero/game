using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary>
    /// Creates a blank LevelTrack (AudioResourceId.Null). Not a CreateObjectOperation: a LevelTrack has no
    /// ObjectId or parent, and Redo/Undo add/remove by key in Level.Audio.Tracks.
    /// </summary>
    public class OpLevelCreateAudioTrack : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_create_audio_track";

        public const float SecondsExists = 1f;

        private int _startFrame;
        private int _requestedLayer;

        private OperationValueCached<LevelTrack> _trackCache;

        /// <summary> The track's id, minted by the first Redo; null before it. </summary>
        public AudioId CreatedAudioId => _trackCache.Initialized ? _trackCache.Get().AudioId : AudioId.Null;

        /// <summary> The layer is a REQUEST, not the final value - see
        /// <see cref="FindFreeAudioLayer"/>, same as CreateObjectOperation's own layer parameter. </summary>
        public void Init(int startFrame, int layer)
        {
            _startFrame = startFrame;
            _requestedLayer = layer;
        }
        public override void Reset()
        {
            _startFrame = FrameRules.NoFrame;
            _requestedLayer = AudioRules.MinAudioLayer;
            _trackCache.Reset();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var framerate = level.Settings.Fps;

            LevelTrack track;
            if (_trackCache.Initialized)
            {
                track = _trackCache.Get();
            }
            else
            {
                // SecondsExists is a DURATION, so it becomes one directly - see
                // CreateObjectOperation for why the old clamp against the level's own length is
                // gone.
                var frameDuration = FrameUtils.ToFrameCount(SecondsExists, framerate);
                var audioId = level.Settings.GetNextAudioId();
                var span = new FrameSpan(_startFrame, frameDuration);
                var layer = FindFreeAudioLayer(level.Audio, span, _requestedLayer);

                track = new LevelTrack(audioId, AudioResourceId.Null, span,
                    AudioRules.OffsetTimeDefault, AudioRules.SpeedDefault, AudioRules.VolumeDefault,
                    layer, string.Empty, new LevelTrackEffects());
            }

            _trackCache.Set(track);
            level.Audio.Tracks.Add(track.AudioId, track);
            StateBuilder.AddAudioTrack(track, ref levelState, framerate);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var track = _trackCache.Get();
            level.Audio.Tracks.Remove(track.AudioId);
            StateBuilder.RemoveAudioTrack(track.AudioId, ref levelState);
        }

        // Audio half of CreateObjectOperation.FindFirstFreeLayer. AudioLayer is a hard [0, 15], so the search
        // wraps and, with all lanes taken, settles on the least overlap
        // (Docs/Architecture/LEVEL_OPERATIONS.md).

        /// <summary> The lane a new track spanning <paramref name="span"/> should take: the first
        /// completely empty one at or after <paramref name="requestedLayer"/> (wrapping), or - when
        /// every lane is occupied - the one its span collides with least. Always in
        /// [<see cref="AudioRules.MinAudioLayer"/>, <see cref="AudioRules.MaxAudioLayer"/>]. </summary>
        public static int FindFreeAudioLayer(AudioLevel audio, FrameSpan span, int requestedLayer)
        {
            const int laneCount = AudioRules.MaxAudioLayer - AudioRules.MinAudioLayer + 1;

            var start = requestedLayer < AudioRules.MinAudioLayer ? AudioRules.MinAudioLayer
                : requestedLayer > AudioRules.MaxAudioLayer ? AudioRules.MaxAudioLayer
                : requestedLayer;

            var trackCounts = new int[laneCount];
            var overlapFrames = new int[laneCount];

            if (audio?.Tracks != null)
            {
                foreach (var track in audio.Tracks.Values)
                {
                    if (track == null) continue;

                    // A hand-edited or foreign file can carry a lane outside the legal range;
                    // it is not this operation's job to repair one, only to not be confused by it.
                    var index = track.AudioLayer - AudioRules.MinAudioLayer;
                    if (index < 0 || index >= laneCount) continue;

                    trackCounts[index]++;
                    overlapFrames[index] += GetOverlapFrames(span, track.Span);
                }
            }

            for (var offset = 0; offset < laneCount; offset++)
            {
                var index = (start - AudioRules.MinAudioLayer + offset) % laneCount;
                if (trackCounts[index] == 0) return AudioRules.MinAudioLayer + index;
            }

            var bestIndex = start - AudioRules.MinAudioLayer;
            var bestOverlap = int.MaxValue;
            var bestTracks = int.MaxValue;
            for (var offset = 0; offset < laneCount; offset++)
            {
                var index = (start - AudioRules.MinAudioLayer + offset) % laneCount;
                if (overlapFrames[index] > bestOverlap) continue;
                if (overlapFrames[index] == bestOverlap && trackCounts[index] >= bestTracks) continue;

                bestIndex = index;
                bestOverlap = overlapFrames[index];
                bestTracks = trackCounts[index];
            }
            return AudioRules.MinAudioLayer + bestIndex;
        }

        /// <summary> How many frames two half-open spans share, 0 when they don't touch. </summary>
        private static int GetOverlapFrames(FrameSpan a, FrameSpan b)
        {
            var from = a.StartFrame > b.StartFrame ? a.StartFrame : b.StartFrame;
            var to = a.EndFrame < b.EndFrame ? a.EndFrame : b.EndFrame;
            return to > from ? to - from : 0;
        }
    }
}
