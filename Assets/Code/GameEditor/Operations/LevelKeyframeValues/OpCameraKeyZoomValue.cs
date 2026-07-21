using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpCameraKeyZoomValue : LevelKeyframeValueOperation<ZoomKey, FloatKeyState>
    {
        protected override List<ZoomKey> GetKeyframes(Level level) => level.Game.CameraEvents.Zooms;
        protected override NativeSortedList<int, FloatKeyState> GetGroup(ref LevelState levelState) => levelState.Camera.Zooms;
        protected override FloatKeyState ToState(ZoomKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
