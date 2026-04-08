using BH.Shared.Utils;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;

namespace Core.Models.Components
{
    public struct BlnInstance : IKeyframeInstance
    {
        public int Frame;
        public float Time;
        
        public int GetFrame() => Frame;
        public float GetTime() => Time;
        public EaseType GetEase() => EaseType.Constant;
        
        public bool Boolean;
        
        public BlnInstance(Bln bln, int framerate)
        {
            Frame = bln.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Boolean = bln.Boolean;
        }
    }
}