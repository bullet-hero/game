using System;
using BH.Core.Models.Keyframes;
using BH.Core.Models.Values;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct CameraGroup : IDisposable
    {
        public ScreenLimitState ScreenLimit;
        public NativeList<PosState> Pos;
        public NativeList<RotState> Rot;
        public NativeList<ShakeState> Shake;
        public NativeList<ZoomState> Zoom;

        public void Dispose()
        {
            Pos.Dispose();
            Rot.Dispose();
            Shake.Dispose();
            Zoom.Dispose();
        }
    }
}