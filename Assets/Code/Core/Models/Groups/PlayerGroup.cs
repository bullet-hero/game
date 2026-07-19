using System;
using BH.Core.Models.KeyStates;
using BH.SDK.Models.Game;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Core.Models.Groups
{
    public struct PlayerGroup : IDisposable
    {
        public NativeSortedList<int, BoolKeyState> Visibles;
        public NativeSortedList<int, BoolKeyState> Controls;
        public NativeSortedList<int, BoolKeyState> Collisions;

        public void Add(PlayerEvents playerEvents, int framerate)
        {
            foreach (var visible in playerEvents.Visibles)
                Visibles.Add(visible.Frame, new BoolKeyState(visible, framerate));
            foreach (var control in playerEvents.Controls)
                Controls.Add(control.Frame, new BoolKeyState(control, framerate));
            foreach (var collision in playerEvents.Collisions)
                Collisions.Add(collision.Frame, new BoolKeyState(collision, framerate));
        }
        public void Clear()
        {
            Visibles.Clear();
            Controls.Clear();
            Collisions.Clear();
        }

        public PlayerGroup(int keyframesCapacity)
        {
            Visibles = new NativeSortedList<int, BoolKeyState>(keyframesCapacity, Allocator.Persistent);
            Controls = new NativeSortedList<int, BoolKeyState>(keyframesCapacity, Allocator.Persistent);
            Collisions = new NativeSortedList<int, BoolKeyState>(keyframesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Visibles.Dispose();
            Controls.Dispose();
            Collisions.Dispose();
        }
    }
}