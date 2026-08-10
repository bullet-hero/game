using System;
using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Services.Registries;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Effects;
using BH.GamePlayer.Utils;
using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Primitives;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Jobs;
using UnityEngine.VFX;
using Object = UnityEngine.Object;

namespace BH.GamePlayer.Providers
{
    public class EffectsProvider : IDisposable
    {
        private readonly VisualEffectAsset[] _effectAssets;
        private readonly TextureRegistry _textureRegistry;
        private readonly VisualEffect _prefab;
        private readonly EffectTimeData _defaultTimeData;
        private VisualEffect[] _effects;
        private NativeArray<int> _effectIndexes;
        private NativeArray<ObjectId> _effectIds;
        private NativeArray<uint> _effectVersions;
        private NativeArray<EffectTimeData> _timeData;
        private NativeArray<FixedBitArray64> _masks;
        private NativeArray<EffectCommandBuffer> _commandBuffers;
        private NativeArray<TransformHandle> _transforms;
        private TransformAccessArray _activeTransforms;

        private readonly EffectPropertyPool<AnimationCurve> _curvePool;
        private readonly EffectPropertyPool<Gradient> _gradientPool;
        
        private readonly Transform _root;
        private int _currentCount;
        
        public EffectsProvider(GraphicsSettings graphicsSettings, GameResources gameResources,
            TextureRegistry textureRegistry, FrameCapacities capacities)
        {
            _textureRegistry = textureRegistry;
            var maxCount = capacities.Effects;
            _effectAssets = gameResources.Effects;
            _prefab = gameResources.UniversalVFX;

            var targetDeltaTime = graphicsSettings.Effects.GetDeltaTime(graphicsSettings);
            _defaultTimeData = new EffectTimeData(targetDeltaTime, graphicsSettings.Effects.MaxScrubTime);

            _effects = new VisualEffect[maxCount];
            _effectIndexes = new NativeArray<int>(maxCount, Allocator.Persistent);
            _effectIds = new NativeArray<ObjectId>(maxCount, Allocator.Persistent);
            _effectVersions = new NativeArray<uint>(maxCount, Allocator.Persistent);
            _timeData = new NativeArray<EffectTimeData>(maxCount, Allocator.Persistent);
            _masks = new NativeArray<FixedBitArray64>(maxCount, Allocator.Persistent);
            _commandBuffers = new NativeArray<EffectCommandBuffer>(maxCount, Allocator.Persistent);
            _transforms = new NativeArray<TransformHandle>(maxCount, Allocator.Persistent);
            _activeTransforms = new TransformAccessArray(maxCount);

            _curvePool = new EffectPropertyPool<AnimationCurve>(StateValuesExtensions.CreateDefaultCurve);
            _gradientPool = new EffectPropertyPool<Gradient>(StateValuesExtensions.CreateDefaultGradient);

            _root = new GameObject("Effects").transform;
            CreateEffects(0, maxCount);
        }

        /// <summary> Matches the VFX pool to the frame state's current effect capacity. This is the
        /// most expensive pool to grow (one real VFX GameObject per slot), which is exactly why the
        /// effect capacity is tracked separately from the instance one. </summary>
        public void EnsureCapacity(FrameCapacities capacities)
        {
            var maxCount = capacities.Effects;
            if (maxCount == _effects.Length) return;

            if (maxCount < _currentCount) SetEffectsActive(maxCount);

            var previousCount = _effects.Length;
            for (var effectIndex = maxCount; effectIndex < previousCount; effectIndex++)
            {
                var effect = _effects[effectIndex];
                if (effect) Object.Destroy(effect.gameObject);
            }

            Array.Resize(ref _effects, maxCount);
            NativeArrayUtils.Resize(ref _effectIndexes, maxCount);
            NativeArrayUtils.Resize(ref _effectIds, maxCount);
            NativeArrayUtils.Resize(ref _effectVersions, maxCount);
            NativeArrayUtils.Resize(ref _timeData, maxCount);
            NativeArrayUtils.Resize(ref _masks, maxCount);
            NativeArrayUtils.Resize(ref _commandBuffers, maxCount);
            NativeArrayUtils.Resize(ref _transforms, maxCount);

            if (maxCount > previousCount) CreateEffects(previousCount, maxCount);

            // TransformAccessArray has no resize of its own - rebuild it and re-add whatever is
            // still active (SetEffectsActive keeps the active range dense from index 0).
            _activeTransforms.Dispose();
            _activeTransforms = new TransformAccessArray(maxCount);
            for (var effectIndex = 0; effectIndex < _currentCount; effectIndex++)
                _activeTransforms.Add(_transforms[effectIndex]);
        }

        private void CreateEffects(int fromIndex, int toIndex)
        {
            for (var effectIndex = fromIndex; effectIndex < toIndex; effectIndex++)
            {
                var effect = Object.Instantiate(_prefab, Vector3.zero, Quaternion.identity, _root);

                Construct(effect);
                _effects[effectIndex] = effect;
                _effectIds[effectIndex] = ObjectId.Null;
                _effectVersions[effectIndex] = 0u;
                _timeData[effectIndex] = _defaultTimeData;
                _transforms[effectIndex] = effect.transformHandle;
            }
        }
        public void Dispose()
        {
            _effectIndexes.Dispose();
            _effectIds.Dispose();
            _effectVersions.Dispose();
            _timeData.Dispose();
            _masks.Dispose();
            _commandBuffers.Dispose();
            _transforms.Dispose();
            _activeTransforms.Dispose();
            if (_root) Object.Destroy(_root.gameObject);
        }
        
        public void Apply(ref LevelFrameState state, FrameData data)
        {
            SetEffectsActive(state.FrameIds.EffectInstanceCount, state.FrameEffectInstances.EffectData);
            RenderTransformsJob(ref state);
            UpdateProperties(ref state);

            PreSimulateJob(ref state, data);
            Simulate();
        }

        /// <summary> For editor refreshing: drops both identity keys so the next Apply re-pushes
        /// every property, and rewinds every live effect so the replay actually uses them. </summary>
        public void ForceRefreshAll()
        {
            for (var effectIndex = 0; effectIndex < _currentCount; effectIndex++)
            {
                _effectIds[effectIndex] = ObjectId.Null;
                _effectVersions[effectIndex] = 0u;
                RequestResimulate(effectIndex);
            }
        }

        // Force every currently-active VFX instance disabled/reset immediately - see
        // LevelPlayer.ClearFrame. The next Apply() re-enables/reconfigures whatever the current
        // frame actually needs, same as a normal count decrease.
        public void Clear() => SetEffectsActive(0);
        
        // Steps
        
        // controlData is only ever absent when the count is going DOWN (Clear, a capacity shrink) -
        // the seed is read on the way up, right before Reinit, since a VFX graph latches startSeed
        // there and re-seeding it later would restart streams mid-flight.
        private void SetEffectsActive(int count, NativeArray<EffectControlData> controlData = default)
        {
            if (_currentCount < count) // to enable
            {
                for (var effectIndex = _currentCount; effectIndex < count; effectIndex++)
                {
                    var seed = controlData.IsCreated ? controlData[effectIndex].RandomSeed : 0u;
                    Enable(effectIndex, seed);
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

                // Process effect only if its identity changed.
                // Effect properties doesn't need to update every frame, only once.
                // Case 1: the slot held ObjectId.Null, in previous frame it was disabled
                // Case 2: the slot held another object, in previous frame it was active different properties
                // Case 3: the state behind the same object was edited (or the object was pointed at
                //   another EffectId) - the version is what catches both, see EffectControlData.StateVersion
                var stateVersion = state.FrameEffectInstances.EffectData[effectIndex].StateVersion;
                var versionChanged = _effectVersions[effectIndex] != stateVersion;

                if (effectId != id || versionChanged)
                {
                    _effectIds[effectIndex] = id;
                    _effectVersions[effectIndex] = stateVersion;

                    var effect = _effects[effectIndex];
                    var properties = state.FrameEffectInstances.EffectProperties[effectIndex];

                    var prevMask = _masks[effectIndex];
                    var nextMask = properties.Mask;
                    // enableMask is nextMask, because active PrevValue and active NextValue may be different
                    var disableMask = prevMask & ~nextMask;

                    var prevAssetIndex = _effectIndexes[effectIndex];
                    var newAssetIndex = GetAssetIndex(ref properties);
                    if (prevAssetIndex != newAssetIndex)
                        effect.visualEffectAsset = _effectAssets[newAssetIndex];

                    ResetOverrides(effect, effectIndex, disableMask);
                    SetOverrides(effect, effectIndex, ref properties, nextMask);
                    _masks[effectIndex] = nextMask;

                    // The graph has already played whatever it played with the old data - pushing
                    // new properties changes nothing that is on screen right now. Rewind and replay
                    // up to the current moment instead, which is what an author editing an effect
                    // under a paused playhead expects to see. A slot that just came through Enable
                    // is already reinited and at time zero, so this costs it one extra Reinit.
                    RequestResimulate(effectIndex);
                }
                
                var dirtyMask = state.FrameEffectInstances.EffectUpdateMasks[effectIndex];
                if (dirtyMask.Any())
                {
                    var effect = _effects[effectIndex];
                    var properties = state.FrameEffectInstances.EffectProperties[effectIndex];
                    
                    SetOverrides(effect, effectIndex, ref properties, dirtyMask);
                }
            }
        }
        private void PreSimulateJob(ref LevelFrameState state, FrameData data)
        {
            var job = new RenderEffectSimulateJob
            {
                FrameData = data,
                TimeData = _timeData,
                EffectData = state.FrameEffectInstances.EffectData,
                CommandBuffers = _commandBuffers,
            };
            job.Schedule(_currentCount, constants.jobInnerBatchCount).Complete();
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
        private void RequestResimulate(int effectIndex)
        {
            var timeData = _timeData[effectIndex];
            timeData.ForceResimulate = true;
            _timeData[effectIndex] = timeData;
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
        
        // Effect

        // resetSeedOnPlay is what Unity uses to make every play different; the level format promises
        // the opposite, so it goes off and the graph runs on the seed BuildInstancesJob derived from
        // the effect object's own layer/start frame (EffectControlData.RandomSeed).
        private void Enable(int effectIndex, uint seed)
        {
            var effect = _effects[effectIndex];
            effect.resetSeedOnPlay = false;
            effect.startSeed = seed;
            effect.enabled = true;
            effect.Reinit();
        }
        private void Disable(int effectIndex)
        {
            var timeData = _timeData[effectIndex];
            timeData.Reset();
            _timeData[effectIndex] = timeData;
            _effectIds[effectIndex] = ObjectId.Null;
            
            var effect = _effects[effectIndex];
            effect.enabled = false;
        }
        private void Construct(VisualEffect effect)
        {
            effect.pause = true;
            effect.enabled = false;
        }

        private int GetAssetIndex(ref EffectProperties properties)
        {
            return properties.Core_IsLocal ? 0 : 1;
        }
    }
}