using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.Core.Models.States;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    public struct BloomKeyState : IKeyframeState, IBloomState, IPostProcessingActiveState
    {
        public Color4State color;
        public float intensity;
        public float scatter;
        public int frame;
        public float time;
        public EaseType ease;
        public bool active;

        public BloomKeyState(BloomKey bloomKey, int framerate)
        {
            frame = bloomKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = bloomKey.Ease;
            active = bloomKey.Active;

            intensity = bloomKey.Intensity;
            scatter = bloomKey.Scatter;
            color = new Color4State(bloomKey.Color4);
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
        public float GetIntensity() => intensity;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetScatter() => scatter;
    }
}
