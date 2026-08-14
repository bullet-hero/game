using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Shared.Utils;
using UnityEngine.Serialization;

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    public struct BoolKeyState : IKeyframeState
    {
        [FormerlySerializedAs("Frame")]
        public int frame;
        [FormerlySerializedAs("Time")]
        public float time;
        [FormerlySerializedAs("Value")]
        public bool value;
        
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
        public int GetFrame() => frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => EaseType.Constant;
    }
}