using BH.Core.Models.States;

namespace BH.Core.Models.Interfaces.PostProcessing
{
    public interface ILensDistortionState
    {
        Vector2State GetMultiplier();
        Vector2State GetCenter();
        float GetIntensity();
        float GetScale();
    }
}
