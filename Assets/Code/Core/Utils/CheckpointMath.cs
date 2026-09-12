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
    // THE AUTHORED LIST IS THE SOURCE, not LevelState's own PlayerGroup.Checkpoints mirror. The
    // mirror exists so a job could read checkpoints without leaving native memory, and no job ever
    // needed to: a respawn is a managed decision taken once per death, on the main thread, by a
    // service that already holds the Level. Reading the model here is what lets a checkpoint carry
    // its Name and its polymorphic Position without a second native shape for each.
    //
    // Checkpoints are not sorted by frame - the list is authored order, and only its frames are
    // unique (RuleCollectionUnique). So every lookup is a linear scan keeping the best match rather
    // than a binary search; at LevelRules.MaxCheckpointEvents (128) that is free, and it is asked
    // once per death.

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

        // The camera is the one at the checkpoint's OWN frame, which is why this is resolved after
        // the playhead has been moved and the frame simulated rather than at the moment of death -
        // a Camera-space respawn is a point inside a shot, and the shot it belongs to is the one
        // being resumed into.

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

        // Addressed exactly like every other random value in the project (Core's CLAUDE.md,
        // "Determinism"): a checkpoint is level-global event data, so it takes the Global source -
        // no layer, no span - and its own frame separates it from every other checkpoint on the
        // same track. Two runs of one level therefore respawn a scattering checkpoint in the same
        // place, which is what makes a retry a retry rather than a different level.

        /// <summary> A checkpoint's authored offset, with any randomness in it resolved. </summary>
        public static float2 ResolveOffset(Checkpoint checkpoint, uint seed)
        {
            var state = new Vector2State(checkpoint.Position);
            return state.GetFloat2(RandomSource.Global(seed)
                .Key(RandomTracks.Player_CheckpointPosition, checkpoint.Frame));
        }
    }
}
