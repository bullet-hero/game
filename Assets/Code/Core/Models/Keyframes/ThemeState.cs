using BH.Shared.Utils;
using BHSDK.Models.Enum;
using BHSDK.Models.Events;
using Core.Models.Interfaces;

namespace Core.Models.Keyframes
{
    public struct ThemeState : IKeyframeState
    {
        public int Frame;
        public float Time;
        public EaseType Ease;
        
        public int ThemeIndex;
        
        public static readonly int Default = 0;
        public int GetFrame() => Frame;
        public float GetTime() => Time;
        public EaseType GetEase() => Ease;

        public ThemeState(ThemeKeyframe theme, int framerate)
        {
            Frame = theme.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = theme.Ease;
            
            ThemeIndex = theme.ThemeIndex;
        }
    }
}