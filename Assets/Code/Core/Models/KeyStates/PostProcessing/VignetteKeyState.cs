using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.Core.Models.States;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.SDK.Rules;
using Unity.Mathematics;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    public struct VignetteKeyState : IKeyframeState, IVignetteState, IPostProcessingActiveState
    {
        public Color3State color;
        public Vector2State center;
        public float intensity;
        public float smoothness;
        public int frame;
        public float time;
        public bool rounded;
        public EaseType ease;
        public bool active;

        public VignetteKeyState(VignetteKey vignetteKey, int framerate)
        {
            frame = vignetteKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = vignetteKey.Ease;
            active = vignetteKey.Active;

            // Absent reads back as the neutral - see docs/NAMING.md.
            color = vignetteKey.Color3 is { } tint
                ? new Color3State(tint)
                : new Color3State(new float3(
                    PostProcessingRules.Vignette.ColorR_Default,
                    PostProcessingRules.Vignette.ColorG_Default,
                    PostProcessingRules.Vignette.ColorB_Default));
            center = vignetteKey.Center is { } point
                ? new Vector2State(point)
                : new Vector2State(new float2(
                    PostProcessingRules.Vignette.CenterX_Default,
                    PostProcessingRules.Vignette.CenterY_Default));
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
        public Color3State GetColor() => color;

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
