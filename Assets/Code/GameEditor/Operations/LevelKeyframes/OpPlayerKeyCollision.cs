using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPlayerKeyCollision : LevelKeyframeOperation<BoolKey, BoolKeyState>
    {
        protected override List<BoolKey> GetKeyframes(Level level) => level.Game.PlayerEvents.Collisions;
        protected override NativeSortedList<int, BoolKeyState> GetGroup(ref LevelState levelState) => levelState.Player.Collisions;
        protected override BoolKeyState ToState(BoolKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_player_collision_add";
        protected override string RemoveNameKey => "op_key_player_collision_remove";
        protected override string MoveNameKey => "op_key_player_collision_move";

        // Lockstep: PlayerFrameData.DefaultCollision, what an empty track plays as.
        protected override BoolKey BuildEmptyTrackKeyframe() => new(true, FrameRules.MinFrame);
    }
}
