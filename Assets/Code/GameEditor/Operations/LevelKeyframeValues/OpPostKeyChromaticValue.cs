using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpPostKeyChromaticValue : LevelKeyframeValueOperation<ChromaticAberrationKey, ChromaticAberrationKeyState>
    {
        protected override List<ChromaticAberrationKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.Chromatics;
        protected override NativeSortedList<int, ChromaticAberrationKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.Chromatics;
        protected override ChromaticAberrationKeyState ToState(ChromaticAberrationKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
