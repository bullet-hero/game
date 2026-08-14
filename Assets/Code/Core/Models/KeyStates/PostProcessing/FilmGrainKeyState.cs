using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    public struct FilmGrainKeyState : IKeyframeState, IFilmGrainState, IPostProcessingActiveState
    {
        public float intensity;
        public int frame;
        public float time;
        public FilmGrainType type;
        public EaseType ease;
        public bool active;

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
