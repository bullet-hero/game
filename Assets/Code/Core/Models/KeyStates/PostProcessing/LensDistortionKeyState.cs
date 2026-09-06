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
    public struct LensDistortionKeyState : IKeyframeState, ILensDistortionState, IPostProcessingActiveState
    {
        public Vector2State multiplier;
        public Vector2State center;
        public float intensity;
        public float scale;
        public int frame;
        public float time;
        public EaseType ease;
        public bool active;

        public LensDistortionKeyState(LensDistortionKey lensDistortionKey, int framerate)
        {
            frame = lensDistortionKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = lensDistortionKey.Ease;
            active = lensDistortionKey.Active;

            intensity = lensDistortionKey.Intensity;
            // Absent reads back as the neutral - see docs/NAMING.md.
            multiplier = lensDistortionKey.Multiplier is { } factor
                ? new Vector2State(factor)
                : new Vector2State(new float2(
                    PostProcessingRules.LensDistortion.MultiplierX_Default,
                    PostProcessingRules.LensDistortion.MultiplierY_Default));
            center = lensDistortionKey.Center is { } point
                ? new Vector2State(point)
                : new Vector2State(new float2(
                    PostProcessingRules.LensDistortion.CenterX_Default,
                    PostProcessingRules.LensDistortion.CenterY_Default));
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
