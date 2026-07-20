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
    public struct ChromaticAberrationKeyState : IKeyframeState, IChromaticAberrationState, IPostProcessingActiveState
    {
        // size = 16 bytes, elements size = 14 bytes, padding = 2 bytes
        public const int ByteSize = 16;

        public float intensity; // 4 bytes
        public int frame; // 4 bytes
        public float time; // 4 bytes
        public EaseType ease; // 1 byte
        public bool active; // 1 byte

        public ChromaticAberrationKeyState(ChromaticAberrationKey chromaticAberrationKey, int framerate)
        {
            frame = chromaticAberrationKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = chromaticAberrationKey.Ease;
            active = chromaticAberrationKey.Active;

            intensity = chromaticAberrationKey.Intensity;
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
        public float GetIntensity() => intensity;
    }
}
