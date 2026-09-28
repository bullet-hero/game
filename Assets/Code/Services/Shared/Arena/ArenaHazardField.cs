using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Groups;
using BH.Core.Services.Pools;
using BH.SDK.Models.Primitives;
using BH.SDK.Transforms;
using BH.SDK;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Services.Shared.Arena
{
    // THE HAZARDS OF AN ARENA, WITHOUT THE ARENA. The pool, the one Burst motion job and the spawner
    // every attack calls - moved out of the menu's BackgroundBotService when the sandbox needed the
    // same field, so the two screens differ only in who decides what fires, never in how a hazard
    // lives. Nothing here loads a level or owns a clock: the owner starts both, and calls Tick only
    // while its level state is up.
    //
    // Allocated on the first Ensure and kept until Dispose - "allocate lazily, keep for the session",
    // the rule every native buffer in this project follows. A screen that never opens its arena
    // allocates none of it.

    /// <summary> A pool of inframe hazards: spawned by attacks, moved by one job, swept when they die. </summary>
    public sealed class ArenaHazardField : IHazardSpawner, IDisposable
    {
        private readonly ArenaSettings _settings;
        private readonly GameData _gameData;
        private readonly LevelStateBuilder _builder;
        private readonly InframeObjectIdPool _idPool;

        private NativeArray<ObjectId> _ids;
        private NativeArray<RectTransform2D> _transforms;
        private NativeArray<ArenaHazard> _hazards;
        private Stack<int> _free;
        private bool _disposed;

        public ArenaHazardField(ArenaSettings settings, GameData gameData, LevelStateBuilder builder,
            InframeObjectIdPool idPool)
        {
            _settings = settings;
            _gameData = gameData;
            _builder = builder;
            _idPool = idPool;
        }

        /// <summary> Whether hazards may be spawned: the pool exists and the owner said go. </summary>
        public bool Enabled { get; set; }

        /// <summary> Hazards alive right now. </summary>
        public int Live { get; private set; }

        /// <summary> Slots still free. Zero before the first <see cref="Ensure"/>. </summary>
        public int FreeCount => _free?.Count ?? 0;

        /// <summary> The most hazards the pool can hold. </summary>
        public int Capacity => math.max(1, _settings.maxHazards);

        /// <summary> Allocates the pool on first use. </summary>
        public void Ensure()
        {
            if (_ids.IsCreated || _disposed) return;

            var capacity = Capacity;
            _ids = new NativeArray<ObjectId>(capacity, Allocator.Persistent);
            _transforms = new NativeArray<RectTransform2D>(capacity, Allocator.Persistent);
            _hazards = new NativeArray<ArenaHazard>(capacity, Allocator.Persistent);

            // A free list rather than a scan, because the sweep already walks every slot once a frame
            // and the spawn path must not walk it a second time.
            _free = new Stack<int>(capacity);
            for (var i = capacity - 1; i >= 0; i--) _free.Push(i);
        }

        /// <summary> <see cref="IHazardSpawner"/>. Called by an attack, never by anything else. </summary>
        public bool TrySpawn(ShapeId shapeId, ShapeId colliderId, in RectTransform2D transform,
            float4 color, in ArenaHazard hazard)
        {
            if (!Enabled || _free == null || _free.Count == 0) return false;

            var slot = _free.Pop();
            var id = _idPool.Get();

            // The entry carries the FULL-STRENGTH colour and the fade length; what is drawn is that
            // colour with the fade applied, computed here for the birth frame and by the job for
            // every frame after it. Filling both in one place is what keeps a preset to placement
            // math - none of them mentions the fade at all.
            var entry = hazard;
            entry.Color = color;
            entry.FadeSeconds = _settings.fadeSeconds;

            var spawnColor = color;
            spawnColor.w *= MoveJob.Fade(entry.Age, entry.Life, entry.FadeSeconds);

            // Parented to the camera: a hazard then letterboxes and scales with the arena instead of
            // drifting off whatever the screen happens to be. The ColliderId is what makes it a hazard
            // rather than decoration - an inframe object with ShapeId.Null there is what every overlay
            // in the project passes.
            _builder.AddInframeShape(id, ObjectId.Camera, true, shapeId, colliderId, transform,
                spawnColor, ref _gameData.LevelState);

            _ids[slot] = id;
            _transforms[slot] = transform;
            _hazards[slot] = entry;
            Live++;
            return true;
        }

        /// <summary> Moves every hazard by <paramref name="deltaTime"/> and despawns the ones whose
        /// life ran out. </summary>
        public void Tick(float deltaTime)
        {
            if (!_ids.IsCreated) return;

            var job = new MoveJob
            {
                DeltaTime = deltaTime,
                Ids = _ids,
                Hazards = _hazards,
                Transforms = _transforms,
                RectInstances = _gameData.LevelState.Instances,
                ShapeInstances = _gameData.LevelState.ShapeInstances,
            };
            job.Schedule(_ids.Length, constants.jobInnerBatchCount).Complete();

            // Despawning is structural - it writes into LevelState and returns a pooled id - so it
            // stays on the main thread and out of the job, which only ages what it moves.
            for (var i = 0; i < _hazards.Length; i++)
            {
                var hazard = _hazards[i];
                if (!hazard.Alive || hazard.Age < hazard.Life) continue;

                Despawn(i);
            }
        }

        /// <summary> Removes every live hazard. Must run before the level they live in is disposed -
        /// DisposeLevel does not know about them, and returning their ids here is what keeps the id
        /// pool honest across a switch away and back. </summary>
        public void DespawnAll()
        {
            if (!_hazards.IsCreated) return;

            for (var i = 0; i < _hazards.Length; i++)
                if (_hazards[i].Alive)
                    Despawn(i);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Enabled = false;
            if (_ids.IsCreated) _ids.Dispose();
            if (_transforms.IsCreated) _transforms.Dispose();
            if (_hazards.IsCreated) _hazards.Dispose();
        }

        private void Despawn(int slot)
        {
            var hazard = _hazards[slot];
            hazard.Alive = false;
            _hazards[slot] = hazard;

            if (_gameData.LevelState.Initialized)
                _builder.RemoveInframeShape(_ids[slot], ref _gameData.LevelState);

            _idPool.Return(_ids[slot]);
            _ids[slot] = ObjectId.Null;
            _free.Push(slot);
            Live--;
        }

#if BH_USE_BURST
        [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast,
            OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
        private struct MoveJob : IJobParallelFor
        {
            [ReadOnly] public float DeltaTime;
            [ReadOnly] public NativeArray<ObjectId> Ids;

            public NativeArray<ArenaHazard> Hazards;
            public NativeArray<RectTransform2D> Transforms;

            [NativeDisableParallelForRestriction] public RectInstancesGroup RectInstances;
            [NativeDisableParallelForRestriction] public ShapeInstancesGroup ShapeInstances;

            public void Execute(int index)
            {
                var hazard = Hazards[index];
                if (!hazard.Alive) return;

                hazard.Age += DeltaTime;

                var transform = Transforms[index];
                transform.position += hazard.Velocity * DeltaTime;
                transform.rotation += hazard.AngularVelocity * DeltaTime;

                // Saturated rather than wrapped: a finished ramp is a hazard at its final size, which
                // is what lets a growing ring hold its size for the rest of its life instead of
                // snapping back to a point.
                var t = hazard.Life > 0f ? math.saturate(hazard.Age / hazard.Life) : 1f;
                transform.size = math.lerp(hazard.SizeStart, hazard.SizeEnd, t);

                var id = Ids[index];
                RectInstances.SetInframe(id, transform);

                // THE FADE IS COSMETIC AND THE HITBOX IS NOT. Only the alpha moves - a hazard is
                // lethal from the frame it is spawned to the frame it is despawned, including both
                // fades, because a collider that appeared a tenth of a second before it could be seen
                // would be exactly the unfair moment the whole arena is tuned against. It is short
                // enough that this is a look rather than a warning.
                var colour = hazard.Color;
                colour.w *= Fade(hazard.Age, hazard.Life, hazard.FadeSeconds);
                ShapeInstances.SetInframeColor(id, colour);

                Transforms[index] = transform;
                Hazards[index] = hazard;
            }

            /// <summary> 0 at birth and at death, 1 in between. Shared with the spawn path, so the
            /// frame a hazard is created on is already faded rather than flashing at full strength. </summary>
            internal static float Fade(float age, float life, float fade)
            {
                if (fade <= 0f) return 1f;

                var rising = math.saturate(age / fade);
                var falling = life > 0f ? math.saturate((life - age) / fade) : 1f;
                return math.min(rising, falling);
            }
        }
    }
}
