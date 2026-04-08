using BH.Shared.Utils;
using BHSDK.Models.Enum;
using BHSDK.Models.Events;

namespace Core.Models.Components
{
    public struct ThemeInstance : IKeyframeInstance
    {
        public int Frame;
        public float Time;
        public EaseType Ease;
        
        public int GetFrame() => Frame;
        public float GetTime() => Time;
        public EaseType GetEase() => Ease;
        
        public int ThemeIndex;

        public ThemeInstance(ThemeKeyframe theme, int framerate)
        {
            Frame = theme.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = theme.Ease;
            
            ThemeIndex = theme.ThemeIndex;
        }
    }
}