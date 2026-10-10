using BH.SDK.Models.Audio;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    // Three shapes because the domains differ in what owns a keyframe (a RectObject, a LevelTrack, nothing).
    // The owner travels WITH the frame: one selection can hold keys of several objects.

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
