using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpGameKeyScreenLimitValue : LevelKeyframeValueOperation<ScreenLimitKey, ScreenLimitKeyState>
    {
        protected override List<ScreenLimitKey> GetKeyframes(Level level) => level.Game.Events.ScreenLimits;
        protected override NativeSortedList<int, ScreenLimitKeyState> GetGroup(ref LevelState levelState) => levelState.Camera.ScreenLimits;
        protected override ScreenLimitKeyState ToState(ScreenLimitKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
