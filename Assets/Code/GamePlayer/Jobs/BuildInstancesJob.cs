using System;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Primitives;
using BH.Core.Models.States;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Effects;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Primitives;
using BH.Shared.Transforms;
using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using FrameUtils = BH.Shared.Utils.FrameUtils;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    // TODO fix bug with visual effects, it disable by itself because burst compiler (see EffectMath.SetEffect)
    // [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildInstancesJob : IJobParallelFor
    {
        [ReadOnly] public FrameData FrameData;
        [ReadOnly] public NativeReference<ThemeMatrix> FrameTheme;
        
        [ReadOnly] public FastNoise Noise;
        [ReadOnly] public NativeHashMap<ObjectId, ObjectId> Id2ParentId;
        [ReadOnly] public RectInstancesGroup RectInstancesGroup;
        [ReadOnly] public TextureInstancesGroup TextureInstances;
        [ReadOnly] public EffectInstancesGroup EffectInstances;
        [ReadOnly] public TextInstancesGroup TextInstances;
        
        public NativeArray<ObjectType> FrameObjectTypes;
        public NativeArray<bool> LocalVisibleMasks;
        public NativeArray<RectTransform2D> LocalTransforms;
        
        [NativeDisableParallelForRestriction]
        public NativeArray<ColliderId> ColliderIds;
        [NativeDisableParallelForRestriction]
        public NativeArray<int> MaterialIds;
        [NativeDisableParallelForRestriction]
        public NativeArray<float4> TextureUVs;
        [NativeDisableParallelForRestriction]
        public NativeArray<float4x4> TextureColorMatrices;
        
        [NativeDisableParallelForRestriction]
        public NativeArray<EffectControlData> EffectData;
        [NativeDisableParallelForRestriction]
        public NativeArray<FixedBitArray64> EffectUpdateMasks;
        [NativeDisableParallelForRestriction]
        public NativeArray<EffectProperties> EffectProperties;
        
        [NativeDisableParallelForRestriction]
        public NativeArray<FixedString512Bytes> TextData;
        [NativeDisableParallelForRestriction]
        public NativeArray<TextFrameData> FrameTextData;
        
        [NativeDisableParallelForRestriction]
        public NativeArray<int> ParentFrameIndexes;
        
        [ReadOnly] public NativeArray<ObjectId> Ids;
        [ReadOnly] public NativeHashMap<ObjectId, int> Id2Index;
        [ReadOnly] public NativeArray<int> Index2TextureIndex;
        [ReadOnly] public NativeArray<int> Index2EffectIndex;
        [ReadOnly] public NativeArray<int> Index2TextIndex;
        
        public void Execute(int index)
        {
            // update parent
            var id = Ids[index];
            if (id == ObjectId.Null)
            {
                // for preserved objects
                ParentFrameIndexes[index] = FrameIndex.Invalid;
                return;
            }
            var pid = Id2ParentId[id];
            
            // Object may can disappears and his children must be protected from that case. Best way - filter it 
            var parentIndex = Id2Index.TryGetValue(pid, out var pidIndex) ? pidIndex : FrameIndex.Invalid;
            ParentFrameIndexes[index] = parentIndex;
            
            // core
            var instance = RectInstancesGroup.Instances[id];
            var objectType = RectInstancesGroup.ObjectTypes[id];
            var visible = RectInstancesGroup.Visibles[id];
            var layer = RectInstancesGroup.Layers[id] * ValueRules.LayerCoefficient;
            
            var positionSlice = RectInstancesGroup.Positions.GetSlice(id);
            var rotationSlice = RectInstancesGroup.Rotations.GetSlice(id);
            var scaleSlice = RectInstancesGroup.Scales.GetSlice(id);
            var sizeSlice = RectInstancesGroup.Sizes.GetSlice(id);
            var anchorMinSlice = RectInstancesGroup.AnchorsMin.GetSlice(id);
            var anchorMaxSlice = RectInstancesGroup.AnchorsMax.GetSlice(id);
            var pivotSlice = RectInstancesGroup.Pivots.GetSlice(id);

            var position = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref positionSlice, ref Noise, defaults.position);
            var rotation = FrameMath.GetGlobalFloat(FrameData.Frame, FrameData.Time,
                ref instance, ref rotationSlice, ref Noise, defaults.rotation);
            var scale = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref scaleSlice, ref Noise, defaults.scale);
            var size = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref sizeSlice, ref Noise, defaults.size);
            var anchorMin = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref anchorMinSlice, ref Noise, defaults.anchor_min);
            var anchorMax = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref anchorMaxSlice, ref Noise, defaults.anchor_max);
            var pivot = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref pivotSlice, ref Noise, defaults.pivot);

            var transform = new RectTransform2D(position, layer, rotation, size, scale, anchorMin, anchorMax, pivot);
            
            FrameObjectTypes[index] = objectType;
            LocalTransforms[index] = transform;
            LocalVisibleMasks[index] = visible;
            
            ref var themeThemeRef = ref FrameTheme.GetUnsafeReadOnlyRef();
            
            switch (objectType)
            {
                case ObjectType.TextureObject:
                {
                    // Invalid means the texture index space was full this frame and this object was
                    // dropped from it (see BuildIdsJob) - nothing to write until the capacity grows.
                    var textureIndex = Index2TextureIndex[index];
                    if (textureIndex == FrameIndex.Invalid) break;

                    var textureId = TextureInstances.Textures[id];
                    var colliderId = TextureInstances.Colliders[id];
                    
                    var clrSlice = TextureInstances.ColorStates.GetSlice(id);
                    var uvSlice = TextureInstances.UVStates.GetSlice(id);
                    var defaultUV = TextureInstances.ResourceId2DefaultUV[textureId];
                    
                    ColliderIds[textureIndex] = colliderId;
                    MaterialIds[textureIndex] = TextureInstances.ResourceId2MaterialId[textureId];
                    
                    TextureUVs[textureIndex] = FrameMath.GetGlobalUV(FrameData.Frame,
                        FrameData.Time, ref instance, ref uvSlice, ref Noise, defaultUV);
                    
                    TextureColorMatrices[textureIndex] = FrameMath.GetGlobalColor4X4(FrameData.Frame,
                        FrameData.Time, ref instance, ref clrSlice, ref Noise, ref themeThemeRef, defaults.color4x4);
                    break;
                }
                case ObjectType.EffectObject:
                {
                    var effectIndex = Index2EffectIndex[index];
                    if (effectIndex == FrameIndex.Invalid) break;

                    var effectInstance = EffectInstances.Instances[id];
                    // EffectId.Null (or any id not yet/no longer registered, e.g. a freshly created
                    // EffectObject with no effect resource assigned yet) is valid, not missing data -
                    // same "empty is a fallback, not an error" convention as FrameMath's keyframe
                    // slices (see root CLAUDE.md) - falls back to EffectState.Default instead of
                    // throwing on NativeHashMap's missing-key indexer.
                    if (!EffectInstances.States.TryGetValue(effectInstance.EffectId, out var effectState))
                        effectState = EffectState.Default;

                    var localTime = effectInstance.UseSpawnRealTime
                        ? FrameUtils.ToLocalTime(FrameData.TimeData.Time, effectInstance.SpawnRealTime) // for inframe
                        : FrameUtils.ToLocalTime(FrameData.Time, instance.startTime); // for default
                    var data = new EffectControlData(localTime, effectState.config);
                    FrameRules.AssertTime(localTime);
                    
                    EffectMath.GetEffect(FrameData.Frame, ref effectState,
                        ref Noise, ref themeThemeRef, out var properties);
                    
                    EffectData[effectIndex] = data;
                    EffectProperties[effectIndex] = properties;
                    EffectUpdateMasks[effectIndex] = effectInstance.UpdateMask;
                    
                    break;
                }
                case ObjectType.TextObject:
                {
                    var textIndex = Index2TextIndex[index];
                    if (textIndex == FrameIndex.Invalid) break;

                    var textInstance = TextInstances.TextInstances[id];

                    var clrSlice = TextInstances.ClrStates.GetSlice(id);
                    var fontSizeSlice = TextInstances.FontSizeStates.GetSlice(id);
                    
                    var color = FrameMath.GetGlobalColor4(FrameData.Frame, FrameData.Time, ref instance,
                        ref clrSlice, ref Noise, ref themeThemeRef, defaults.color);
                    var fontSize = FrameMath.GetGlobalFloat(FrameData.Frame, FrameData.Time, ref instance,
                        ref fontSizeSlice, ref Noise, TextRules.FontSize_Fallback);
                    
                    var frameData = new TextFrameData
                    {
                        Color = color,
                        FontSize = fontSize,
                        FontResourceId = textInstance.FontResourceId,
                        
                        WordWrap = textInstance.WordWrap,
                        HorizontalAlignment = textInstance.HorizontalAlignment,
                        VerticalAlignment = textInstance.VerticalAlignment,
                    };
                    
                    FrameTextData[textIndex] = frameData;
                    TextData[textIndex] = TextInstances.Texts[id];
                    break;
                }
                case ObjectType.RectObject:
                case ObjectType.PrefabObject:
                {
                    // Do nothing - a placement is a pure transform anchor, same as a bare RectObject.
                    break;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}