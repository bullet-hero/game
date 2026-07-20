using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPostKeyLiftGammaGain : LevelKeyframeOperation<LiftGammaGainKey, LiftGammaGainKeyState>
    {
        protected override List<LiftGammaGainKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.LiftGammaGains;
        protected override NativeSortedList<int, LiftGammaGainKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.LiftGammaGains;
        protected override LiftGammaGainKeyState ToState(LiftGammaGainKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_post_lift_gamma_gain_add";
        protected override string RemoveNameKey => "op_key_post_lift_gamma_gain_remove";
        protected override string MoveNameKey => "op_key_post_lift_gamma_gain_move";
    }
}
