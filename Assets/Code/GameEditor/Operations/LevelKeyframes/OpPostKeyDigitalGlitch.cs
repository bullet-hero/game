using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPostKeyDigitalGlitch : LevelKeyframeOperation<DigitalGlitchKey, DigitalGlitchKeyState>
    {
        protected override List<DigitalGlitchKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.DigitalGlitches;
        protected override NativeSortedList<int, DigitalGlitchKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.DigitalGlitches;
        protected override DigitalGlitchKeyState ToState(DigitalGlitchKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_post_digital_glitch_add";
        protected override string RemoveNameKey => "op_key_post_digital_glitch_remove";
        protected override string MoveNameKey => "op_key_post_digital_glitch_move";
    }
}
