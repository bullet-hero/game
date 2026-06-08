using System;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.SDK.Models.Game;
using BH.SDK.Models.Interfaces.Values;
using Unity.Collections;
using Unity.Mathematics;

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

        public void Add(CameraEvents cameraEvents, int framerate)
        {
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
            Positions.Clear();
            Rotations.Clear();
            Zooms.Clear();
            Pivots.Clear();
            Shakes.Clear();
        }

        public CameraGroup(CameraEvents cameraEvents, IScreenLimit screenLimit, int framerate)
        {
            const int keyframeCapacity = 16;
            var posCapacity = math.max(cameraEvents.Positions.Count, keyframeCapacity);
            var rotCapacity = math.max(cameraEvents.Rotations.Count, keyframeCapacity);
            var shakeCapacity = math.max(cameraEvents.Shakes.Count, keyframeCapacity);
            var zoomCapacity = math.max(cameraEvents.Zooms.Count, keyframeCapacity);

            ScreenLimit = new ScreenLimitState(screenLimit);
            Positions = new NativeList<Float2KeyState>(posCapacity, Allocator.Persistent);
            Rotations = new NativeList<FloatKeyState>(rotCapacity, Allocator.Persistent);
            Zooms = new NativeList<FloatKeyState>(zoomCapacity, Allocator.Persistent);
            Pivots = new NativeList<Float2KeyState>(zoomCapacity, Allocator.Persistent);
            Shakes = new NativeList<ShakeState>(shakeCapacity, Allocator.Persistent);
            
            Add(cameraEvents, framerate);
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