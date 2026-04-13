using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.VFX;
using Random = UnityEngine.Random;

namespace Test
{
    public class TestParticlesBuffered : MonoBehaviour
    {
        public int ParticleCount = 50;
        public VisualEffect VisualEffect;
        
        public float ZCoefficient = -0.01f;
        public Vector2 BorderX = new(-1, 1);
        public Vector2 BorderY = new(-1, 1);
        
        private GraphicsBuffer _graphicsBuffer;
        private TestSpawnVFXPoint[] _spawnPoints;

        private static readonly int SpawnBufferProperty = Shader.PropertyToID("SpawnBuffer");
        private static readonly int SpawnCountProperty = Shader.PropertyToID("SpawnCount");
        
        private void OnEnable()
        {
            // Init
            var stride = Marshal.SizeOf<TestSpawnVFXPoint>();
            _graphicsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, ParticleCount, stride);
            VisualEffect.SetGraphicsBuffer(SpawnBufferProperty, _graphicsBuffer);
            
            // Spawn
            _spawnPoints = new TestSpawnVFXPoint[ParticleCount];
            for (var i = 0; i < ParticleCount; i++)
            {
                var x = Mathf.LerpUnclamped(BorderX.x, BorderX.y, Random.value);
                var y = Mathf.LerpUnclamped(BorderY.x, BorderY.y, Random.value);
                var z = i * ZCoefficient; // layers
                var position = new Vector3(x, y, z);
                _spawnPoints[i] = new TestSpawnVFXPoint {  Position = position };
            }
            
            _graphicsBuffer.SetData(_spawnPoints); // send state to buffer
            VisualEffect.SetInt(SpawnCountProperty, ParticleCount); // count of active elements
            VisualEffect.SendEvent("OnSpawn"); // Start it
        }
        private void OnDisable()
        {
            _graphicsBuffer.Release();
            _graphicsBuffer = null;
        }
    }
}