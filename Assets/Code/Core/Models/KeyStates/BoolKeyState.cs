using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Shared.Utils;
using UnityEngine.Serialization;

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct BoolKeyState : IKeyframeState
    {
        // size = 16 bytes, elements size = 9 bytes, padding = 7 bytes
        public const int ByteSize = 16;
        
        [FormerlySerializedAs("Frame")]
        public int frame; // 4 bytes
        [FormerlySerializedAs("Time")]
        public float time; // 4 bytes
        [FormerlySerializedAs("Value")]
        public bool value; // 1 byte
        
        public BoolKeyState(BoolKey boolKey, int framerate)
        {
            frame = boolKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            value = boolKey.Value;
        }
        
        public BoolKeyState(bool value, int frame, float time)
        {
            this.value = value;
            this.frame = frame;
            this.time = time;
        }
        public BoolKeyState(bool value)
        {
            this.value = value;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => EaseType.Constant;
    }
}