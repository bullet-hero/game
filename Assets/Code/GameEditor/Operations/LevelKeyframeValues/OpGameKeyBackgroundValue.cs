using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpGameKeyBackgroundValue : LevelKeyframeValueOperation<Color3Key, Color3KeyState>
    {
        protected override List<Color3Key> GetKeyframes(Level level) => level.Game.Events.Backgrounds;
        protected override NativeSortedList<int, Color3KeyState> GetGroup(ref LevelState levelState) => levelState.Camera.Backgrounds;
        protected override Color3KeyState ToState(Color3Key keyframe, int framerate) => new(keyframe, framerate);
    }
}
