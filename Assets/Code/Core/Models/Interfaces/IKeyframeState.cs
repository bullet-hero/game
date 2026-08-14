using BH.SDK.Models.Enums;

namespace BH.Core.Models.Interfaces
{
    // use without boxing (T : unmanaged, IKeyframeState)
    public interface IKeyframeState
    {
        public int GetFrame();
        public float GetTime();
        public EaseType GetEase();
    }
}