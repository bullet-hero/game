using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPostKeyColorCurves : LevelKeyframeOperation<ColorCurvesKey, ColorCurvesKeyState>
    {
        protected override List<ColorCurvesKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.ColorCurveses;
        protected override NativeSortedList<int, ColorCurvesKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.ColorCurveses;
        protected override ColorCurvesKeyState ToState(ColorCurvesKey keyframe, int framerate) => new(keyframe, framerate);

        // The one track with a managed half: a ColorCurves key's eight curves live in
        // LevelState.ColorCurves, keyed by the same frame - see ColorCurvesGroup.
        protected override void AddManaged(int frame, ColorCurvesKey keyframe, ref LevelState levelState)
            => levelState.ColorCurves.Set(frame, keyframe);
        protected override void RemoveManaged(int frame, ref LevelState levelState)
            => levelState.ColorCurves.Remove(frame);

        protected override string AddNameKey => "op_key_post_color_curves_add";
        protected override string RemoveNameKey => "op_key_post_color_curves_remove";
        protected override string MoveNameKey => "op_key_post_color_curves_move";
    }
}
