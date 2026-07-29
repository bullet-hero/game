using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.Shared.Utils;
using UnityEngine.Serialization;

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ThemeKeyState : IKeyframeState
    {
        // size = 16 bytes, elements size = 13 bytes, padding = 3 bytes
        public const int ByteSize = 16;

        [FormerlySerializedAs("ThemeId")]
        public ThemeId themeId; // 4 bytes
        [FormerlySerializedAs("Frame")]
        public int frame; // 4 bytes
        [FormerlySerializedAs("Time")]
        public float time; // 4 bytes
        [FormerlySerializedAs("Ease")]
        public EaseType ease; // 1 byte
        
        public ThemeKeyState(ThemeKeyframe theme, int framerate)
        {
            frame = theme.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = theme.Ease;
            
            themeId = theme.ThemeId;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;
    }
}