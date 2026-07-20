using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpPostKeyGrain : LevelKeyframeOperation<FilmGrainKey, FilmGrainKeyState>
    {
        protected override List<FilmGrainKey> GetKeyframes(Level level) => level.Game.PostProcessingEvents.Grains;
        protected override NativeSortedList<int, FilmGrainKeyState> GetGroup(ref LevelState levelState) => levelState.PostProcessing.Grains;
        protected override FilmGrainKeyState ToState(FilmGrainKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_post_grain_add";
        protected override string RemoveNameKey => "op_key_post_grain_remove";
        protected override string MoveNameKey => "op_key_post_grain_move";
    }
}
