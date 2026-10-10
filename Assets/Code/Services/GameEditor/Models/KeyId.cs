using System;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// Which kind of owner a KeyId refers to. Event has no owning id (Id is always 0): the level-global
    /// tracks of EventsTimelineView (see LevelKeyOperationTypes).
    /// </summary>
    public enum KeyIdType : byte
    {
        Event,
        Object,
        Audio,
    }

    /// <summary> Identity of a single keyframe: one untyped Id tagged by KeyIdType, a plain-int Track (the
    /// events timeline reuses it), and a Frame that is unique within (owner, Track) by SDK rule. </summary>
    public readonly struct KeyId : IEquatable<KeyId>
    {
        public readonly KeyIdType Type;
        public readonly int Id;
        public readonly int Track;
        public readonly int Frame;

        public bool IsEventKey => Type == KeyIdType.Event;
        public bool IsObjectKey => Type == KeyIdType.Object;
        public bool IsAudioKey => Type == KeyIdType.Audio;

        public ObjectId AsObjectId => new(Id);
        public AudioId AsAudioId => new(Id);

        private KeyId(KeyIdType type, int id, int track, int frame)
        {
            Type = type;
            Id = id;
            Track = track;
            Frame = frame;
        }

        public KeyId(ObjectId objectId, int track, int frame) : this(KeyIdType.Object, objectId.value, track, frame) { }
        public KeyId(ObjectId objectId, KeyTrack track, int frame) : this(objectId, (int)track, frame) { }

        public KeyId(AudioId audioId, int track, int frame) : this(KeyIdType.Audio, audioId.value, track, frame) { }
        public KeyId(AudioId audioId, KeyTrack track, int frame) : this(audioId, (int)track, frame) { }

        public static KeyId Event(int track, int frame) => new(KeyIdType.Event, 0, track, frame);

        public bool Equals(KeyId other) => Type == other.Type && Id == other.Id && Track == other.Track && Frame == other.Frame;
        public override bool Equals(object obj) => obj is KeyId other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Type, Id, Track, Frame);

        public static bool operator ==(KeyId a, KeyId b) => a.Equals(b);
        public static bool operator !=(KeyId a, KeyId b) => !a.Equals(b);

        public override string ToString() => Type switch
        {
            KeyIdType.Event => $"{nameof(KeyId)}(event, track={Track}, frame={Frame})",
            KeyIdType.Audio => $"{nameof(KeyId)}(audioId={Id}, track={Track}, frame={Frame})",
            _ => $"{nameof(KeyId)}(objectId={Id}, track={Track}, frame={Frame})",
        };
    }
}
