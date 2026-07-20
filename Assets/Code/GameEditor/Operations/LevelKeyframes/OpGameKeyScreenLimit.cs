using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpGameKeyScreenLimit : LevelKeyframeOperation<ScreenLimitKey, ScreenLimitKeyState>
    {
        protected override List<ScreenLimitKey> GetKeyframes(Level level) => level.Game.Events.ScreenLimits;
        protected override NativeSortedList<int, ScreenLimitKeyState> GetGroup(ref LevelState levelState) => levelState.Camera.ScreenLimits;
        protected override ScreenLimitKeyState ToState(ScreenLimitKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_game_screen_limit_add";
        protected override string RemoveNameKey => "op_key_game_screen_limit_remove";
        protected override string MoveNameKey => "op_key_game_screen_limit_move";
    }
}
