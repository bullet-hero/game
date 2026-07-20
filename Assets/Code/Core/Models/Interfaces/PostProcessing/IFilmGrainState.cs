using BH.SDK.Models.Enum;

namespace BH.Core.Models.Interfaces.PostProcessing
{
    public interface IFilmGrainState
    {
        FilmGrainType GetGrainType();
        float GetIntensity();
    }
}
