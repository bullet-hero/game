using System;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// Identity of a single keyframe, used by KeySelectionService. ObjectId == ObjectId.Null
    /// means an "event-domain" key (no owning object, e.g. a future events timeline) - see
    /// IsEventKey. Track is a plain int rather than KeyTrack so an events timeline can reuse
    /// this struct with its own track/channel numbering. Frame alone identifies a keyframe
    /// within (ObjectId, Track) because the SDK enforces RuleCollectionUnique(nameof(Frame))
    /// per track, so no separate element-index is needed.
    /// </summary>
    public readonly struct KeyId : IEquatable<KeyId>
    {
        public readonly ObjectId ObjectId;
        public readonly int Track;
        public readonly int Frame;

        public bool IsEventKey => ObjectId == ObjectId.Null;

        public KeyId(ObjectId objectId, int track, int frame)
        {
            ObjectId = objectId;
            Track = track;
            Frame = frame;
        }
        public KeyId(ObjectId objectId, KeyTrack track, int frame) : this(objectId, (int)track, frame) { }

        public static KeyId Event(int track, int frame) => new(ObjectId.Null, track, frame);

        public bool Equals(KeyId other) => ObjectId == other.ObjectId && Track == other.Track && Frame == other.Frame;
        public override bool Equals(object obj) => obj is KeyId other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ObjectId, Track, Frame);

        public static bool operator ==(KeyId a, KeyId b) => a.Equals(b);
        public static bool operator !=(KeyId a, KeyId b) => !a.Equals(b);

        public override string ToString() => IsEventKey
            ? $"{nameof(KeyId)}(event, track={Track}, frame={Frame})"
            : $"{nameof(KeyId)}(objectId={ObjectId.value}, track={Track}, frame={Frame})";
    }
}
