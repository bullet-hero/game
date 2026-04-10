using System;
using Core.Models.Keyframes;
using Core.Models.Values;
using Unity.Collections;

namespace Core.Models.Data
{
    public struct CameraData : IDisposable
    {
        public ScreenLimitInstance ScreenLimit;
        public NativeList<PosInstance> Pos;
        public NativeList<RotInstance> Rot;
        public NativeList<ShakeInstance> Shake;
        public NativeList<ZoomInstance> Zoom;

        public void Dispose()
        {
            Pos.Dispose();
            Rot.Dispose();
            Shake.Dispose();
            Zoom.Dispose();
        }
    }
}