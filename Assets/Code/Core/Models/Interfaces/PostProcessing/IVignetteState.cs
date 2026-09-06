using BH.Core.Models.States;

namespace BH.Core.Models.Interfaces.PostProcessing
{
    public interface IVignetteState
    {
        Color3State GetColor();
        Vector2State GetCenter();
        float GetIntensity();
        float GetSmoothness();
        bool GetRounded();
    }
}
