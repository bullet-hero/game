using System;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// Which kind of owner a KeyId refers to. Event has no owning id at all (Id is always 0 for
    /// it) - EventsTimelineView's level-global tracks (CameraEvents/GameEvents/
    /// PostProcessingEvents/PlayerEvents, see LevelKeyOperationTypes).
    /// </summary>
    public enum KeyIdType : byte
    {
        Event,
        Object,
        Audio,
    }

    /// <summary>
    /// Identity of a single keyframe, used by KeySelectionService. Owner is a single untyped Id
    /// tagged by KeyIdType rather than a separate ObjectId/AudioId field per domain, so a new
    /// owner domain only needs a new KeyIdType case + constructor, not another field threaded
    /// through every switch in this struct. Use AsObjectId/AsAudioId to convert back once the
    /// caller has already checked Type/IsObjectKey/IsAudioKey - same "trust the check you already
    /// did" convention as the rest of this codebase's Bind() paths.
    /// Track is a plain int rather than KeyTrack so an events timeline can reuse this struct with
    /// its own track/channel numbering. Frame alone identifies a keyframe within (owner, Track)
    /// because the SDK enforces RuleCollectionUnique(nameof(Frame)) per track, so no separate
    /// element-index is needed.
    /// </summary>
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
