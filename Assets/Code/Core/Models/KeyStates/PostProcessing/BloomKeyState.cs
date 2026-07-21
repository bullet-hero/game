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
    public struct BloomKeyState : IKeyframeState, IBloomState, IPostProcessingActiveState
    {
        // size = 72 bytes, elements size = 66 bytes, padding = 6 bytes
        public const int ByteSize = 72;

        public Color4State color; // 48 bytes
        public float intensity; // 4 bytes
        public float scatter; // 4 bytes
        public int frame; // 4 bytes
        public float time; // 4 bytes
        public EaseType ease; // 1 byte
        public bool active; // 1 byte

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
