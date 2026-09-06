using System;
using System.Collections.Generic;
using BH.Core.Models.KeyStates;
using BH.SDK.Models.Events;
using BH.SDK.Models.Game;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct PlayerGroup : IDisposable
    {
        // Nothing reads this one - a respawn is decided in managed code off the authored list.
        // See CheckpointKeyState's own header for why it is still built.
        public NativeSortedList<int, CheckpointKeyState> Checkpoints;
        public NativeSortedList<int, BoolKeyState> Visibles;
        public NativeSortedList<int, BoolKeyState> Controls;
        public NativeSortedList<int, BoolKeyState> Collisions;
        public NativeSortedList<int, FloatKeyState> Sizes;
        public NativeSortedList<int, FloatKeyState> Speeds;

        public void Add(PlayerEvents playerEvents, List<Checkpoint> checkpoints, int framerate)
        {
            foreach (var checkpoint in checkpoints)
                Checkpoints.Add(checkpoint.Frame, new CheckpointKeyState(checkpoint, framerate));
            foreach (var visible in playerEvents.Visibilities)
                Visibles.Add(visible.Frame, new BoolKeyState(visible, framerate));
            foreach (var control in playerEvents.Controls)
                Controls.Add(control.Frame, new BoolKeyState(control, framerate));
            foreach (var collision in playerEvents.Collisions)
                Collisions.Add(collision.Frame, new BoolKeyState(collision, framerate));
            foreach (var size in playerEvents.Sizes)
                Sizes.Add(size.Frame, new FloatKeyState(size, framerate));
            foreach (var speed in playerEvents.Speeds)
                Speeds.Add(speed.Frame, new FloatKeyState(speed, framerate));
        }
        public void Clear()
        {
            Checkpoints.Clear();
            Visibles.Clear();
            Controls.Clear();
            Collisions.Clear();
            Sizes.Clear();
            Speeds.Clear();
        }

        public PlayerGroup(int keyframesCapacity)
        {
            Checkpoints = new NativeSortedList<int, CheckpointKeyState>(keyframesCapacity, Allocator.Persistent);
            Visibles = new NativeSortedList<int, BoolKeyState>(keyframesCapacity, Allocator.Persistent);
            Controls = new NativeSortedList<int, BoolKeyState>(keyframesCapacity, Allocator.Persistent);
            Collisions = new NativeSortedList<int, BoolKeyState>(keyframesCapacity, Allocator.Persistent);
            Sizes = new NativeSortedList<int, FloatKeyState>(keyframesCapacity, Allocator.Persistent);
            Speeds = new NativeSortedList<int, FloatKeyState>(keyframesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Checkpoints.Dispose();
            Visibles.Dispose();
            Controls.Dispose();
            Collisions.Dispose();
            Sizes.Dispose();
            Speeds.Dispose();
        }
    }
}