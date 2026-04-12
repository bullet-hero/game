using BHSDK.Models.Enum;

namespace Core.Models.Interfaces
{
    public interface IKeyframeState
    {
        public int GetFrame();
        public float GetTime();
        public EaseType GetEase();
    }
}