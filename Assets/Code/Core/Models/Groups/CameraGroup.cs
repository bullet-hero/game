using System;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct CameraGroup : IDisposable
    {
        public ScreenLimitState ScreenLimit;
        public NativeList<Float2KeyState> Positions;
        public NativeList<FloatKeyState> Rotations;
        public NativeList<FloatKeyState> Zooms;
        public NativeList<Float2KeyState> Pivots;
        public NativeList<ShakeState> Shakes;

        public void Dispose()
        {
            Positions.Dispose();
            Rotations.Dispose();
            Zooms.Dispose();
            Pivots.Dispose();
            Shakes.Dispose();
        }
    }
}