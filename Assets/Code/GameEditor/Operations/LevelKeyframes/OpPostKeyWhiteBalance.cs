using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPostKeyWhiteBalance : LevelKeyframeOperation<WhiteBalanceKey, WhiteBalanceKeyState>
    {
        protected override List<WhiteBalanceKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.WhiteBalances;
        protected override NativeSortedList<int, WhiteBalanceKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.WhiteBalances;
        protected override WhiteBalanceKeyState ToState(WhiteBalanceKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_post_white_balance_add";
        protected override string RemoveNameKey => "op_key_post_white_balance_remove";
        protected override string MoveNameKey => "op_key_post_white_balance_move";
    }
}
