using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPostKeyAnalogGlitch : LevelKeyframeOperation<AnalogGlitchKey, AnalogGlitchKeyState>
    {
        protected override List<AnalogGlitchKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.AnalogGlitches;
        protected override NativeSortedList<int, AnalogGlitchKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.AnalogGlitches;
        protected override AnalogGlitchKeyState ToState(AnalogGlitchKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_post_analog_glitch_add";
        protected override string RemoveNameKey => "op_key_post_analog_glitch_remove";
        protected override string MoveNameKey => "op_key_post_analog_glitch_move";
    }
}
