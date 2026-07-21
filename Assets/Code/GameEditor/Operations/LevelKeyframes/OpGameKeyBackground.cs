using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpGameKeyBackground : LevelKeyframeOperation<Color3Key, Color3KeyState>
    {
        protected override List<Color3Key> GetKeyframes(Level level) => level.Game.Events.Backgrounds;
        protected override NativeSortedList<int, Color3KeyState> GetGroup(ref LevelState levelState) => levelState.Camera.Backgrounds;
        protected override Color3KeyState ToState(Color3Key keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_game_background_add";
        protected override string RemoveNameKey => "op_key_game_background_remove";
        protected override string MoveNameKey => "op_key_game_background_move";

        // Track-specific default (see LevelKeyframeOperation.BuildNewKeyframe's own doc comment) -
        // an empty Backgrounds track already renders black (BuildCameraColorJob's color.black
        // fallback), so a freshly-added first keyframe should match that instead of Color3Key's
        // generic white default.
        protected override Color3Key BuildNewKeyframe(Level level, int frame)
        {
            var nearest = FindNearest(GetKeyframes(level), frame);
            var keyframe = nearest != null
                ? (Color3Key)nearest.Copy() : new Color3Key(Color3Value.black, frame);
            keyframe.Frame = frame;
            return keyframe;
        }
    }
}
