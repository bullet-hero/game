using System;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.SDK.Models.Game;
using BH.SDK.Models.Interfaces.Values;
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

        public void Add(CameraEvents cameraEvents, IScreenLimit screenLimit, int framerate)
        {
            ScreenLimit = new ScreenLimitState(screenLimit);
            
            foreach (var posKey in cameraEvents.Positions)
                Positions.Add(new Float2KeyState(posKey, framerate));
            foreach (var rotKey in cameraEvents.Rotations)
                Rotations.Add(new FloatKeyState(rotKey, framerate));
            foreach (var zoomKey in cameraEvents.Zooms)
                Zooms.Add(new FloatKeyState(zoomKey, framerate));
            foreach (var pivotKey in cameraEvents.Pivots)
                Pivots.Add(new Float2KeyState(pivotKey, framerate));
            foreach (var shakeKey in cameraEvents.Shakes)
                Shakes.Add(new ShakeState(shakeKey, framerate));
        }
        public void Clear()
        {
            ScreenLimit = default;
            
            Positions.Clear();
            Rotations.Clear();
            Zooms.Clear();
            Pivots.Clear();
            Shakes.Clear();
        }

        public CameraGroup(int keyframesCapacity)
        {
            ScreenLimit = default;
            Positions = new NativeList<Float2KeyState>(keyframesCapacity, Allocator.Persistent);
            Rotations = new NativeList<FloatKeyState>(keyframesCapacity, Allocator.Persistent);
            Zooms = new NativeList<FloatKeyState>(keyframesCapacity, Allocator.Persistent);
            Pivots = new NativeList<Float2KeyState>(keyframesCapacity, Allocator.Persistent);
            Shakes = new NativeList<ShakeState>(keyframesCapacity, Allocator.Persistent);
        }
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