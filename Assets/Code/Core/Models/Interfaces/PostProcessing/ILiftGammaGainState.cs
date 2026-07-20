using BH.Core.Models.States;

namespace BH.Core.Models.Interfaces.PostProcessing
{
    public interface ILiftGammaGainState
    {
        bool GetLift();
        Color4State GetLiftColor();
        bool GetGamma();
        Color4State GetGammaColor();
        bool GetGain();
        Color4State GetGainColor();
    }
}
