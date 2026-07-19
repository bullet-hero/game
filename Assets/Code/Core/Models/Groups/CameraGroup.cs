using System;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.SDK.Models.Game;
using BH.SDK.Models.Interfaces.Values;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct CameraGroup : IDisposable
    {
        public ScreenLimitState ScreenLimit;
        public NativeSortedList<int, Float2KeyState> Positions;
        public NativeSortedList<int, FloatKeyState> Rotations;
        public NativeSortedList<int, FloatKeyState> Zooms;
        public NativeSortedList<int, Float2KeyState> Pivots;
        public NativeSortedList<int, ShakeState> Shakes;

        public void Add(CameraEvents cameraEvents, IScreenLimit screenLimit, int framerate)
        {
            ScreenLimit = new ScreenLimitState(screenLimit);
            
            foreach (var posKey in cameraEvents.Positions)
                Positions.Add(posKey.Frame, new Float2KeyState(posKey, framerate));
            foreach (var rotKey in cameraEvents.Rotations)
                Rotations.Add(rotKey.Frame, new FloatKeyState(rotKey, framerate));
            foreach (var zoomKey in cameraEvents.Zooms)
                Zooms.Add(zoomKey.Frame, new FloatKeyState(zoomKey, framerate));
            foreach (var pivotKey in cameraEvents.Pivots)
                Pivots.Add(pivotKey.Frame, new Float2KeyState(pivotKey, framerate));
            foreach (var shakeKey in cameraEvents.Shakes)
                Shakes.Add(shakeKey.Frame, new ShakeState(shakeKey, framerate));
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
            Positions = new NativeSortedList<int, Float2KeyState>(keyframesCapacity, Allocator.Persistent);
            Rotations = new NativeSortedList<int, FloatKeyState>(keyframesCapacity, Allocator.Persistent);
            Zooms = new NativeSortedList<int, FloatKeyState>(keyframesCapacity, Allocator.Persistent);
            Pivots = new NativeSortedList<int, Float2KeyState>(keyframesCapacity, Allocator.Persistent);
            Shakes = new NativeSortedList<int, ShakeState>(keyframesCapacity, Allocator.Persistent);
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