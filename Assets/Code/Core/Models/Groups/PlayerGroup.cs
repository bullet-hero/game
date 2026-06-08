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

        public PlayerGroup(PlayerEvents playerEvents, int framerate)
        {
            const int keyframeCapacity = 16;
            var visiblesCapacity = math.max(playerEvents.Visibles.Count, keyframeCapacity);
            var controlsCapacity = math.max(playerEvents.Controls.Count, keyframeCapacity);
            var collisionsCapacity = math.max(playerEvents.Collisions.Count, keyframeCapacity);
            
            Visibles = new NativeList<BoolKeyState>(visiblesCapacity, Allocator.Persistent);
            Controls = new NativeList<BoolKeyState>(controlsCapacity, Allocator.Persistent);
            Collisions = new NativeList<BoolKeyState>(collisionsCapacity, Allocator.Persistent);
            
            Add(playerEvents, framerate);
        }
        public void Dispose()
        {
            Visibles.Dispose();
            Controls.Dispose();
            Collisions.Dispose();
        }
    }
}