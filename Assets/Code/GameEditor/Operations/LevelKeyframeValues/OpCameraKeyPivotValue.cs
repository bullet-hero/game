using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpCameraKeyPivotValue : LevelKeyframeValueOperation<AlignmentKey, Float2KeyState>
    {
        protected override List<AlignmentKey> GetKeyframes(Level level) => level.Game.CameraEvents.Pivots;
        protected override NativeSortedList<int, Float2KeyState> GetGroup(ref LevelState levelState) => levelState.Camera.Pivots;
        protected override Float2KeyState ToState(AlignmentKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
