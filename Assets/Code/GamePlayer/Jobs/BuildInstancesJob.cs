using System;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Ids;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Effects;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enum;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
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
        [ReadOnly] public float LayerCoefficient;
        [ReadOnly] public NativeReference<ThemeMatrix> FrameTheme;
        
        [ReadOnly] public FastNoise Noise;
        [ReadOnly] public NativeHashMap<int, int> Id2ParentId;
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
        public NativeArray<float4> TextureColorsA;
        [NativeDisableParallelForRestriction]
        public NativeArray<float4> TextureColorsB;
        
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
        
        [ReadOnly] public NativeArray<int> Ids;
        [ReadOnly] public NativeHashMap<int, int> Id2Index;
        [ReadOnly] public NativeArray<int> Index2TextureIndex;
        [ReadOnly] public NativeArray<int> Index2EffectIndex;
        [ReadOnly] public NativeArray<int> Index2TextIndex;
        
        public void Execute(int index)
        {
            // update parent
            var id = Ids[index];
            if (id == IdRules.NullObjectId)
            {
                // for preserved objects
                ParentFrameIndexes[index] = IdRules.InvalidFrameIndex;
                return;
            }
            var pid = Id2ParentId[id];
            var parentIndex = Id2Index[pid];
            ParentFrameIndexes[index] = parentIndex;
            
            // core
            var instance = RectInstancesGroup.RectInstances[id];
            var objectType = RectInstancesGroup.ObjectTypes[id];
            var visible = RectInstancesGroup.Visibles[id];
            
            var positionSlice = RectInstancesGroup.Positions.GetSlice(id);
            var layerSlice = RectInstancesGroup.Layers.GetSlice(id);
            var rotationSlice = RectInstancesGroup.Rotations.GetSlice(id);
            var scaleSlice = RectInstancesGroup.Scales.GetSlice(id);
            var sizeSlice = RectInstancesGroup.Sizes.GetSlice(id);
            var anchorMinSlice = RectInstancesGroup.AnchorsMin.GetSlice(id);
            var anchorMaxSlice = RectInstancesGroup.AnchorsMax.GetSlice(id);
            var pivotSlice = RectInstancesGroup.Pivots.GetSlice(id);

            var position = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref positionSlice, ref Noise, defaults.position);
            var layer = FrameMath.GetGlobalFloat(FrameData.Frame, FrameData.Time,
                ref instance, ref layerSlice, ref Noise, defaults.layer_int) * LayerCoefficient;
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
            
            // Yes, very bad code, but if use it only in readonly, it's kinda safe
            ref var themeThemeRef = ref FrameTheme.GetUnsafeReadOnlyRef();
            
            switch (objectType)
            {
                case ObjectType.TextureObject:
                {
                    var textureIndex = Index2TextureIndex[index];
                    var textureInstance = TextureInstances.TextureInstances[id];
                    var textureResourceId = textureInstance.TextureResourceId;
                    
                    var clrSlice = TextureInstances.ColorStates.GetSlice(id);
                    var uvSlice = TextureInstances.UVStates.GetSlice(id);
                    var defaultUV = TextureInstances.ResourceId2DefaultUV[textureResourceId];
                    
                    ColliderIds[textureIndex] = textureInstance.ColliderId;
                    MaterialIds[textureIndex] = TextureInstances.ResourceId2MaterialId[textureResourceId];
                    
                    TextureUVs[textureIndex] = FrameMath.GetGlobalUV(FrameData.Frame,
                        FrameData.Time, ref instance, ref uvSlice, ref Noise, defaultUV);
                    
                    (TextureColorsA[textureIndex], TextureColorsB[textureIndex]) = FrameMath.GetGlobalColor8(FrameData.Frame,
                        FrameData.Time, ref instance, ref clrSlice, ref Noise, ref themeThemeRef, defaults.color2);
                    break;
                }
                case ObjectType.EffectObject:
                {
                    var effectIndex = Index2EffectIndex[index];
                    var effectInstance = EffectInstances.EffectInstances[id];
                    var updateMask = EffectInstances.EffectUpdateMasks[id];
                    var effectConfig = EffectInstances.EffectConfigStates[id];
                    
                    var effectCore = EffectInstances.EffectCoreStates[id];
                    var effectForces = EffectInstances.EffectForcesStates[id];
                    var effectShape = EffectInstances.EffectShapeStates[id];
                    var effectColor = EffectInstances.EffectColorStates[id];
                    var effectScale = EffectInstances.EffectScaleStates[id];
                    var effectAngle = EffectInstances.EffectAngleStates[id];

                    var localTime = effectInstance.useSpawnRealTime
                        ? FrameUtils.ToLocalTime(FrameData.TimeData.Time, effectInstance.spawnRealTime) // for inframe
                        : FrameUtils.ToLocalTime(FrameData.Time, instance.startTime); // for default
                    var data = new EffectControlData(localTime, effectConfig);
                    FrameRules.AssertTime(localTime);
                    
                    EffectMath.GetEffect(FrameData.Frame, ref effectCore, ref effectForces,
                        ref effectShape, ref effectColor, ref effectScale, ref effectAngle, 
                        ref Noise, ref themeThemeRef, out var properties);
                    
                    EffectData[effectIndex] = data;
                    EffectProperties[effectIndex] = properties;
                    EffectUpdateMasks[effectIndex] = updateMask;
                    
                    break;
                }
                case ObjectType.TextObject:
                {
                    var textIndex = Index2TextIndex[index];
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
                {
                    // Do nothing
                    break;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}