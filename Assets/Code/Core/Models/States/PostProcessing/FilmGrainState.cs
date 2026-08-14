using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.SDK.Models.Enums;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct FilmGrainState : IFilmGrainState
    {
        public float intensity;
        public FilmGrainType type;

        public FilmGrainState(FilmGrainType type, float intensity)
        {
            this.type = type;
            this.intensity = intensity;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FilmGrainType GetGrainType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;
    }
}
