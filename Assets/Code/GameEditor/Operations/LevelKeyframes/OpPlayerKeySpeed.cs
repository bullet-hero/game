using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPlayerKeySpeed : LevelKeyframeOperation<FloatKey, FloatKeyState>
    {
        protected override List<FloatKey> GetKeyframes(Level level) => level.Game.PlayerEvents.Speeds;
        protected override NativeSortedList<int, FloatKeyState> GetGroup(ref LevelState levelState) => levelState.Player.Speeds;
        protected override FloatKeyState ToState(FloatKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_player_speed_add";
        protected override string RemoveNameKey => "op_key_player_speed_remove";
        protected override string MoveNameKey => "op_key_player_speed_move";
    }
}
