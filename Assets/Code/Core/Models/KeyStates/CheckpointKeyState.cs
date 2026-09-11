using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Events;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates
{
    // NOTHING READS THIS STRUCT, and that is not an oversight waiting to be fixed. Checkpoints are
    // consumed now (Services.Game's CheckpointService), but a respawn is one managed decision per
    // death rather than per-frame work in a job, so it reads the authored List<Checkpoint> straight
    // off the level - see Core's CheckpointMath, which says why. This mirror stays because
    // PlayerGroup's shape is what LevelStateBuilder writes and every other player track is native;
    // it is kept in lockstep with the model so a job that ever does need one finds it correct.

    [Serializable]
    public struct CheckpointKeyState : IKeyframeState
    {
        public int frame;
        public float time;
        public bool active;
        public Vector2State position;
        public CheckpointSpace space;
        public bool restoreHealth;

        public CheckpointKeyState(Checkpoint checkpoint, int framerate)
        {
            frame = checkpoint.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            active = checkpoint.Active;
            position = new Vector2State(checkpoint.Position);
            space = checkpoint.Space;
            restoreHealth = checkpoint.RestoreHealth;
        }

        public CheckpointKeyState(bool active, int frame, float time)
        {
            this.active = active;
            this.frame = frame;
            this.time = time;
            position = Vector2State.Default;
            space = CheckpointSpace.World;
            restoreHealth = false;
        }
        public CheckpointKeyState(bool active)
        {
            this.active = active;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            position = Vector2State.Default;
            space = CheckpointSpace.World;
            restoreHealth = false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => EaseType.Constant;
    }
}
