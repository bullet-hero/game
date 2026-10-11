using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPlayerKeySize : LevelKeyframeOperation<FloatKey, FloatKeyState>
    {
        protected override List<FloatKey> GetKeyframes(Level level) => level.Game.PlayerEvents.Sizes;
        protected override NativeSortedList<int, FloatKeyState> GetGroup(ref LevelState levelState) => levelState.Player.Sizes;
        protected override FloatKeyState ToState(FloatKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_player_size_add";
        protected override string RemoveNameKey => "op_key_player_size_remove";
        protected override string MoveNameKey => "op_key_player_size_move";

        // A multiplier of the avatar's own value: an empty track plays as ValueRules.DefaultPlayerSize.
        protected override FloatKey BuildEmptyTrackKeyframe()
            => new(new FloatValue(ValueRules.DefaultPlayerSize), FrameRules.MinFrame, FrameRules.DefaultEase);
    }
}
