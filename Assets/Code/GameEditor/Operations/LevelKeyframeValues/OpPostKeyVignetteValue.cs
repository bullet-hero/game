using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpPostKeyVignetteValue : LevelKeyframeValueOperation<VignetteKey, VignetteKeyState>
    {
        protected override List<VignetteKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.Vignettes;
        protected override NativeSortedList<int, VignetteKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.Vignettes;
        protected override VignetteKeyState ToState(VignetteKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
