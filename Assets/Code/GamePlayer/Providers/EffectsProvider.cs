using System;
using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Primitives;
using BH.Core.Services.Registries;
using BH.Core.Utils;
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
using BH.Shared.Profiling;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;
using UnityEngine.VFX;
using Object = UnityEngine.Object;

namespace BH.GamePlayer.Providers
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
#endif
    public class EffectsProvider : IDisposable
    {
        private readonly VisualEffectAsset[] _effectAssets;
        private readonly TextureRegistry _textureRegistry;
        private readonly ShapeMeshRegistry _shapeMeshRegistry;
        private readonly VisualEffect _prefab;
        private EffectTimeData _defaultTimeData;
        private VisualEffect[] _effects;

        // One per slot, taken once at instantiation: Renderer.bounds is the only per-click question
        // this pool answers (see CollectBounds), and a GetComponent per effect per click is a lookup
        // for something that cannot change - a pooled instance keeps its component for its whole life.
        private Renderer[] _renderers;

        private NativeArray<int> _effectIndexes;
        private NativeArray<ObjectId> _effectIds;
        private NativeArray<uint> _effectVersions;
        private NativeArray<EffectTimeData> _timeData;
        private NativeArray<FixedBitArray64> _masks;
        private NativeArray<EffectCommandBuffer> _commandBuffers;
        private NativeArray<TransformHandle> _transforms;
        private NativeArray<bool> _enabled;
        private TransformAccessArray _activeTransforms;

        private readonly FixedBitArray64[] _assetSupportMasks;
        private readonly bool[] _assetSupportBuilt;

        // Refreshed at the top of every Apply for the same reason TextsProvider refreshes its own
        // group: CurvesGroup is a struct inside LevelState, which is rebuilt on every level load.
        private CurvesGroup _curves;

        private readonly Transform _root;
        private int _currentCount;

        /// <summary> EffectsGraphicsSettings.FrameStepBudget - what the whole pool may dispatch in
        /// one frame before Simulate starts compressing every segment of it. </summary>
        private int _frameStepBudget;

        public EffectsProvider(GraphicsSettings graphicsSettings, GameResources gameResources,
            TextureRegistry textureRegistry, ShapeMeshRegistry shapeMeshRegistry,
            FrameCapacities capacities)
        {
            _textureRegistry = textureRegistry;
            _shapeMeshRegistry = shapeMeshRegistry;
            var maxCount = capacities.Effects;
            _effectAssets = gameResources.Effects;
            _prefab = gameResources.UniversalVFX;

            var targetDeltaTime = graphicsSettings.Effects.GetDeltaTime(graphicsSettings);
            _defaultTimeData = new EffectTimeData(targetDeltaTime, graphicsSettings.Effects.MaxScrubTime,
                (uint)graphicsSettings.Effects.ReplayStepBudget);
            _frameStepBudget = graphicsSettings.Effects.FrameStepBudget;

            _effects = new VisualEffect[maxCount];
            _effectIndexes = new NativeArray<int>(maxCount, Allocator.Persistent);
            _effectIds = new NativeArray<ObjectId>(maxCount, Allocator.Persistent);
            _effectVersions = new NativeArray<uint>(maxCount, Allocator.Persistent);
            _timeData = new NativeArray<EffectTimeData>(maxCount, Allocator.Persistent);
            _masks = new NativeArray<FixedBitArray64>(maxCount, Allocator.Persistent);
            _commandBuffers = new NativeArray<EffectCommandBuffer>(maxCount, Allocator.Persistent);
            _transforms = new NativeArray<TransformHandle>(maxCount, Allocator.Persistent);
            _enabled = new NativeArray<bool>(maxCount, Allocator.Persistent);
            _activeTransforms = new TransformAccessArray(maxCount);

            _renderers = new Renderer[maxCount];

            _assetSupportMasks = new FixedBitArray64[_effectAssets.Length];
            _assetSupportBuilt = new bool[_effectAssets.Length];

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
            Array.Resize(ref _renderers, maxCount);
            NativeArrayUtils.Resize(ref _effectIndexes, maxCount);
            NativeArrayUtils.Resize(ref _effectIds, maxCount);
            NativeArrayUtils.Resize(ref _effectVersions, maxCount);
            NativeArrayUtils.Resize(ref _timeData, maxCount);
            NativeArrayUtils.Resize(ref _masks, maxCount);
            NativeArrayUtils.Resize(ref _commandBuffers, maxCount);
            NativeArrayUtils.Resize(ref _transforms, maxCount);
            NativeArrayUtils.Resize(ref _enabled, maxCount);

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
                _renderers[effectIndex] = effect.GetComponent<Renderer>();
                _effectIds[effectIndex] = ObjectId.Null;
                _effectVersions[effectIndex] = 0u;
                _effectIndexes[effectIndex] = AssetIndexUnknown;
                _timeData[effectIndex] = _defaultTimeData;
                _transforms[effectIndex] = effect.transformHandle;
                _enabled[effectIndex] = false;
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
            _enabled.Dispose();
            _activeTransforms.Dispose();
            if (_root) Object.Destroy(_root.gameObject);
        }

        /// <summary> Mirrors GraphicsSettings.Effects.Render - false disables every VFX instance and
        /// skips the whole per-frame effect pipeline. </summary>
        public bool Render { get; set; } = true;

        /// <summary> Re-reads the effect framerate/scrub settings into the default and into every
        /// live slot. Call whenever GraphicsSettings changes. </summary>
        public void SetSettings(GraphicsSettings graphicsSettings)
        {
            var targetDeltaTime = graphicsSettings.Effects.GetDeltaTime(graphicsSettings);
            var maxScrubTime = graphicsSettings.Effects.MaxScrubTime;
            var replayStepBudget = (uint)graphicsSettings.Effects.ReplayStepBudget;

            _defaultTimeData.SetSettings(targetDeltaTime, maxScrubTime, replayStepBudget);
            _frameStepBudget = graphicsSettings.Effects.FrameStepBudget;

            for (var effectIndex = 0; effectIndex < _effects.Length; effectIndex++)
            {
                var timeData = _timeData[effectIndex];
                timeData.SetSettings(targetDeltaTime, maxScrubTime, replayStepBudget);
                _timeData[effectIndex] = timeData;
            }
        }

        public void Apply(ref LevelFrameState state, FrameData data, CurvesGroup curves)
        {
            // The pool exists only as _root's children, so a destroyed root is the whole pool being
            // gone - see AudioProvider.Apply for the teardown order that produces it.
            if (!_root) return;

            _curves = curves;
            if (!Render)
            {
                SetEffectsActive(0);
                return;
            }

            SetEffectsActive(state.FrameIds.EffectInstanceCount);
            SyncRender(ref state);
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
        public void Clear()
        {
            if (!_root) return; // the pool is _root's children - see AudioProvider.Apply

            SetEffectsActive(0);
        }

        // WHERE AN EFFECT CAN BE CLICKED, ASKED PER CLICK AND NEVER CACHED. An effect's rect is zero
        // unless something authored a size onto it (BH.Shared.defaults.size), and a zero rect is not a
        // target - so the editor's picker tests the box the particles actually occupy instead
        // (PickObjectsJob.EffectBounds, filled by SelectionService immediately before the pick). This
        // is main-thread managed work and costs nothing while nobody is clicking; a player build never
        // calls it at all.
        //
        // Renderer.bounds is the world-space AABB of everything one instance draws - one call, no
        // system enumeration - and both shipped graphs recompute it per frame from the live particles
        // (boundsMode: 2, Automatic). It is comparable with a click position directly: the pool's
        // transforms are written straight from GlobalTransforms under a root nobody moves.
        //
        // The three skips are what keeps a stale box out of the map, since a box in the wrong place is
        // worse than no box at all - anything skipped simply falls through to the object's own rect.
        // A hidden slot's graph is frozen where it was left; a culled one stopped recomputing bounds
        // when it left the screen (m_CullingFlags is CullDefault); an empty one has nothing on screen
        // to aim at and reports whatever it last held.
        //
        // The id comes from the FRAME rather than from _effectIds: that array is cleared on acquire
        // and release and only rewritten by UpdateProperties, which skips hidden slots entirely.

        /// <summary> Writes every live effect's drawn bounds into the map, keyed by the object owning
        /// the slot. Returns how many were written. </summary>
        public int CollectBounds(ref LevelFrameState state, NativeHashMap<ObjectId, AABB2D> into)
        {
            var written = 0;
            for (var effectIndex = 0; effectIndex < _currentCount; effectIndex++)
            {
                if (!TryReadOwner(ref state, effectIndex, out var objectId)) continue;
                if (!TryReadBounds(effectIndex, out var bounds)) continue;

                into[objectId] = bounds;
                written++;
            }

            return written;
        }

        // Called per FRAME rather than per click - the selection border asks it for each selected
        // object every tick - which is why the slot's owner is resolved out of native arrays first
        // and the managed VisualEffect is only touched once the id matches.

        /// <summary> One object's drawn bounds, false when it has nothing on screen to point at. </summary>
        public bool TryGetBounds(ref LevelFrameState state, ObjectId objectId, out AABB2D bounds)
        {
            for (var effectIndex = 0; effectIndex < _currentCount; effectIndex++)
            {
                if (!TryReadOwner(ref state, effectIndex, out var slotId)) continue;
                if (slotId != objectId) continue;

                return TryReadBounds(effectIndex, out bounds);
            }

            bounds = default;
            return false;
        }

        private bool TryReadOwner(ref LevelFrameState state, int effectIndex, out ObjectId objectId)
        {
            objectId = ObjectId.Null;
            if (!_enabled[effectIndex]) return false;

            var index = state.FrameIds.EffectIndex2Index[effectIndex];
            if (index == FrameIndex.Invalid) return false;

            objectId = state.FrameIds.Ids[index];
            return objectId.IsNotNull();
        }

        private bool TryReadBounds(int effectIndex, out AABB2D bounds)
        {
            bounds = default;

            var effect = _effects[effectIndex];
            var renderer = _renderers[effectIndex];
            if (!effect || !renderer) return false;
            if (effect.culled || effect.aliveParticleCount == 0) return false;

            var box = renderer.bounds;
            var min = box.min;
            var max = box.max;
            bounds = new AABB2D(new float2(min.x, min.y), new float2(max.x, max.y));
            return true;
        }

        // Steps

        // The seed does NOT belong here, even though this is where a slot is first switched on. A
        // pool slot changes hands whenever the frame's dense effect index is reassigned, and that
        // happens with the COUNT UNCHANGED all the time - one object leaves the frame as another
        // enters. Seeding on the way up therefore left the newcomer replaying with its predecessor's
        // seed, and the same object drew a different scatter depending on how the count moved around
        // it. UpdateProperties owns it now: it is the one place that sees an identity change,
        // whichever way the count went.
        private void SetEffectsActive(int count)
        {
            if (_currentCount < count) // to enable
            {
                for (var effectIndex = _currentCount; effectIndex < count; effectIndex++)
                {
                    AcquireSlot(effectIndex);
                    _activeTransforms.Add(_transforms[effectIndex]);
                }
            }
            else if (_currentCount > count) // to disable
            {
                for (var effectIndex = _currentCount - 1; effectIndex >= count; effectIndex--)
                {
                    _activeTransforms.RemoveAtSwapBack(effectIndex);
                    ReleaseSlot(effectIndex);
                }
            }

            _currentCount = count;
        }

        /// <summary> Mirrors each active slot's authored Render flag onto the VisualEffect component
        /// itself, hiding and showing whole pool slots inside the active range. </summary>
        private void SyncRender(ref LevelFrameState state)
        {
            var renders = state.FrameEffectInstances.EffectRenders;
            for (var effectIndex = 0; effectIndex < _currentCount; effectIndex++)
            {
                var render = renders[effectIndex];
                if (_enabled[effectIndex] == render) continue;

                SetSlotVisible(effectIndex, render);
            }
        }

        private void RenderTransformsJob(ref LevelFrameState state)
        {
            var job = new RenderEffectTransformsJob
            {
                IdsFrame = state.FrameIds,
                InstancesFrame = state.FrameInstances,
                Enabled = _enabled,
            };
            using (Profile.EffectJobs())
                job.Schedule(_activeTransforms).Complete();
        }

        private void UpdateProperties(ref LevelFrameState state)
        {
            var propertiesArray = state.FrameEffectInstances.EffectProperties;

            for (var effectIndex = 0; effectIndex < _currentCount; effectIndex++)
            {
                // Nothing to push into a hidden slot - its graph is frozen where it was left, and
                // the frame it comes back on re-pushes only if its identity actually moved.
                if (!_enabled[effectIndex]) continue;

                var effect = _effects[effectIndex];

                // EffectProperties is ~800 bytes and NativeArray's indexer copies it - by reference
                // here, since nothing below writes to it.
                ref var properties = ref GetPropertiesRef(propertiesArray, effectIndex);

                var index = state.FrameIds.EffectIndex2Index[effectIndex];
                var id = state.FrameIds.Ids[index];
                var effectId = state.FrameEffectInstances.EffectData[effectIndex].EffectId;

                // _effectIndexes was allocated, resized, disposed and read - and assigned nowhere,
                // so it held 0 for every slot forever. Both halves of that were wrong and in
                // opposite directions: a slot wanting asset 1 re-assigned visualEffectAsset on
                // EVERY identity/version change (each assignment tears the graph down and
                // reallocates its GPU buffers - it never converged), while a slot wanting asset 0
                // compared 0 against 0 and was never assigned an asset at all, keeping whatever the
                // pooled prefab happened to carry. Hence the unknown sentinel: the first pass over
                // a fresh slot must assign, whichever index it is.
                var assetIndex = GetAssetIndex(ref properties);
                if (_effectIndexes[effectIndex] != assetIndex)
                {
                    effect.visualEffectAsset = _effectAssets[assetIndex];
                    _effectIndexes[effectIndex] = assetIndex;
                }

                var supportMask = GetSupportMask(effect, assetIndex);

                // Process effect only if its identity changed.
                // Effect properties doesn't need to update every frame, only once.
                // Case 1: the slot held ObjectId.Null, it was just handed this object
                // Case 2: the slot held another object, in previous frame it was active different properties
                // Case 3: the state behind the same object was edited (or the object was pointed at
                //   another EffectId) - the version is what catches both, see EffectControlData.StateVersion
                var stateVersion = state.FrameEffectInstances.EffectData[effectIndex].StateVersion;
                var versionChanged = _effectVersions[effectIndex] != stateVersion;
                var identityChanged = _effectIds[effectIndex] != id;

                if (identityChanged || versionChanged)
                {
                    _effectIds[effectIndex] = id;
                    _effectVersions[effectIndex] = stateVersion;

                    // Only on an identity change, and only here: a graph latches startSeed at
                    // Reinit, so writing it while the same object keeps playing would restart its
                    // streams mid-flight. The Reinit this branch asks for through RequestResimulate
                    // happens later in the frame (EffectCommandBuffer.Playback), so the write lands
                    // before the latch either way.
                    if (identityChanged)
                        effect.startSeed = state.FrameEffectInstances.EffectData[effectIndex].RandomSeed;

                    var prevMask = _masks[effectIndex];
                    // enableMask is nextMask, because active PrevValue and active NextValue may be different
                    var nextMask = properties.Mask & supportMask;
                    var disableMask = prevMask & ~nextMask;

                    // The stored mask is the EFFECTIVE one - what was really pushed - so a bit the
                    // graph never took can never come back as a pool return without a matching get.
                    ResetOverrides(effect, disableMask, supportMask);
                    SetOverrides(effect, effectId, ref properties, nextMask);
                    _masks[effectIndex] = nextMask;

                    // The graph has already played whatever it played with the old data - pushing
                    // new properties changes nothing that is on screen right now. Rewind and replay
                    // up to the current moment instead, which is what an author editing an effect
                    // under a paused playhead expects to see. A slot that just came through
                    // AcquireSlot is already reinited and at time zero, so this costs it one extra
                    // Reinit.
                    RequestResimulate(effectIndex);
                }

                // GpuResourceMask first - it is a constant and it is what makes the common static
                // effect skip the loop entirely, before the per-asset intersection is even needed.
                var dirtyMask = state.FrameEffectInstances.EffectUpdateMasks[effectIndex] & ~GpuResourceMask;
                if (dirtyMask.Any())
                    SetOverrides(effect, effectId, ref properties, dirtyMask & supportMask);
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
                Enabled = _enabled,
            };
            using (Profile.EffectJobs())
                job.Schedule(_currentCount, constants.jobInnerBatchCount).Complete();
        }

        // Two passes on purpose: the compression factor is a property of the WHOLE frame, so it has
        // to be known before the first Simulate goes out, or the slots played first would get a
        // budget the slots played last never see. Summing is cheap next to a dispatch.
        private void Simulate()
        {
            var totalSteps = 0;
            for (var effectIndex = 0; effectIndex < _currentCount; effectIndex++)
            {
                if (!_enabled[effectIndex]) continue; // a hidden slot simulates nothing
                totalSteps += _commandBuffers[effectIndex].TotalSteps;
            }

            var compression = EffectCommandBuffer.GetCompression(totalSteps, _frameStepBudget);

            for (var effectIndex = 0; effectIndex < _currentCount; effectIndex++)
            {
                if (!_enabled[effectIndex]) continue;

                _commandBuffers[effectIndex].Playback(_effects[effectIndex], compression);
            }
        }

        // Utils

        /// <summary> The frame's properties for one slot without copying the struct - it is ~800
        /// bytes and NativeArray's indexer returns it by value. Read-only by contract: the frame
        /// state belongs to the build jobs. </summary>
        private static unsafe ref EffectProperties GetPropertiesRef(NativeArray<EffectProperties> array, int index)
        {
            var pointer = NativeArrayUnsafeUtility.GetUnsafeReadOnlyPtr(array);
            return ref UnsafeUtility.ArrayElementAsRef<EffectProperties>(pointer, index);
        }

        private void SetOverrides(VisualEffect effect, EffectId effectId, ref EffectProperties properties,
            FixedBitArray64 enableMask)
        {
            if (enableMask.None()) return;
            var enumerator = enableMask.GetEnumerator();

            while (enumerator.MoveNext())
            {
                if (!enumerator.CurrentBit) continue;

                effect.SetEffect(ref properties, effectId, enumerator.CurrentIndex,
                    _textureRegistry, _shapeMeshRegistry, _curves);
            }
        }

        // The per-frame mask is "which properties are OVERRIDDEN", not "which properties CHANGED" -
        // EffectMath's Get* helpers build it from an is-this-non-default test per sub-property. Used
        // as a dirty mask it re-pushes the same unchanged values every frame, which is free for a
        // float and fatal for these four: SetAnimationCurve and SetGradient bake their argument
        // into GPU memory on every call, SetTexture rebinds one and SetMesh rebinds a vertex/index
        // buffer, so a static effect leaked four
        // curve bakes per frame until the device ran out - measured as kgsl_sharedmem_alloc
        // returning ENOMEM after ~4 seconds, with the Adreno command-submission failures that
        // precede it being the symptom rather than the cause.
        //
        // Excluding them from the per-frame path loses nothing: a curve, gradient or texture is
        // CONTENT, so it can only change through EffectControlData.StateVersion, and a moved version
        // already re-pushes every property through the identity branch above.

        /// <summary> Every property whose assignment allocates or rebinds GPU memory rather than
        /// writing a value into the effect's constant data. Constant - the property table is
        /// static - so it is built once instead of asked per bit. </summary>
        private static readonly FixedBitArray64 GpuResourceMask = BuildGpuResourceMask();

        private static FixedBitArray64 BuildGpuResourceMask()
        {
            var mask = new FixedBitArray64();
            for (var propertyIndex = 0; propertyIndex < EffectGameStatic.UserPropertyCount; propertyIndex++)
            {
                var type = EffectGameStatic.UserProperties[propertyIndex].PropertyType;
                mask.Set(propertyIndex, type is EffectPropertyType.Curve or EffectPropertyType.Gradient
                    or EffectPropertyType.Texture or EffectPropertyType.Mesh);
            }

            return mask;
        }

        // Whether the graph exposes a property depends on the ASSET alone, and there are two of
        // them, so the answer is cached per asset instead of asked per push - see
        // EffectMath.GetSupportedMask. Built lazily rather than in the constructor because a
        // VisualEffect has to be carrying the asset before it can be asked about it.
        private FixedBitArray64 GetSupportMask(VisualEffect effect, int assetIndex)
        {
            if (_assetSupportBuilt[assetIndex]) return _assetSupportMasks[assetIndex];

            var mask = effect.GetSupportedMask();
            _assetSupportMasks[assetIndex] = mask;
            _assetSupportBuilt[assetIndex] = true;
            return mask;
        }

        // Only a property the CURRENT graph exposes is reset on the graph itself, which is what
        // keeps a slot that just swapped assets from writing into a name the new asset does not
        // have. Nothing else happens here any more - a curve is the registry's object, shared by
        // every slot playing that effect, so there is nothing per-slot to hand back.
        private static void ResetOverrides(VisualEffect effect, FixedBitArray64 disableMask,
            FixedBitArray64 supportMask)
        {
            if (disableMask.None()) return;
            var enumerator = disableMask.GetEnumerator();

            while (enumerator.MoveNext())
            {
                if (!enumerator.CurrentBit) continue;

                var propertyIndex = enumerator.CurrentIndex;
                effect.ResetEffect(propertyIndex, supportMask.Get(propertyIndex));
            }
        }

        private void RequestResimulate(int effectIndex)
        {
            var timeData = _timeData[effectIndex];
            timeData.ForceResimulate = true;
            _timeData[effectIndex] = timeData;
        }

        // Effect

        /// <summary> The slot is handed a new object: rewind and drop the identity keys so the next
        /// UpdateProperties pushes everything, seed included. </summary>
        private void AcquireSlot(int effectIndex)
        {
            var timeData = _timeData[effectIndex];
            timeData.Reset();
            _timeData[effectIndex] = timeData;
            _effectIds[effectIndex] = ObjectId.Null;

            SetSlotVisible(effectIndex, true);
            _effects[effectIndex].Reinit();
        }

        /// <summary> The slot leaves the active range - it holds no object until it is acquired
        /// again, so both its identity and its clock go back to zero. </summary>
        private void ReleaseSlot(int effectIndex)
        {
            var timeData = _timeData[effectIndex];
            timeData.Reset();
            _timeData[effectIndex] = timeData;
            _effectIds[effectIndex] = ObjectId.Null;

            SetSlotVisible(effectIndex, false);
        }

        /// <summary> The slot keeps its object, its properties and its clock - it simply stops
        /// drawing and simulating. The whole cost of an authored Render flag. </summary>
        private void SetSlotVisible(int effectIndex, bool visible)
        {
            _effects[effectIndex].enabled = visible;
            _enabled[effectIndex] = visible;
        }

        // pause is what makes Simulate the only thing that advances a graph - the level's own clock
        // drives playback, scrubbing included, so Unity's must not. resetSeedOnPlay is what Unity
        // uses to make every play different; the level format promises the opposite, so it goes off
        // once per pooled instance and the graph runs on whatever startSeed UpdateProperties last
        // wrote (EffectControlData.RandomSeed, derived from the object's own layer/start frame).
        private void Construct(VisualEffect effect)
        {
            effect.pause = true;
            effect.enabled = false;
            effect.resetSeedOnPlay = false;
        }

        /// <summary> No asset assigned to this slot yet - never equal to a real index, so the first
        /// identity pass always assigns one. </summary>
        private const int AssetIndexUnknown = -1;

        private int GetAssetIndex(ref EffectProperties properties)
        {
            return properties.Core_IsLocal ? 0 : 1;
        }
    }
}