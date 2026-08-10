using BH.Core;
using BH.Core.Models.Groups;
using BH.Core.Models.Instances;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.GamePlayer;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Menu.Services
{
    public class BackgroundShapesService : BaseInframeService
    {
        private readonly Settings _settings;
        private readonly GameResources _resources;
        private readonly LevelStateBuilder _builder;
        private readonly InframeObjectIdPool _inframeObjectIdPool;
        
        private Unity.Mathematics.Random _random;
        private NativeArray<ObjectId> _ids;
        private NativeArray<RectTransform2D> _transforms;
        private NativeArray<Entry> _entries;
        
        public BackgroundShapesService(Settings settings, GameResources resources, GameData gameData,
            LevelPlayer player, LevelStateBuilder builder, InframeObjectIdPool inframeObjectIdPool) : base(gameData, player)
        {
            _settings = settings;
            _resources = resources;
            _builder = builder;
            _inframeObjectIdPool = inframeObjectIdPool;

            var seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
            _random = new Unity.Mathematics.Random(unchecked((uint)seed));
            _ids = new NativeArray<ObjectId>(_settings.length, Allocator.Persistent);
            _transforms = new NativeArray<RectTransform2D>(_settings.length, Allocator.Persistent);
            _entries = new NativeArray<Entry>(_settings.length, Allocator.Persistent);
        }
        public override void Dispose()
        {
            base.Dispose();
            
            _ids.Dispose();
            _transforms.Dispose();
            _entries.Dispose();
        }
        
        protected override void Create(ref LevelState levelState)
        {
            for (var i = 0; i < _settings.length; i++)
            {
                var id = _inframeObjectIdPool.Get();
                
                var entry = new Entry
                {
                    Speed = _random.NextFloat(_settings.boundsSpeed.x, _settings.boundsSpeed.y)
                };

                var textureId = _random.NextInt(TextureResourceId.MinGameDefinedValue,
                    TextureResourceId.MinGameDefinedValue + _resources.TexturePresetsCount);
                var textureResourceId = new TextureResourceId(textureId);
                
                var color1 = GenerateRandomColor();
                var color2 = GenerateRandomColor();
                var color3 = GenerateRandomColor();
                var color4 = GenerateRandomColor();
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
                
                _builder.AddInframeTexture(id, ObjectId.Camera, true,
                    textureResourceId, transform, colors, ref levelState);
                
                _ids[i] = id;
                _transforms[i] = transform;
                _entries[i] = entry;
            }
        }
        private float4 GenerateRandomColor()
        {
            var colorR1 = _random.NextFloat(_settings.boundsRbg.x, _settings.boundsRbg.y);
            var colorG1 = _random.NextFloat(_settings.boundsRbg.x, _settings.boundsRbg.y);
            var colorB1 = _random.NextFloat(_settings.boundsRbg.x, _settings.boundsRbg.y);
            var colorA1 = _random.NextFloat(_settings.boundsA.x, _settings.boundsA.y);
            return new float4(colorR1, colorG1, colorB1, colorA1);
        }

        protected override void Destroy(ref LevelState levelState)
        {
            for (var i = 0; i < _settings.length; i++)
            {
                var id = _ids[i];
                _builder.RemoveInframeTexture(id, ref levelState);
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
            job.Schedule(_settings.length, constants.jobInnerBatchCount).Complete();
        }
        
#if BH_USE_BURST
        [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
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
            public int length = 32;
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