using BHSDK.Models.Components;
using BHSDK.Models.Enum;

namespace Core.Models.Components
{
    public struct ShakeInstance
    {
        public int Frame;
        public EaseType Ease;
        
        public float Intensity;
        public float Speed;
        public float IntensityX;
        public float IntensityY;

        public ShakeInstance(Shake shake)
        {
            Frame = shake.Frame;
            Ease = shake.Ease;
            
            Intensity = shake.Intensity;
            Speed = shake.Speed;
            IntensityX = shake.IntensityX;
            IntensityY = shake.IntensityY;
        }
    }
}