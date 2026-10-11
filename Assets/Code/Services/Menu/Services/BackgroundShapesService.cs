using BH.Core;
using BH.Core.Models.Groups;
using BH.Core.Models.Instances;
using BH.Core.Models.Primitives;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Menu.Services
{
    public class BackgroundShapesService : BaseInframeService, IMenuBackground
    {
        private readonly Settings _settings;
        private readonly GameResources _resources;
        private readonly LevelStateBuilder _builder;
        private readonly InframeObjectIdPool _inframeObjectIdPool;

        private Unity.Mathematics.Random _random;
        private NativeArray<ObjectId> _ids;
        private NativeArray<RectTransform2D> _transforms;
        private NativeArray<Entry> _entries;

        // Whether the shapes are IN the level state, which is not whether this object exists: Create and
        // Destroy must be idempotent, or a second Destroy returns pooled ObjectIds twice.
        private bool _active;

        public BackgroundShapesService(Settings settings, GameResources resources, GameData gameData,
            LevelPlayer player, LevelStateBuilder builder, InframeObjectIdPool inframeObjectIdPool) : base(gameData,
            player)
        {
            _settings = settings;
            _resources = resources;
            _builder = builder;
            _inframeObjectIdPool = inframeObjectIdPool;

            var seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
            _random = new Unity.Mathematics.Random(unchecked((uint)seed));
            _ids = new NativeArray<ObjectId>(_settings.Total, Allocator.Persistent);
            _transforms = new NativeArray<RectTransform2D>(_settings.Total, Allocator.Persistent);
            _entries = new NativeArray<Entry>(_settings.Total, Allocator.Persistent);
        }

        /// <summary> Fills the field. See <see cref="IMenuBackground"/>. </summary>
        public void Activate() => Create(ref GameData.LevelState);

        /// <summary> Empties it again, keeping every buffer this already took. </summary>
        public void Deactivate()
        {
            if (!GameData.LevelState.Initialized) return;
            Destroy(ref GameData.LevelState);
        }

        public override void Dispose()
        {
            base.Dispose();

            // Guarded rather than trusted: the scope disposes this after MenuBackgroundService
            // already has, and a NativeArray disposed twice throws.
            if (_ids.IsCreated) _ids.Dispose();
            if (_transforms.IsCreated) _transforms.Dispose();
            if (_entries.IsCreated) _entries.Dispose();
        }

        protected override void Create(ref LevelState levelState)
        {
            if (_active) return;
            _active = true;

            // The menu loads no level, so no preallocation runs: ask for the exact count up front. Zero
            // for the rest is safe, EnsureCapacity only ever grows.
            Player.EnsureCapacity(new FrameCapacities(FrameIndex.Reserved + _settings.Total,
                _settings.lengthOpaque, _settings.lengthTransparent, 0, 0, 0));

            // Which half a shape lands in is decided here (an inframe object has no ShapeObject to resolve).
            // Interleaved, not contiguous, via Knuth's selection sampling: the layer is the loop index, and a
            // block split is the most favourable early-Z order. Docs/Issues/MENU_BACKGROUND_HISTORY.md
            var remainingOpaque = _settings.lengthOpaque;

            for (var i = 0; i < _settings.Total; i++)
            {
                var remainingTotal = _settings.Total - i;
                var opaque = _random.NextFloat() * remainingTotal < remainingOpaque;
                if (opaque) remainingOpaque--;

                var id = _inframeObjectIdPool.Get();

                var entry = new Entry
                {
                    Speed = _random.NextFloat(_settings.boundsSpeed.x, _settings.boundsSpeed.y)
                };

                // A random SHAPE, drawn bare: a quad's transparent padding is what the shape path removes.
                // A missing library is not an error: the shapes are GENERATED, and a Null id draws nothing.
                var presets = _resources.ShapePresets;
                var shapeId = presets != null && presets.Count > 0
                    ? presets.Entries[_random.NextInt(0, presets.Count)].ShapeId
                    : ShapeId.Null;

                // Alpha 1 on the opaque half: an opaque material ignores alpha, so store what it renders.
                var color1 = GenerateRandomColor(opaque);
                var color2 = GenerateRandomColor(opaque);
                var color3 = GenerateRandomColor(opaque);
                var color4 = GenerateRandomColor(opaque);
                var colors = new float4x4(color1, color2, color3, color4);

                var layer = i * ValueRules.LayerCoefficient;
                var rotation = _random.NextFloat(-math.PI, math.PI);
                var anchorX = _random.NextFloat(0f, 1f);
                var anchorY = _random.NextFloat(0f, 1f);
                var anchor = new float2(anchorX, anchorY);
                // var pivotX = _random.NextFloat(0f, 1f);
                // var pivotY = _random.NextFloat(0f, 1f);
                // var pivot = new float2(pivotX, pivotY);
                var size = _random.NextFloat(_settings.boundsSize.x, _settings.boundsSize.y);
                var transform = new RectTransform2D(defaults.position,
                    layer, rotation, size, defaults.scale, anchor, anchor, defaults.pivot);

                _builder.AddInframeShape(id, ObjectId.Camera, true,
                    shapeId, ShapeId.Null, transform, colors, ref levelState, opaque: opaque);

                _ids[i] = id;
                _transforms[i] = transform;
                _entries[i] = entry;
            }
        }

        private float4 GenerateRandomColor(bool opaque)
        {
            var colorR1 = _random.NextFloat(_settings.boundsRbg.x, _settings.boundsRbg.y);
            var colorG1 = _random.NextFloat(_settings.boundsRbg.x, _settings.boundsRbg.y);
            var colorB1 = _random.NextFloat(_settings.boundsRbg.x, _settings.boundsRbg.y);
            var colorA1 = opaque ? 1f : _random.NextFloat(_settings.boundsA.x, _settings.boundsA.y);
            return new float4(colorR1, colorG1, colorB1, colorA1);
        }

        protected override void Destroy(ref LevelState levelState)
        {
            if (!_active) return;
            _active = false;

            for (var i = 0; i < _settings.Total; i++)
            {
                var id = _ids[i];
                _builder.RemoveInframeShape(id, ref levelState);
                _inframeObjectIdPool.Return(id);
            }
        }

        protected override void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var job = new Job()
            {
                DeltaTime = Time.deltaTime,
                Ids = _ids,
                Entries = _entries,
                Transforms = _transforms,
                rectInstances = levelState.Instances,
            };
            job.Schedule(_settings.Total, constants.jobInnerBatchCount).Complete();
        }

#if BH_USE_BURST
        [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor =
 Unity.Burst.OptimizeFor.Performance)]
#endif
        private struct Job : IJobParallelFor
        {
            [ReadOnly] public float DeltaTime;

            [ReadOnly] public NativeArray<ObjectId> Ids;
            [ReadOnly] public NativeArray<Entry> Entries;
            public NativeArray<RectTransform2D> Transforms;

            [NativeDisableParallelForRestriction] public RectInstancesGroup rectInstances;

            public void Execute(int index)
            {
                var id = Ids[index];
                var transform = Transforms[index];
                var entry = Entries[index];

                transform.rotation += entry.Speed * DeltaTime;
                rectInstances.SetInframe(id, transform);
                Transforms[index] = transform;
            }
        }

        [System.Serializable]
        public class Settings
        {
            // Split because the halves exercise different render paths (SHAPE_RENDERING.md), and this is
            // the standing overdraw stress scene, where the ratio is worth dialing by hand.
            public int lengthOpaque = 700;
            public int lengthTransparent = 300;
            public int Total => lengthOpaque + lengthTransparent;

            public float2 boundsRbg = new(0.5f, 1f);
            public float2 boundsA = new(0.1f, 0.5f);
            public float2 boundsSize = new(0.5f, 2f);
            public float2 boundsSpeed = new(-1f, 1f);
        }

        private struct Entry
        {
            public float Speed;
        }
    }
}