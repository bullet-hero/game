using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpPostKeyBloomValue : LevelKeyframeValueOperation<BloomKey, BloomKeyState>
    {
        protected override List<BloomKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.Blooms;
        protected override NativeSortedList<int, BloomKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.Blooms;
        protected override BloomKeyState ToState(BloomKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
