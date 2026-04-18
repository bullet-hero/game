using BHSDK.Models.Audio;

namespace Core.Models.Objects
{
    public struct AudioTrackInstance
    {
        public int StartFrame;
        public int EndFrame;
        public int ResourceId;
        
        public AudioTrackInstance(LevelTrack value, int resourceId)
        {
            StartFrame = value.StartFrame;
            EndFrame = value.EndFrame;
            ResourceId = resourceId;
        }
    }
}