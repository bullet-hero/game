using System;
using System.Collections.Generic;
using BH.SDK.Models.Game;
using BH.SDK.Models.Interfaces;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    // The level-global twin of the SDK's ObjectTracks, and it exists for the same reason: the 25
    // event tracks are 27 separate properties of four unrelated aggregates holding a dozen unrelated
    // keyframe types, so anything working "on the event tracks" generically either writes the
    // 25-branch switch itself or gets it from here.
    //
    // It reads the SDK MODEL, not LevelState - which is what separates it from EventsTimelineView's
    // own CollectFrames, whose 27 branches answer "what frames exist" for drawing and read the
    // native mirror. A copy needs the authored keyframe object itself, and only the model has one.
    //
    // Adding an event track means touching this alongside LevelKeyOperationTypes and
    // LevelKeyValueOperationTypes - the same "one track, several tables" bookkeeping every keyframe
    // family in this folder already carries.
    public static class EventTracks
    {
        /// <summary> One event track, reduced to what a copy or a paste needs from it. </summary>
        public readonly struct EventTrack
        {
            public readonly KeyTrack Track;
            public readonly int Count;

            private readonly Func<int, IFrame> _at;
            private readonly Action<IFrame> _add;

            public EventTrack(KeyTrack track, int count, Func<int, IFrame> at, Action<IFrame> add)
            {
                Track = track;
                Count = count;
                _at = at;
                _add = add;
            }

            public bool IsValid => _at != null;
            public IFrame At(int index) => _at(index);
            public void Add(IFrame keyframe) => _add(keyframe);

            /// <summary> The keyframe sitting on this exact frame, or null. Frames are unique per
            /// track (RuleCollectionUnique), so at most one can match. </summary>
            public IFrame Find(int frame)
            {
                for (var i = 0; i < Count; i++)
                {
                    var keyframe = _at(i);
                    if (keyframe.Frame == frame) return keyframe;
                }
                return null;
            }
        }

        /// <summary> Every event track of the four aggregates, in EventsTimelineView's own lane order. </summary>
        public static IEnumerable<EventTrack> Of(GameEvents game, CameraEvents camera,
            PostProcessingEvents post, PlayerEvents player)
        {
            foreach (var track in AllTracks)
            {
                var wrapped = Get(track, game, camera, post, player);
                if (wrapped.IsValid) yield return wrapped;
            }
        }

        /// <summary> One track by its <see cref="KeyTrack"/>; an invalid track yields <c>IsValid == false</c>. </summary>
        public static EventTrack Get(KeyTrack track, GameEvents game, CameraEvents camera,
            PostProcessingEvents post, PlayerEvents player) => track switch
        {
            KeyTrack.Marker => Wrap(track, game?.Markers),
            KeyTrack.Checkpoint => Wrap(track, game?.Checkpoints),
            KeyTrack.ScreenLimit => Wrap(track, game?.ScreenLimits),
            KeyTrack.Background => Wrap(track, game?.Backgrounds),
            KeyTrack.Theme => Wrap(track, game?.Themes),

            KeyTrack.CameraPosition => Wrap(track, camera?.Positions),
            KeyTrack.CameraRotation => Wrap(track, camera?.Rotations),
            KeyTrack.CameraZoom => Wrap(track, camera?.Zooms),
            KeyTrack.CameraPivot => Wrap(track, camera?.Pivots),
            KeyTrack.CameraShake => Wrap(track, camera?.Shakes),

            KeyTrack.Bloom => Wrap(track, post?.Blooms),
            KeyTrack.Chromatic => Wrap(track, post?.Chromatics),
            KeyTrack.Vignette => Wrap(track, post?.Vignettes),
            KeyTrack.Lens => Wrap(track, post?.Lenses),
            KeyTrack.Grain => Wrap(track, post?.Grains),
            KeyTrack.MotionBlur => Wrap(track, post?.MotionBlurs),
            KeyTrack.ColorCurves => Wrap(track, post?.ColorCurves),
            KeyTrack.LiftGammaGain => Wrap(track, post?.LiftGammaGains),
            KeyTrack.ShadowsMidtonesHighlights => Wrap(track, post?.ShadowsMidtonesHighlights),
            KeyTrack.WhiteBalance => Wrap(track, post?.WhiteBalances),
            KeyTrack.AnalogGlitch => Wrap(track, post?.AnalogGlitches),
            KeyTrack.DigitalGlitch => Wrap(track, post?.DigitalGlitches),

            KeyTrack.PlayerVisible => Wrap(track, player?.Visibilities),
            KeyTrack.PlayerControl => Wrap(track, player?.Controls),
            KeyTrack.PlayerCollision => Wrap(track, player?.Collisions),
            KeyTrack.PlayerSize => Wrap(track, player?.Sizes),
            KeyTrack.PlayerSpeed => Wrap(track, player?.Speeds),

            // Every other KeyTrack belongs to an object or an audio track - not an error, just not
            // ours, so this answers "nothing here" rather than throwing the way
            // LevelKeyOperationTypes does (it is only ever handed a track already known to be one).
            _ => default,
        };

        /// <summary> Every <see cref="KeyTrack"/> this class covers. </summary>
        public static readonly KeyTrack[] AllTracks =
        {
            KeyTrack.Marker, KeyTrack.Checkpoint, KeyTrack.ScreenLimit, KeyTrack.Background, KeyTrack.Theme,

            KeyTrack.CameraPosition, KeyTrack.CameraRotation, KeyTrack.CameraZoom,
            KeyTrack.CameraPivot, KeyTrack.CameraShake,

            KeyTrack.Bloom, KeyTrack.Chromatic, KeyTrack.Vignette, KeyTrack.Lens,
            KeyTrack.Grain, KeyTrack.MotionBlur, KeyTrack.ColorCurves, KeyTrack.LiftGammaGain,
            KeyTrack.ShadowsMidtonesHighlights, KeyTrack.WhiteBalance,
            KeyTrack.AnalogGlitch, KeyTrack.DigitalGlitch,

            KeyTrack.PlayerVisible, KeyTrack.PlayerControl, KeyTrack.PlayerCollision,
            KeyTrack.PlayerSize, KeyTrack.PlayerSpeed,
        };

        private static EventTrack Wrap<TKey>(KeyTrack track, List<TKey> list) where TKey : IFrame
        {
            if (list == null) return default;
            return new EventTrack(track, list.Count,
                index => list[index],
                keyframe => list.Add((TKey)keyframe));
        }
    }
}
