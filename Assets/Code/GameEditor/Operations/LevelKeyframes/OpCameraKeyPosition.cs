using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpCameraKeyPosition : LevelKeyframeOperation<PosKey, Float2KeyState>
    {
        protected override List<PosKey> GetKeyframes(Level level) => level.Game.CameraEvents.Positions;
        protected override NativeSortedList<int, Float2KeyState> GetGroup(ref LevelState levelState) => levelState.Camera.Positions;
        protected override Float2KeyState ToState(PosKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_camera_position_add";
        protected override string RemoveNameKey => "op_key_camera_position_remove";
        protected override string MoveNameKey => "op_key_camera_position_move";
    }
}
