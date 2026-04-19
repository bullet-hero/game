using BH.Shared.Utils;
using BHSDK.Models.Audio;

namespace Core.Models.Objects
{
    public struct AudioTrackInstance
    {
        public float StartTime;
        public float EndTime;
        public float OffsetLocalTime;
        public int ResourceId;
        
        public AudioTrackInstance(LevelTrack value, int resourceId, int framerate)
        {
            StartTime = FrameUtils.ToTime(value.StartFrame, framerate);
            EndTime = FrameUtils.ToTime(value.EndFrame, framerate);
            OffsetLocalTime = value.OffsetLocalTime;
            ResourceId = resourceId;
        }
    }
}