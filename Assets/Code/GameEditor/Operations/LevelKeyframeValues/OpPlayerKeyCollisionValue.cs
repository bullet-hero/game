using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpPlayerKeyCollisionValue : LevelKeyframeValueOperation<BoolKey, BoolKeyState>
    {
        protected override List<BoolKey> GetKeyframes(Level level) => level.Game.PlayerEvents.Collisions;
        protected override NativeSortedList<int, BoolKeyState> GetGroup(ref LevelState levelState) => levelState.Player.Collisions;
        protected override BoolKeyState ToState(BoolKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
