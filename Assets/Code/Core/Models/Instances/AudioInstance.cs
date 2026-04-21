using BH.Shared.Utils;
using BHSDK.Models.Audio;

namespace Core.Models.Instances
{
    public struct AudioInstance
    {
        public float StartTime;
        public float EndTime;
        public float OffsetLocalTime;
        public int AudioResourceId;
        
        public AudioInstance(LevelTrack value, int framerate)
        {
            StartTime = FrameUtils.ToTime(value.StartFrame, framerate);
            EndTime = FrameUtils.ToTime(value.EndFrame, framerate);
            OffsetLocalTime = value.OffsetLocalTime;
            AudioResourceId = value.AudioResourceId;
        }
    }
}