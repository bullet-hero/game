using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpPostKeyMotionBlurValue : LevelKeyframeValueOperation<MotionBlurKey, MotionBlurKeyState>
    {
        protected override List<MotionBlurKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.MotionBlurs;
        protected override NativeSortedList<int, MotionBlurKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.MotionBlurs;
        protected override MotionBlurKeyState ToState(MotionBlurKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
