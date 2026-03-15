using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.VFX;

namespace Test
{
    [StructLayout(LayoutKind.Sequential)] // for HLSL compatibility
    [VFXType(VFXTypeAttribute.Usage.GraphicsBuffer)] // only for graphics buffer
    public struct TestCollisionValueData
    {
        // Yes, this is not an atomic and value in this int is not accurate and representative.
        // In real game this will be replaced to bool value (any collision in any effect at the time)
        public int CollisionCount;
    }
    
    [ExecuteAlways]
    public class TestParticleCollisionReader : MonoBehaviour //VFXOutputEventAbstractHandler
    {
        public VisualEffect visualEffect;
        public int outputCollisionCount;
        public bool testUseGetData = true;
        public bool useAsyncRequest = true;
        
        private static readonly int CollisionBuffer = Shader.PropertyToID("OutputCollisionBuffer");
        private GraphicsBuffer _collisionBuffer;
        
        private AsyncGPUReadbackRequest _readbackRequest;
        private bool _isReadingPending;
        
        private void Reset()
        {
            visualEffect = GetComponent<VisualEffect>();
        }
        private void OnEnable()
        {
            var startData = new TestCollisionValueData[1] { new() { CollisionCount = 0 } };
            outputCollisionCount = 0;
            _collisionBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, Marshal.SizeOf<TestCollisionValueData>());
            
            _collisionBuffer.SetData(startData);
            visualEffect.SetGraphicsBuffer(CollisionBuffer, _collisionBuffer);
            visualEffect.outputEventReceived += OnOutputEventReceived;
        }
        private void OnDisable()
        {
            visualEffect.outputEventReceived -= OnOutputEventReceived;
            _collisionBuffer.Release();
            _collisionBuffer = null;
        }

        private void Update()
        {
            if (testUseGetData)
            {
                if (useAsyncRequest)
                {
                    if (!_isReadingPending)
                    {
                        _readbackRequest = AsyncGPUReadback.Request(_collisionBuffer, 
                            Marshal.SizeOf<TestCollisionValueData>(), 0, OnCompleteReadback);
                        _isReadingPending = true;
                    }
                }
                else
                {
                    var outputData = new TestCollisionValueData[1];
                    _collisionBuffer.GetData(outputData);
                    outputCollisionCount = outputData[0].CollisionCount;
                }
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
                var data = request.GetData<TestCollisionValueData>();
                outputCollisionCount = data[0].CollisionCount;
            }
        }
        
        private void OnOutputEventReceived(VFXOutputEventArgs args)
        {
            Debug.Log(args.nameId);
            Debug.Log(args.eventAttribute);
        }
    }
}