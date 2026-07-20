using System;
using System.Collections.Generic;
using BH.Core.Models.KeyStates;
using BH.SDK.Models.Game;
using BH.SDK.Models.Keyframes;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct CameraGroup : IDisposable
    {
        public NativeSortedList<int, Color4KeyState> Backgrounds;
        public NativeSortedList<int, ScreenLimitKeyState> ScreenLimits;
        
        public NativeSortedList<int, Float2KeyState> Positions;
        public NativeSortedList<int, FloatKeyState> Rotations;
        public NativeSortedList<int, FloatKeyState> Zooms;
        public NativeSortedList<int, Float2KeyState> Pivots;
        public NativeSortedList<int, ShakeState> Shakes;

        public void Add(CameraEvents cameraEvents, GameEvents gameEvents, int framerate)
        {
            foreach (var background in gameEvents.Backgrounds)
                Backgrounds.Add(background.Frame, new Color4KeyState(background, framerate));
            foreach (var screenLimit in gameEvents.ScreenLimits)
                ScreenLimits.Add(screenLimit.Frame, new ScreenLimitKeyState(screenLimit, framerate));
            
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
            Backgrounds.Clear();
            ScreenLimits.Clear();
            
            Positions.Clear();
            Rotations.Clear();
            Zooms.Clear();
            Pivots.Clear();
            Shakes.Clear();
        }

        public CameraGroup(int keyframesCapacity)
        {
            Backgrounds = new NativeSortedList<int, Color4KeyState>(keyframesCapacity, Allocator.Persistent);
            ScreenLimits = new NativeSortedList<int, ScreenLimitKeyState>(keyframesCapacity, Allocator.Persistent);
            
            Positions = new NativeSortedList<int, Float2KeyState>(keyframesCapacity, Allocator.Persistent);
            Rotations = new NativeSortedList<int, FloatKeyState>(keyframesCapacity, Allocator.Persistent);
            Zooms = new NativeSortedList<int, FloatKeyState>(keyframesCapacity, Allocator.Persistent);
            Pivots = new NativeSortedList<int, Float2KeyState>(keyframesCapacity, Allocator.Persistent);
            Shakes = new NativeSortedList<int, ShakeState>(keyframesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Backgrounds.Dispose();
            ScreenLimits.Dispose();
            
            Positions.Dispose();
            Rotations.Dispose();
            Zooms.Dispose();
            Pivots.Dispose();
            Shakes.Dispose();
        }
    }
}