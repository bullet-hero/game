using BH.Shared.Utils;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using Core.Models.Interfaces;

namespace Core.Models.Keyframes
{
    public struct BlnInstance : IKeyframeInstance
    {
        public int Frame;
        public float Time;
        
        public bool Value;
        
        public static readonly bool Default = false;
        public int GetFrame() => Frame;
        public float GetTime() => Time;
        public EaseType GetEase() => EaseType.Constant;
        
        public BlnInstance(Bln bln, int framerate)
        {
            Frame = bln.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Value = bln.Boolean;
        }
    }
}