using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpGameKeyBackground : LevelKeyframeOperation<Color4Key, Color4KeyState>
    {
        protected override List<Color4Key> GetKeyframes(Level level) => level.Game.Events.Backgrounds;
        protected override NativeSortedList<int, Color4KeyState> GetGroup(ref LevelState levelState) => levelState.Camera.Backgrounds;
        protected override Color4KeyState ToState(Color4Key keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_game_background_add";
        protected override string RemoveNameKey => "op_key_game_background_remove";
        protected override string MoveNameKey => "op_key_game_background_move";
    }
}
