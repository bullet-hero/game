using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Events;
using BH.SDK.Rules;
using BH.Core.Models;
using BH.Core.Models.States;
using BH.Core.Extensions;
using BH.SDK;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Core.Utils
{
    // The authored list is the source, not LevelState's PlayerGroup.Checkpoints mirror (no job reads it).
    // Authored order, only frames are unique: lookups scan linearly, free at LevelRules.MaxCheckpointEvents.

    /// <summary>
    /// Which checkpoint a run rewinds to, and where that puts the player.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class CheckpointMath
    {
        /// <summary> The active checkpoint a run at <paramref name="frame"/> would rewind to - the
        /// latest one already passed. False when none has been. </summary>
        public static bool TryGetReached(List<Checkpoint> checkpoints, int frame, out Checkpoint result)
        {
            result = null;
            if (checkpoints == null) return false;

            foreach (var checkpoint in checkpoints)
            {
                if (!checkpoint.Active) continue;
                if (checkpoint.Frame > frame) continue;
                if (result != null && checkpoint.Frame <= result.Frame) continue;
                result = checkpoint;
            }

            return result != null;
        }

        /// <summary> Frame playback resumes from - clamped into the level, since a checkpoint may
        /// outlive the content that was authored around it. </summary>
        public static int ResolveFrame(Checkpoint checkpoint, int frameDuration)
        {
            if (checkpoint == null) return FrameRules.MinFrame;
            var lastFrame = FrameRules.LastFrameOf(frameDuration);
            if (lastFrame < FrameRules.MinFrame) lastFrame = FrameRules.MinFrame;
            return math.clamp(checkpoint.Frame, FrameRules.MinFrame, lastFrame);
        }

        // Resolved after the playhead moved: the camera is the one at the checkpoint's own frame.

        /// <summary> Where a respawn puts the avatar, in world space. </summary>
        public static float2 ResolveSpawn(Checkpoint checkpoint, in RectTransform2D camera, uint seed)
        {
            if (checkpoint == null) return defaults.position;

            var offset = ResolveOffset(checkpoint, seed);
            return checkpoint.Space switch
            {
                CheckpointSpace.Camera => camera.position + offset.RotateVector(camera.rotation),
                CheckpointSpace.CameraPosition => camera.position + offset,
                _ => offset,
            };
        }

        // Global random source (Core CLAUDE.md "Determinism"): level-global data, the frame separates them.

        /// <summary> A checkpoint's authored offset, with any randomness in it resolved. </summary>
        public static float2 ResolveOffset(Checkpoint checkpoint, uint seed)
        {
            var state = new Vector2State(checkpoint.Position);
            return state.GetFloat2(RandomSource.Global(seed)
                .Key(RandomTracks.Player_CheckpointPosition, checkpoint.Frame));
        }
    }
}
