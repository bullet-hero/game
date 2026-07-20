using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpCameraKeyRotation : LevelKeyframeOperation<AngleKey, FloatKeyState>
    {
        protected override List<AngleKey> GetKeyframes(Level level) => level.Game.CameraEvents.Rotations;
        protected override NativeSortedList<int, FloatKeyState> GetGroup(ref LevelState levelState) => levelState.Camera.Rotations;
        protected override FloatKeyState ToState(AngleKey keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_camera_rotation_add";
        protected override string RemoveNameKey => "op_key_camera_rotation_remove";
        protected override string MoveNameKey => "op_key_camera_rotation_move";
    }
}
