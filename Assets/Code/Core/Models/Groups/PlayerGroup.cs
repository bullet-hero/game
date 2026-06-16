using System;
using BH.Core.Models.KeyStates;
using BH.SDK.Models.Game;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Core.Models.Groups
{
    public struct PlayerGroup : IDisposable
    {
        public NativeList<BoolKeyState> Visibles;
        public NativeList<BoolKeyState> Controls;
        public NativeList<BoolKeyState> Collisions;

        public void Add(PlayerEvents playerEvents, int framerate)
        {
            foreach (var visible in playerEvents.Visibles)
                Visibles.Add(new BoolKeyState(visible, framerate));
            foreach (var control in playerEvents.Controls)
                Controls.Add(new BoolKeyState(control, framerate));
            foreach (var collision in playerEvents.Collisions)
                Collisions.Add(new BoolKeyState(collision, framerate));
        }
        public void Clear()
        {
            Visibles.Clear();
            Controls.Clear();
            Collisions.Clear();
        }

        public PlayerGroup(int keyframesCapacity)
        {
            Visibles = new NativeList<BoolKeyState>(keyframesCapacity, Allocator.Persistent);
            Controls = new NativeList<BoolKeyState>(keyframesCapacity, Allocator.Persistent);
            Collisions = new NativeList<BoolKeyState>(keyframesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Visibles.Dispose();
            Controls.Dispose();
            Collisions.Dispose();
        }
    }
}