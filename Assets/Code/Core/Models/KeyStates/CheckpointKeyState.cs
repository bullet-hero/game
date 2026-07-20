using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Events;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct CheckpointKeyState : IKeyframeState
    {
        // size = 16 bytes, elements size = 9 bytes, padding = 7 bytes
        public const int ByteSize = 16;

        public int frame; // 4 bytes
        public float time; // 4 bytes
        public bool active; // 1 byte

        public CheckpointKeyState(Checkpoint checkpoint, int framerate)
        {
            frame = checkpoint.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            active = checkpoint.Active;
        }

        public CheckpointKeyState(bool active, int frame, float time)
        {
            this.active = active;
            this.frame = frame;
            this.time = time;
        }
        public CheckpointKeyState(bool active)
        {
            this.active = active;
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
