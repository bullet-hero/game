using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.SDK.Models.Enum;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct FilmGrainKeyState : IKeyframeState, IFilmGrainState, IPostProcessingActiveState
    {
        // size = 16 bytes, elements size = 15 bytes, padding = 1 byte
        public const int ByteSize = 16;

        public float intensity; // 4 bytes
        public int frame; // 4 bytes
        public float time; // 4 bytes
        public FilmGrainType type; // 1 byte
        public EaseType ease; // 1 byte
        public bool active; // 1 byte

        public FilmGrainKeyState(FilmGrainKey filmGrainKey, int framerate)
        {
            frame = filmGrainKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = filmGrainKey.Ease;
            active = filmGrainKey.Active;

            type = filmGrainKey.Type;
            intensity = filmGrainKey.Intensity;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetActive() => active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FilmGrainType GetGrainType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;
    }
}
