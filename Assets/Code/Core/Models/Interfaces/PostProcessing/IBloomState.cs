using BH.Core.Models.States;

namespace BH.Core.Models.Interfaces.PostProcessing
{
    public interface IBloomState
    {
        Color4State GetColor();
        float GetIntensity();
        float GetScatter();
    }
}
