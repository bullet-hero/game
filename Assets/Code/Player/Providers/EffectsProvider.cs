using System;
using System.Runtime.InteropServices;
using BH.Player.Jobs;
using BH.Player.Models.Effects;
using BH.Player.Utils;
using BH.Shared.Collections;
using Core.Extensions;
using Core.Services;
using Core.Utils;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Jobs;
using UnityEngine.Rendering;
using UnityEngine.VFX;
using Object = UnityEngine.Object;
using BHObject = BHSDK.Models.Objects.Object;

namespace BH.Player.Providers
{
    public class EffectsProvider : IDisposable
    {
        private readonly TextureRegistry _textureRegistry;
        private readonly VisualEffect[] _effects;
        private NativeArray<int> _effectIds;
        private NativeArray<EffectTimeData> _timeData;
        private NativeArray<FixedBitArray64> _masks;
        private NativeArray<EffectCommandBuffer> _commandBuffers;
        private NativeArray<TransformHandle> _transforms;
        private TransformAccessArray _activeTransforms;

        private readonly EffectPropertyPool<AnimationCurve> _curvePool;
        private readonly EffectPropertyPool<Gradient> _gradientPool;
        
        private readonly Transform _root;
        private readonly GraphicsBuffer _collisionBuffer;
        private readonly GraphicsBuffer _collisionShapeBuffer;
        private int _outputCollisionCount;
        private bool _isReadingPendingCollision;
        private int _currentCount;
        
        public EffectsProvider(LevelPlayerSettings settings, TextureRegistry textureRegistry)
        {
            _textureRegistry = textureRegistry;
            var maxCount = settings.FrameStateSettings.MaxFrameInstances;
            var prefab = settings.UniversalVFX;
            
            _effects = new VisualEffect[maxCount];
            _effectIds = new NativeArray<int>(maxCount, Allocator.Persistent);
            _timeData = new NativeArray<EffectTimeData>(maxCount, Allocator.Persistent);
            _masks = new NativeArray<FixedBitArray64>(maxCount, Allocator.Persistent);
            _commandBuffers = new NativeArray<EffectCommandBuffer>(maxCount, Allocator.Persistent);
            _transforms = new NativeArray<TransformHandle>(maxCount, Allocator.Persistent);
            _activeTransforms = new TransformAccessArray(maxCount);
            
            _collisionBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, Marshal.SizeOf<EffectCollisionData>());
            _collisionShapeBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, Marshal.SizeOf<EffectCollisionShapeData>());
            ResetCollisionBuffer();
            ResetCollisionShape();

            _curvePool = new EffectPropertyPool<AnimationCurve>(StateValuesExtensions.CreateDefaultCurve);
            _gradientPool = new EffectPropertyPool<Gradient>(StateValuesExtensions.CreateDefaultGradient);
            
            _root = new GameObject("Effects").transform;
            for (var effectIndex = 0; effectIndex < maxCount; effectIndex++)
            {
                var effect = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, _root);
                
                Construct(effect);
                _effects[effectIndex] = effect;
                _timeData[effectIndex] = new EffectTimeData(settings.TargetDeltaTime, settings.MaxScrubTime);
                _transforms[effectIndex] = effect.transformHandle;
            }
        }
        public void Dispose()
        {
            _effectIds.Dispose();
            _timeData.Dispose();
            _masks.Dispose();
            _commandBuffers.Dispose();
            _transforms.Dispose();
            _activeTransforms.Dispose();
            _collisionBuffer.Dispose();
            _collisionShapeBuffer.Dispose();
            if (_root) Object.Destroy(_root.gameObject);
        }
        
        public void Apply(ref LevelFrameState state)
        {
            SetEffectsActive(state.FrameIds.EffectInstanceCount);
            RenderTransformsJob(ref state);
            UpdateProperties(ref state);
            
            PreSimulateJob(ref state);
            Simulate();
            // SimulateDebug(ref state);
            
            UpdateCollisionBuffer();
            
            // TODO known issues with effects
            // TODO 1. Test pivots, still can't figure out how they works
        }
        
        // Steps
        
        private void SetEffectsActive(int count)
        {
            if (_currentCount < count) // to enable
            {
                for (var effectIndex = _currentCount; effectIndex < count; effectIndex++)
                {
                    Enable(effectIndex);
                    _activeTransforms.Add(_transforms[effectIndex]);
                }
            }
            else if (_currentCount > count) // to disable
            {
                for (var effectIndex = _currentCount - 1; effectIndex >= count; effectIndex--)
                {
                    _activeTransforms.RemoveAtSwapBack(effectIndex);
                    Disable(effectIndex);
                }
            }
            _currentCount = count;
        }
        private void RenderTransformsJob(ref LevelFrameState state)
        {
            var job = new RenderEffectTransformsJob
            {
                IdsFrame = state.FrameIds,
                InstancesFrame = state.FrameInstances,
            };
            job.Schedule(_activeTransforms).Complete();
        }
        private void UpdateProperties(ref LevelFrameState state)
        {
            for (var effectIndex = 0; effectIndex < _currentCount; effectIndex++)
            {
                var index = state.FrameIds.EffectIndex2Index[effectIndex];
                var id = state.FrameIds.Ids[index];
                var effectId = _effectIds[effectIndex];
                
                // Process effect only if id is changed.
                // Effect properties doesn't need to update every frame, only once.
                // Case 1: effectId = UndefinedResourceId, in previous frame it was disabled
                // Case 2: effectId = some another id, in previous frame it was active different properties 
                if (effectId == id) return;
                _effectIds[effectIndex] = id;
                
                var effect = _effects[effectIndex];
                var properties = state.FrameEffectInstances.EffectProperties[effectIndex];
                
                var prevMask = _masks[effectIndex];
                var nextMask = properties.Mask;
                // enableMask is nextMask, because active PrevValue and active NextValue may be different
                var disableMask = prevMask & ~nextMask;
                
                ResetOverrides(effect, effectIndex, disableMask);
                SetOverrides(effect, effectIndex, ref properties, nextMask);
                _masks[effectIndex] = nextMask;
            }
        }
        private void PreSimulateJob(ref LevelFrameState state)
        {
            var job = new RenderEffectSimulateJob
            {
                TimeData = _timeData,
                EffectData = state.FrameEffectInstances.EffectData,
                CommandBuffers = _commandBuffers,
            };
            job.Schedule(_currentCount, 32).Complete();
        }
        private void Simulate()
        {
            for (var effectIndex = 0; effectIndex < _currentCount; effectIndex++)
            {
                var effect = _effects[effectIndex];
                var effectBuffer = _commandBuffers[effectIndex];
                effectBuffer.Playback(effect);
            }
        }
        private void SimulateDebug(ref LevelFrameState state)
        {
            for (var effectIndex = 0; effectIndex < _currentCount; effectIndex++)
            {
                var effect = _effects[effectIndex];
                var timeData = _timeData[effectIndex];
                var frameData = state.FrameEffectInstances.EffectData[effectIndex];

                var effectBuffer = new EffectCommandBuffer();
                timeData.WriteSimulate(ref frameData, ref effectBuffer);
                _timeData[effectIndex] = timeData;
                effectBuffer.Playback(effect);
            }
        }
        
        // Utils
        
        private void SetOverrides(VisualEffect effect, int effectIndex, ref EffectProperties properties, FixedBitArray64 enableMask)
        {
            if (enableMask.None()) return;
            var enumerator = enableMask.GetEnumerator();
            
            while (enumerator.MoveNext())
            {
                if (!enumerator.CurrentBit) continue;
                effect.SetEffect(ref properties, effectIndex, enumerator.CurrentIndex, 
                    _textureRegistry, _curvePool, _gradientPool);
            }
        }
        private void ResetOverrides(VisualEffect effect, int effectIndex, FixedBitArray64 disableMask)
        {
            if (disableMask.None()) return;
            var enumerator = disableMask.GetEnumerator();
            
            while (enumerator.MoveNext())
            {
                if (!enumerator.CurrentBit) continue;
                effect.ResetEffect(effectIndex, enumerator.CurrentIndex, _curvePool, _gradientPool);
            }
        }
        private void ClearOverrides(int effectIndex)
        {
            var mask = _masks[effectIndex];
            var effect = _effects[effectIndex];
            var enumerator = mask.GetEnumerator();
            
            while (enumerator.MoveNext())
            {
                if (!enumerator.CurrentBit) continue;
                effect.ResetEffect(effectIndex, enumerator.CurrentIndex, _curvePool, _gradientPool);
            }
            _masks[effectIndex] = new FixedBitArray64();
        }
        
        // Collision

        public void UpdateCollisionBuffer()
        {
            if (!_isReadingPendingCollision)
            {
                AsyncGPUReadback.Request(_collisionBuffer, Marshal.SizeOf<EffectCollisionData>(), 0, OnCompleteReadback);
                _isReadingPendingCollision = true;
            }
        }
        private void OnCompleteReadback(AsyncGPUReadbackRequest request)
        {
            if (request.hasError)
            {
                Debug.LogError($"Has error with effect collision");
            }
            else if (request.done)
            {
                var arrayBuffer = request.GetData<EffectCollisionData>();
                _outputCollisionCount = arrayBuffer[0].CollisionCount;
                // Debug.Log($"Collision effect count: {_outputCollisionCount}");
            }
            _isReadingPendingCollision = false;
        }
        public void ResetCollisionBuffer()
        {
            var startData = new EffectCollisionData[] { new() { CollisionCount = 0 } };
            _outputCollisionCount = 0;
            _collisionBuffer.SetData(startData);
        }
        public void UpdateCollisionShape(Vector2 position, float rotation, Vector2 scale)
        {
            var shapeData = new EffectCollisionShapeData[]
            {
                new()
                {
                    ShapePosition = position,
                    ShapeRotation = rotation,
                    ShapeScale = scale,
                    HasCollision = 1,
                }
            };
            _collisionShapeBuffer.SetData(shapeData);
        }
        public void ResetCollisionShape()
        {
            var shapeData = new EffectCollisionShapeData[]
            {
                new()
                {
                    ShapePosition = new Vector2(0f, 0f),
                    ShapeRotation = 0f,
                    ShapeScale = new Vector2(1f, 1f),
                    HasCollision = 0,
                }
            };
            _collisionShapeBuffer.SetData(shapeData);
        }
        
        // Effect

        private void Enable(int effectIndex)
        {
            var effect = _effects[effectIndex];
            effect.enabled = true;
            effect.Reinit();
        }
        private void Disable(int effectIndex)
        {
            var timeData = _timeData[effectIndex];
            timeData.Reset();
            _timeData[effectIndex] = timeData;
            _effectIds[effectIndex] = BHObject.UndefinedId;
            
            var effect = _effects[effectIndex];
            effect.enabled = false;
        }
        private void Construct(VisualEffect effect)
        {
            effect.pause = true;
            effect.enabled = false;
            effect.SetGraphicsBuffer(EffectGameStatic.OutputCollisionBuffer, _collisionBuffer);
            effect.SetGraphicsBuffer(EffectGameStatic.CollisionShapeBuffer, _collisionShapeBuffer);
        }
    }
}