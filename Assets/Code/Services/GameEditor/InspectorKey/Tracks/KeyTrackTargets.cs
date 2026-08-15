using BH.SDK.Models.Audio;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    // What a track view is bound to once a selection can hold more than one keyframe. Three shapes
    // rather than one, because the three domains genuinely differ in what owns a keyframe: an
    // object track is owned by a RectObject, an audio track by a LevelTrack, and an event track by
    // nothing at all (one list per level), which is why the event form is a bare frame number.
    //
    // The owner travels WITH the frame instead of being a separate "current object" on the view:
    // one selection can now hold Position keys belonging to three different objects, and a single
    // owner field cannot express that.

    public readonly struct ObjectKeyTarget
    {
        public readonly RectObject Object;
        public readonly int Frame;

        public ObjectId ObjectId => Object.ObjectId;

        public ObjectKeyTarget(RectObject obj, int frame)
        {
            Object = obj;
            Frame = frame;
        }
    }

    public readonly struct AudioKeyTarget
    {
        public readonly AudioId AudioId;
        public readonly LevelTrack Track;
        public readonly int Frame;

        public AudioKeyTarget(AudioId audioId, LevelTrack track, int frame)
        {
            AudioId = audioId;
            Track = track;
            Frame = frame;
        }
    }
}
