using BH.Core.Models.States;

namespace BH.Core.Models.Interfaces.PostProcessing
{
    public interface ILiftGammaGainState
    {
        bool GetLift();
        Color3State GetLiftColor();
        bool GetGamma();
        Color3State GetGammaColor();
        bool GetGain();
        Color3State GetGainColor();
    }
}
