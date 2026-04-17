using System.Runtime.InteropServices;
using BH.Player.Models;
using BH.Player.Models.Effects;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.VFX;

namespace Test
{
    public class TestParticleCollisionReaders : MonoBehaviour
    {
        public int VFXCount = 50;
        public VisualEffect PrefabVFX;
        
        public float ZCoefficient = -0.01f;
        public Vector2 BorderX = new(-1, 1);
        public Vector2 BorderY = new(-1, 1);

        private VisualEffect[] PrefabVFXArray;
        public int outputCollisionCount;
        
        private static readonly int CollisionBuffer = Shader.PropertyToID("OutputCollisionBuffer");
        private GraphicsBuffer _collisionBuffer;
        private bool _isReadingPending;
        
        private void OnEnable()
        {
            var startData = new EffectCollisionData[1] { new() { CollisionCount = 0 } };
            outputCollisionCount = 0;
            _collisionBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, Marshal.SizeOf<EffectCollisionData>());
            _collisionBuffer.SetData(startData);
            
            PrefabVFXArray = new VisualEffect[VFXCount];
            for (var i = 0; i < VFXCount; i++)
            {
                var x = Mathf.LerpUnclamped(BorderX.x, BorderX.y, Random.value);
                var y = Mathf.LerpUnclamped(BorderY.x, BorderY.y, Random.value);
                var z = i * ZCoefficient; // layers
                var position = new Vector3(x, y, z);
                var visualEffect = Instantiate(PrefabVFX, position, Quaternion.identity, transform);
                visualEffect.SetGraphicsBuffer(CollisionBuffer, _collisionBuffer);
                PrefabVFXArray[i] = visualEffect;
            }
        }
        private void OnDisable()
        {
            foreach (var vfx in PrefabVFXArray)
                Destroy(vfx.gameObject);
            PrefabVFXArray = null;
            
            _collisionBuffer.Release();
            _collisionBuffer = null;
        }
        
        private void Update()
        {
            if (!_isReadingPending)
            {
                AsyncGPUReadback.Request(_collisionBuffer, Marshal.SizeOf<EffectCollisionData>(), 0, OnCompleteReadback);
                _isReadingPending = true;
            }
        }
        private void OnCompleteReadback(AsyncGPUReadbackRequest request)
        {
            _isReadingPending = false;
        
            if (request.hasError)
            {
                Debug.LogError($"Has error");
                return;
            }
            if (request.done)
            {
                var data = request.GetData<EffectCollisionData>();
                outputCollisionCount = data[0].CollisionCount;
            }
        }
    }
}