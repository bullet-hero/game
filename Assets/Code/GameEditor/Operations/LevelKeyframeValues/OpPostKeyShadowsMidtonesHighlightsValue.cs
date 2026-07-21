using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpPostKeyShadowsMidtonesHighlightsValue : LevelKeyframeValueOperation<ShadowsMidtonesHighlightsKey, ShadowsMidtonesHighlightsKeyState>
    {
        protected override List<ShadowsMidtonesHighlightsKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.ShadowsMidtonesHighlightses;
        protected override NativeSortedList<int, ShadowsMidtonesHighlightsKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.ShadowsMidtonesHighlightses;
        protected override ShadowsMidtonesHighlightsKeyState ToState(ShadowsMidtonesHighlightsKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
