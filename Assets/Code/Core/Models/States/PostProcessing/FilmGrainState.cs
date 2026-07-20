using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.SDK.Models.Enum;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct FilmGrainState : IFilmGrainState
    {
        // size = 8 bytes, elements size = 5 bytes, padding = 3 bytes
        public const int ByteSize = 8;

        public float intensity; // 4 bytes
        public FilmGrainType type; // 1 byte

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
