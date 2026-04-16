using System;
using BH.Player.Jobs;
using BH.Player.Models;
using BH.Player.Utils;
using BH.Shared.Collections;
using Core.Extensions;
using Core.Services;
using Core.Utils;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.VFX;
using Object = UnityEngine.Object;

namespace BH.Player.Renderers
{
    public class EffectsRenderer : IDisposable
    {
        private readonly int _count;
        
        private readonly VisualEffect[] _effects;
        private NativeArray<TransformHandle> _transforms;
        private NativeArray<FixedBitArray64> _masks;

        private readonly TextureRegistry _textureRegistry;
        private readonly EffectPropertyPool<AnimationCurve> _curvePool;
        private readonly EffectPropertyPool<Gradient> _gradientPool;
        
        public EffectsRenderer(LevelPlayerSettings settings, TextureRegistry textureRegistry)
        {
            _textureRegistry = textureRegistry;
            _count = settings.FrameStateSettings.MaxFrameInstances;
            var prefab = settings.UniversalVFX;
            
            _effects = new VisualEffect[_count];
            _transforms = new NativeArray<TransformHandle>(_count, Allocator.Persistent);
            _masks = new NativeArray<FixedBitArray64>(_count, Allocator.Persistent);

            _curvePool = new EffectPropertyPool<AnimationCurve>(StateValuesExtensions.CreateDefaultCurve);
            _gradientPool = new EffectPropertyPool<Gradient>(StateValuesExtensions.CreateDefaultGradient);
            
            var root = new GameObject("Effects").transform;
            for (var i = 0; i < _count; i++)
            {
                var effect = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, root);
                
                _effects[i] = effect;
                _transforms[i] = effect.transformHandle;
            }
        }
        public void Dispose()
        {
            _transforms.Dispose();
            _masks.Dispose();
        }
        
        public void Render(ref LevelFrameState state)
        {
            RenderTransforms(ref state);

            for (var effectIndex = 0; effectIndex < state.FrameIds.EffectInstanceCount; effectIndex++)
            {
                // var index = state.FrameIds.EffectIndex2Index[effectIndex];
                var effectData = state.FrameEffectInstances.EffectsData[effectIndex];
                var prevMask = _masks[effectIndex];
                var nextMask = state.FrameEffectInstances.EffectMasks[effectIndex];

                var enableMask = nextMask & ~prevMask;
                var disableMask = prevMask & ~nextMask;
                ResetOverrides(effectIndex, disableMask);
                SetOverrides(effectIndex, ref effectData, enableMask);
            }
        }
        
        private void RenderTransforms(ref LevelFrameState state)
        {
            var job = new RenderEffectInstancesJob
            {
                IdsFrame = state.FrameIds,
                InstancesFrame = state.FrameInstances,
                Transforms = _transforms,
            };
            job.Schedule(state.FrameIds.EffectInstanceCount, 32).Complete();
        }
        
        public void SetOverrides(int effectIndex, ref UniversalVFXData effectData, FixedBitArray64 enableMask)
        {
            var effect = _effects[effectIndex];
            var enumerator = enableMask.GetEnumerator();
            
            while (enumerator.MoveNext())
            {
                if (!enumerator.CurrentBit) continue;
                effect.SetEffect(ref effectData, effectIndex, enumerator.CurrentIndex, 
                    _textureRegistry, _curvePool, _gradientPool);
            }
        }
        public void ResetOverrides(int effectIndex, FixedBitArray64 disableMask)
        {
            var effect = _effects[effectIndex];
            var enumerator = disableMask.GetEnumerator();
            
            while (enumerator.MoveNext())
            {
                if (!enumerator.CurrentBit) continue;
                var userProperty = EffectShaderStatic.UserProperties[enumerator.CurrentIndex];
                effect.ResetOverride(userProperty.ShaderID);
            }
        }
        
        public void ClearOverrides(int effectIndex)
        {
            var mask = _masks[effectIndex];
            var effect = _effects[effectIndex];
            var enumerator = mask.GetEnumerator();
            
            while (enumerator.MoveNext())
            {
                if (!enumerator.CurrentBit) continue;
                var userProperty = EffectShaderStatic.UserProperties[enumerator.CurrentIndex];
                effect.ResetOverride(userProperty.ShaderID);
            }
            
            _masks[effectIndex] = new FixedBitArray64();
        }
    }
}