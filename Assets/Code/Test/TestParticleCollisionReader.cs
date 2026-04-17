using System;
using System.Runtime.InteropServices;
using BH.Player.Models;
using BH.Player.Models.Effects;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.VFX;

namespace Test
{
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
            var startData = new EffectCollisionData[1] { new() { CollisionCount = 0 } };
            outputCollisionCount = 0;
            _collisionBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, Marshal.SizeOf<EffectCollisionData>());
            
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
                            Marshal.SizeOf<EffectCollisionData>(), 0, OnCompleteReadback);
                        _isReadingPending = true;
                    }
                }
                else
                {
                    var outputData = new EffectCollisionData[1];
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
                var data = request.GetData<EffectCollisionData>();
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