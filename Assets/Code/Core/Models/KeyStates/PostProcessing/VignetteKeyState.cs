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
    public struct VignetteKeyState : IKeyframeState, IVignetteState, IPostProcessingActiveState
    {
        // size = 96 bytes, elements size = 91 bytes, padding = 5 bytes
        public const int ByteSize = 96;

        public Color4State color; // 48 bytes
        public Vector2State center; // 24 bytes
        public float intensity; // 4 bytes
        public float smoothness; // 4 bytes
        public int frame; // 4 bytes
        public float time; // 4 bytes
        public bool rounded; // 1 byte
        public EaseType ease; // 1 byte
        public bool active; // 1 byte

        public VignetteKeyState(VignetteKey vignetteKey, int framerate)
        {
            frame = vignetteKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = vignetteKey.Ease;
            active = vignetteKey.Active;

            color = new Color4State(vignetteKey.Color4);
            center = new Vector2State(vignetteKey.Center);
            intensity = vignetteKey.Intensity;
            smoothness = vignetteKey.Smoothness;
            rounded = vignetteKey.Rounded;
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
        public Color4State GetColor() => color;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetCenter() => center;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetSmoothness() => smoothness;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetRounded() => rounded;
    }
}
