using BH.SDK.Models.Enums;

namespace BH.Core.Models.Interfaces.PostProcessing
{
    public interface IFilmGrainState
    {
        FilmGrainType GetGrainType();
        float GetIntensity();
    }
}
