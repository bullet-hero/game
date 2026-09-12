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

        // Whether the shapes are currently IN the level state, which is not the same question as
        // whether this object exists: MenuBackgroundService switches the field off when another mode
        // is picked and hands the same instance back when it is picked again. It also makes
        // Create/Destroy idempotent, which they have to be now that the scope's own teardown can
        // arrive after a Deactivate that already emptied the field - a second Destroy would return
        // pooled ObjectIds that were returned once already.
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

            // The menu loads no level, so PlayerService's preallocation never runs here and the
            // pools would otherwise discover this background one frame after it exists - a
            // reallocation plus a "grown mid-playback" warning on every entry into the menu, for a
            // count that is known exactly before the first shape is created. Effects, texts and
            // tracks ask for nothing: Resolve clamps up to Recommended and EnsureCapacity only ever
            // grows, so a zero here can never shrink a pool.
            Player.EnsureCapacity(new FrameCapacities(FrameIndex.Reserved + _settings.Total,
                _settings.lengthOpaque, _settings.lengthTransparent, 0, 0, 0));

            // Which half a shape lands in is decided here and nowhere else - an inframe object has
            // no ShapeObject for ShapeShaderResolver to read, so the verdict is asserted rather
            // than resolved.
            //
            // Interleaved rather than "the first lengthOpaque of them", because the layer is the
            // loop index: a contiguous split would put every opaque shape in front of every
            // transparent one, which is the single most favourable order early-Z can get and
            // measures nothing a real level would reproduce. Knuth's selection sampling gives the
            // interleave while still ending on exactly lengthOpaque opaque shapes - the running
            // quotient is the probability that the next shape has to be one of the ones left.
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

                // A random SHAPE, drawn bare. The background used to pick a random atlas cell and
                // draw it on a quad, which measured the wrong thing once geometry became real: the
                // stress this scene exists to produce is fragment overdraw, and a quad's transparent
                // padding is exactly what the shape path removes. Picking the shape keeps the scene
                // representative of what a level now costs.
                //
                // A missing library is not an error to throw on: the shapes are GENERATED output
                // (Core/Editor/Shapes/ShapePresetGenerator), so a freshly cloned project has none
                // until somebody presses Generate, and a menu that cannot open is a bad way to
                // learn that. A Null id draws nothing, which is visible and harmless.
                var presets = _resources.ShapePresets;
                var shapeId = presets != null && presets.Count > 0
                    ? presets.Entries[_random.NextInt(0, presets.Count)].ShapeId
                    : ShapeId.Null;

                // Alpha 1 on the opaque half, and not as decoration: an opaque material has no
                // blending, so an authored alpha below 1 would be silently ignored and the shape
                // would draw solid anyway. Writing the alpha it actually renders with keeps the
                // stored colour honest - and keeps the two halves comparable when the ratio moves.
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
            // Split rather than one count, because the two halves exercise different render paths
            // (see GamePlayer's CLAUDE.md, "The opaque/transparent split") and this background is
            // the project's standing overdraw stress scene - the one place the ratio is worth
            // dialing by hand instead of resolving per object.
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