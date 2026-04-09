using BHSDK.Models.Enum;

namespace Core.Models.Interfaces
{
    public interface IKeyframeInstance
    {
        public int GetFrame();
        public float GetTime();
        public EaseType GetEase();
    }
}