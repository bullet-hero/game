using System;
using BH.Player.Utils;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.VFX;
using Object = UnityEngine.Object;

namespace BH.Player.Renderers
{
    public class EffectsRenderer : IDisposable
    {
        private readonly int _entityCount;
        private readonly World _world;
        private EntityManager _entityManager;
        
        private GameObject[] _objects;
        private NativeArray<Entity> _entities;

        private VisualEffect _prefab;

        public EffectsRenderer(LevelPlayerSettings settings)
        {
            _entityCount = settings.FrameStateSettings.MaxFrameInstances;
            _world = World.DefaultGameObjectInjectionWorld;
            _entityManager = _world.EntityManager;
            
            _prefab = settings.UniversalVFX;
            CreateEffects();
        }
        public void Dispose()
        {
            if (_world.IsCreated)
            {
                // _world.DestroySystem(_systemHandle);
                _entityManager.DestroyEntity(_entities);
            }
            _entities.Dispose();
        }


        public void Render(ref LevelFrameState state)
        {
            // TODO try make update transform applied to effect (TransformHandle)
            // https://discussions.unity.com/t/how-to-access-gameobject-and-its-components-from-an-ecs-systems/347820
        }
        
        private void CreateEffects()
        {
            var prototypeEntity = CreatePrototypeEntity();
            
            _objects = new GameObject[_entityCount];
            _entities = _entityManager.Instantiate(prototypeEntity, _entityCount, Allocator.Persistent);
            
#if DEBUG
            for (var i = 0; i < _entityCount; i++)
                _entityManager.SetName(_entities[i], NameUtils.GetEffectName(i));
#endif
            
            _entityManager.DestroyEntity(prototypeEntity);
        }
        
        private Entity CreatePrototypeEntity()
        {
            var prototype = _entityManager.CreateEntity();
            var prototypeObject = Object.Instantiate(_prefab);
            
            _entityManager.AddComponentData(prototype, new LocalTransform
                { Position = float3.zero, Rotation = quaternion.identity, Scale = 1f });
            _entityManager.AddComponentData(prototype, new LocalToWorld { Value = float4x4.identity });
            _entityManager.AddComponentObject(prototype, prototypeObject);
            
            return prototype;
        }
    }
}