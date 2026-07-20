using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpCameraKeyShake : LevelKeyframeOperation<ShakeKey, ShakeState>
    {
        protected override List<ShakeKey> GetKeyframes(Level level) => level.Game.CameraEvents.Shakes;
        protected override NativeSortedList<int, ShakeState> GetGroup(ref LevelState levelState) => levelState.Camera.Shakes;
        protected override ShakeState ToState(ShakeKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_camera_shake_add";
        protected override string RemoveNameKey => "op_key_camera_shake_remove";
        protected override string MoveNameKey => "op_key_camera_shake_move";
    }
}
