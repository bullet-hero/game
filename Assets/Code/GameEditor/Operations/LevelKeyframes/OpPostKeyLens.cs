using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPostKeyLens : LevelKeyframeOperation<LensDistortionKey, LensDistortionKeyState>
    {
        protected override List<LensDistortionKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.Lenses;
        protected override NativeSortedList<int, LensDistortionKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.Lenses;
        protected override LensDistortionKeyState ToState(LensDistortionKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_post_lens_add";
        protected override string RemoveNameKey => "op_key_post_lens_remove";
        protected override string MoveNameKey => "op_key_post_lens_move";
    }
}
