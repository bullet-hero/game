using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPostKeyVignette : LevelKeyframeOperation<VignetteKey, VignetteKeyState>
    {
        protected override List<VignetteKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.Vignettes;
        protected override NativeSortedList<int, VignetteKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.Vignettes;
        protected override VignetteKeyState ToState(VignetteKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_post_vignette_add";
        protected override string RemoveNameKey => "op_key_post_vignette_remove";
        protected override string MoveNameKey => "op_key_post_vignette_move";
    }
}
