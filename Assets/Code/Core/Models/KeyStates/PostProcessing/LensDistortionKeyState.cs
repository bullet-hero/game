using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.Core.Models.States;
using BH.SDK.Models.Enum;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct LensDistortionKeyState : IKeyframeState, ILensDistortionState, IPostProcessingActiveState
    {
        // size = 72 bytes, elements size = 66 bytes, padding = 6 bytes
        public const int ByteSize = 72;

        public Vector2State multiplier; // 24 bytes
        public Vector2State center; // 24 bytes
        public float intensity; // 4 bytes
        public float scale; // 4 bytes
        public int frame; // 4 bytes
        public float time; // 4 bytes
        public EaseType ease; // 1 byte
        public bool active; // 1 byte

        public LensDistortionKeyState(LensDistortionKey lensDistortionKey, int framerate)
        {
            frame = lensDistortionKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = lensDistortionKey.Ease;
            active = lensDistortionKey.Active;

            intensity = lensDistortionKey.Intensity;
            multiplier = new Vector2State(lensDistortionKey.Multiplier);
            center = new Vector2State(lensDistortionKey.Center);
            scale = lensDistortionKey.Scale;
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
        public Vector2State GetMultiplier() => multiplier;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetCenter() => center;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetScale() => scale;
    }
}
