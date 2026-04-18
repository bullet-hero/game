using BHSDK.Models.Audio;

namespace Core.Models.Objects
{
    public struct AudioTrackInstance
    {
        public int StartFrame;
        public int EndFrame;
        
        public AudioTrackInstance(LevelTrack value)
        {
            StartFrame = value.StartFrame;
            EndFrame = value.EndFrame;
        }
    }
}