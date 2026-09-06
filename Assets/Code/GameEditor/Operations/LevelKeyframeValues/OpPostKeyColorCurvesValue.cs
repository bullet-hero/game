using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpPostKeyColorCurvesValue : LevelKeyframeValueOperation<ColorCurvesKey, ColorCurvesKeyState>
    {
        protected override List<ColorCurvesKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.ColorCurveses;
        protected override NativeSortedList<int, ColorCurvesKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.ColorCurveses;
        protected override ColorCurvesKeyState ToState(ColorCurvesKey keyframe, int framerate) => new(keyframe, framerate);

        // The curves themselves are not in the state above - they live in LevelState.ColorCurves,
        // keyed by frame, so an edit that only wrote the unmanaged half would leave the level
        // playing the previous curves. See ColorCurvesGroup.
        protected override void SyncManaged(int frame, ColorCurvesKey keyframe, ref LevelState levelState)
            => levelState.ColorCurves.Set(frame, keyframe);
    }
}
