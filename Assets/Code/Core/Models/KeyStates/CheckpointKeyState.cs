using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Events;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    public struct CheckpointKeyState : IKeyframeState
    {
        public int frame;
        public float time;
        public bool active;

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
