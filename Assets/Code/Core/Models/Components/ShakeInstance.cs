using BH.Shared.Utils;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;

namespace Core.Models.Components
{
    public struct ShakeInstance : IKeyframeInstance
    {
        public int Frame;
        public float Time;
        public EaseType Ease;
        
        public float Intensity;
        public float Speed;
        public float IntensityX;
        public float IntensityY;
        
        public int GetFrame() => Frame;
        public float GetTime() => Time;
        public EaseType GetEase() => Ease;

        public ShakeInstance(Shake shake, int framerate)
        {
            Frame = shake.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = shake.Ease;
            
            Intensity = shake.Intensity;
            Speed = shake.Speed;
            IntensityX = shake.IntensityX;
            IntensityY = shake.IntensityY;
        }
    }
}