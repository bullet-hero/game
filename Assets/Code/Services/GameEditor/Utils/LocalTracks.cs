using System;
using System.Collections.Generic;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    // EventTracks' per-owner counterpart, covering exactly what LocalTimelineView shows: the 12
    // tracks of a RectObject-derived object and the 2 of a LevelTrack. The SDK's own ObjectTracks
    // covers the same object properties but exposes only frames (that is all a frame-level modifier
    // needs) - a copy has to carry the KEYFRAME, and it has to find it by KeyTrack, which is this
    // assembly's own vocabulary rather than the SDK's ObjectTrackMask.
    //
    // Adding an animatable field means touching this alongside KeyOperationTypes,
    // KeyTrackModificationPaths and the InspectorKey track dictionaries - the same bookkeeping that
    // family already carries.
    public static class LocalTracks
    {
        /// <summary> One per-owner keyframe track, reduced to what a copy or a paste needs. </summary>
        public readonly struct LocalTrack
        {
            public readonly KeyTrack Track;
            public readonly int Count;

            private readonly Func<int, IFrame> _at;
            private readonly Action<IFrame> _add;
            private readonly Action _clear;

            public LocalTrack(KeyTrack track, int count, Func<int, IFrame> at, Action<IFrame> add, Action clear)
            {
                Track = track;
                Count = count;
                _at = at;
                _add = add;
                _clear = clear;
            }

            public bool IsValid => _at != null;
            public IFrame At(int index) => _at(index);
            public void Add(IFrame keyframe) => _add(keyframe);

            /// <summary> Empties the track. <see cref="Count"/> is a snapshot taken when the track was
            /// handed over, so it is stale afterwards - the same caveat ObjectTracks.Track documents. </summary>
            public void Clear() => _clear();

            /// <summary> The keyframe on this exact frame, or null - frames are unique per track. </summary>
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

        /// <summary> One object track by <see cref="KeyTrack"/>; a track the object's concrete type
        /// does not carry yields <c>IsValid == false</c>. </summary>
        public static LocalTrack Get(RectObject obj, KeyTrack track)
        {
            if (obj == null) return default;

            switch (track)
            {
                case KeyTrack.Position: return Wrap(track, obj.Positions);
                case KeyTrack.Rotation: return Wrap(track, obj.Rotations);
                case KeyTrack.Scale: return Wrap(track, obj.Scales);
                case KeyTrack.Size: return Wrap(track, obj.Sizes);
                case KeyTrack.AnchorMin: return Wrap(track, obj.AnchorsMin);
                case KeyTrack.AnchorMax: return Wrap(track, obj.AnchorsMax);
                case KeyTrack.Pivot: return Wrap(track, obj.Pivots);
            }

            // Color/UV/FontSize/Fillment/Appearing are shared enum members across two unrelated
            // object types (see KeyTrack's own doc comment), so they resolve by the object's
            // concrete type rather than by the track alone.
            return obj switch
            {
                ShapeObject shape => track switch
                {
                    KeyTrack.Color => Wrap(track, shape.Colors),
                    KeyTrack.UV => Wrap(track, shape.UVs),
                    _ => default,
                },
                TextObject text => track switch
                {
                    KeyTrack.Color => Wrap(track, text.Colors),
                    KeyTrack.FontSize => Wrap(track, text.FontSizes),
                    KeyTrack.Fillment => Wrap(track, text.Fillments),
                    KeyTrack.Appearing => Wrap(track, text.Appearings),
                    _ => default,
                },
                _ => default,
            };
        }

        /// <summary> One audio track by <see cref="KeyTrack"/> - Volume and StereoPan only. </summary>
        public static LocalTrack Get(LevelTrack levelTrack, KeyTrack track)
        {
            if (levelTrack?.Effects == null) return default;

            return track switch
            {
                KeyTrack.Volume => Wrap(track, levelTrack.Effects.Volumes),
                KeyTrack.StereoPan => Wrap(track, levelTrack.Effects.StereoPans),
                _ => default,
            };
        }

        /// <summary> Every track this object actually carries. </summary>
        public static IEnumerable<LocalTrack> Of(RectObject obj)
        {
            foreach (var track in ObjectTracksOrder)
            {
                var wrapped = Get(obj, track);
                if (wrapped.IsValid) yield return wrapped;
            }
        }

        /// <summary> Both tracks of an audio track. </summary>
        public static IEnumerable<LocalTrack> Of(LevelTrack levelTrack)
        {
            foreach (var track in AudioTracksOrder)
            {
                var wrapped = Get(levelTrack, track);
                if (wrapped.IsValid) yield return wrapped;
            }
        }

        public static readonly KeyTrack[] ObjectTracksOrder =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot,
            KeyTrack.Color, KeyTrack.UV, KeyTrack.FontSize, KeyTrack.Fillment, KeyTrack.Appearing,
        };

        public static readonly KeyTrack[] AudioTracksOrder = { KeyTrack.Volume, KeyTrack.StereoPan };

        private static LocalTrack Wrap<TKey>(KeyTrack track, List<TKey> list) where TKey : IFrame
        {
            if (list == null) return default;
            return new LocalTrack(track, list.Count,
                index => list[index],
                keyframe => list.Add((TKey)keyframe),
                list.Clear);
        }
    }
}
