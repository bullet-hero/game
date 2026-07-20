using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPostKeyBloom : LevelKeyframeOperation<BloomKey, BloomKeyState>
    {
        protected override List<BloomKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.Blooms;
        protected override NativeSortedList<int, BloomKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.Blooms;
        protected override BloomKeyState ToState(BloomKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_post_bloom_add";
        protected override string RemoveNameKey => "op_key_post_bloom_remove";
        protected override string MoveNameKey => "op_key_post_bloom_move";
    }
}
