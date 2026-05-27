using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

namespace Test
{
    public class TestTransforms : MonoBehaviour
    {
        public RectTransform2D[] transforms = new RectTransform2D[3];
        public RectTransform[] _rectTransforms = new RectTransform[3];
        public float4 color = new(1, 1, 1, 0.4f);
        public Mesh mesh;
        public Material material;
        public bool update = true;
        
        private bool _initialized;
        private EntityManager _entityManager;
        private NativeArray<Entity> _entities;
        
        public int EntityCount => transforms.Length;

        private void OnEnable()
        {
            _entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
            
            var prototype = CreatePrototypeEntity(_entityManager);
            _entities = _entityManager.Instantiate(prototype, EntityCount, Allocator.Persistent);
            _entityManager.DestroyEntity(prototype);
            
            for (var index = 0; index < EntityCount; index++)
            {
                _entityManager.SetName(_entities[index], new FixedString64Bytes($"TestTransform_{index}"));
            }
            
            _initialized = true;
        }
        private void Update()
        {
            if (!_initialized) return;
            if (!update) return;
            
            for (var index = 0; index < EntityCount; index++)
            {
                var entity = _entities[index];
                
                var rectTransform = transforms[0];
                for (var i = 1; i <= index; i++)
                {
                    var parent = rectTransform;
                    rectTransform = transforms[i];
                    rectTransform.Apply(parent);
                }

                var matrix = rectTransform.GetRootMatrix();
                
                _entityManager.SetComponentData(entity, new LocalToWorld { Value = matrix });
            }
            
            for (var i = 0; i < transforms.Length; i++)
            {
                transforms[i].ApplyTo(_rectTransforms[i]);
            }
        }
        private void OnDisable()
        {
            _initialized = false;
            if (World.DefaultGameObjectInjectionWorld != null)
                _entityManager.DestroyEntity(_entities);
            _entities.Dispose();
        }

        private Entity CreatePrototypeEntity(EntityManager entityManager)
        {
            var desc = new RenderMeshDescription(ShadowCastingMode.Off);
            var renderMeshArray = new RenderMeshArray(new[] { material }, new[] { mesh });

            // material change (material from registered batchMaterialId.value) (can't direct change texture)
            var materialMeshInfo = MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0);

            var prototype = entityManager.CreateEntity();

            RenderMeshUtility.AddComponents(prototype, entityManager, desc, renderMeshArray, materialMeshInfo);
            entityManager.AddComponentData(prototype, new LocalToWorld { Value = float4x4.identity }); // pos, rot, sca
            entityManager.AddComponentData(prototype, new URPMaterialPropertyBaseColor { Value = color }); // clr
            
            return prototype;
        }
    }
}