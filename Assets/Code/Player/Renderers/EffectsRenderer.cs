using System;
using BH.Player.Jobs;
using BH.Player.Models;
using BH.Shared.Collections;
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

        private Transform _root;
        private VisualEffect[] _effects;
        private NativeArray<TransformHandle> _transforms;
        private NativeArray<FixedBitArray64> _masks;

        private readonly VisualEffect _prefab;

        public EffectsRenderer(LevelPlayerSettings settings)
        {
            _count = settings.FrameStateSettings.MaxFrameInstances;
            _prefab = settings.UniversalVFX;
            
            _effects = new VisualEffect[_count];
            _transforms = new NativeArray<TransformHandle>(_count, Allocator.Persistent);
            _masks = new NativeArray<FixedBitArray64>(_count, Allocator.Persistent);
            
            CreateEffects();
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
                var index = state.FrameIds.EffectIndex2Index[effectIndex];
                var data = state.FrameEffectInstances.EffectsData;
                var mask = state.FrameEffectInstances.EffectMasks[effectIndex];
                
            }
        }

        private void SetActive()
        {
            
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

        private void SetEnable(VisualEffect effect, UniversalVFXData data)
        {
            
        }
        private void SetDisable(VisualEffect effect)
        {
            
        }

        public void SetOverride(int effectIndex, UniversalVFXProperty property)
        {
            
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
        
        private void CreateEffects()
        {
            _root = new GameObject("Effects").transform;
            for (var i = 0; i < _count; i++)
            {
                var effect = Object.Instantiate(_prefab, Vector3.zero, Quaternion.identity, _root);
                
                _effects[i] = effect;
                _transforms[i] = effect.transformHandle;
            }
        }
    }
}