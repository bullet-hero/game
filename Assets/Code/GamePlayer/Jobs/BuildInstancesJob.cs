using System;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Effects;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enum;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Extensions;
using BH.Shared.Transforms;
using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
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
        [ReadOnly] public InstancesGroup InstancesGroup;
        [ReadOnly] public TextureInstancesGroup TextureInstances;
        [ReadOnly] public EffectInstancesGroup EffectInstances;
        [ReadOnly] public TextInstancesGroup TextInstances;
        
        [NativeDisableParallelForRestriction]
        public InstancesFrameGroup FrameInstances;
        public TextureInstancesFrameGroup FrameTextureInstances;
        public EffectInstancesFrameGroup FrameEffectInstances;
        public TextInstancesFrameGroup FrameTextInstances;
        
        [ReadOnly] public NativeArray<int> Ids;
        [ReadOnly] public NativeHashMap<int, int> Id2InstanceIndex;
        [NativeDisableParallelForRestriction]
        public NativeArray<int> ParentFrameIndexes;
        [ReadOnly] public NativeArray<int> Index2TextureIndex;
        [ReadOnly] public NativeArray<int> Index2EffectIndex;
        [ReadOnly] public NativeArray<int> Index2TextIndex;
        
        public void Execute(int index)
        {
            var id = Ids[index];
            var pid = Id2ParentId[id];
            var instanceIndex = Id2InstanceIndex[id];
            var parentInstanceIndex = Id2InstanceIndex[pid];
            ParentFrameIndexes[instanceIndex] = parentInstanceIndex;
            
            var instance = InstancesGroup.Instances[id];
            
            var positionSlice = InstancesGroup.Positions.GetSlice(id);
            var layerSlice = InstancesGroup.Layers.GetSlice(id);
            var rotationSlice = InstancesGroup.Rotations.GetSlice(id);
            var scaleSlice = InstancesGroup.Scales.GetSlice(id);
            var sizeSlice = InstancesGroup.Sizes.GetSlice(id);
            var anchorMinSlice = InstancesGroup.AnchorsMin.GetSlice(id);
            var anchorMaxSlice = InstancesGroup.AnchorsMax.GetSlice(id);
            var pivotSlice = InstancesGroup.Pivots.GetSlice(id);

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
            
            FrameInstances.LocalTransforms[instanceIndex] = transform;
            FrameInstances.LocalVisibleMasks[instanceIndex] = instance.visible;
            
            // Yes, very bad code, but if use it only in readonly, it's kinda safe
            ref var themeThemeRef = ref FrameTheme.GetUnsafeReadOnlyRef();
            
            switch (instance.type)
            {
                case ObjectType.Texture:
                {
                    var textureIndex = Index2TextureIndex[instanceIndex];
                    var textureInstance = TextureInstances.TextureInstances[id];
                    var clrSlice = TextureInstances.ClrStates.GetSlice(id);
                    
                    FrameTextureInstances.TexturesClr[textureIndex] = FrameMath.GetGlobalColor(FrameData.Frame,
                        FrameData.Time, ref instance, ref clrSlice, ref Noise, ref themeThemeRef, defaults.color);
                    
                    FrameTextureInstances.MaterialIds[textureIndex] = 
                        TextureInstances.ResourceId2MaterialId[textureInstance.TextureResourceId];

                    FrameTextureInstances.ColliderIds[textureIndex] = textureInstance.ColliderId;
                    
                    break;
                }
                case ObjectType.Effect:
                {
                    var effectIndex = Index2EffectIndex[instanceIndex];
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
                    
                    FrameEffectInstances.EffectData[effectIndex] = data;
                    FrameEffectInstances.EffectProperties[effectIndex] = properties;
                    FrameEffectInstances.EffectUpdateMasks[effectIndex] = updateMask;
                    
                    break;
                }
                case ObjectType.Text:
                {
                    var textIndex = Index2TextIndex[instanceIndex];
                    var textInstance = TextInstances.TextInstances[id];

                    var clrSlice = TextInstances.ClrStates.GetSlice(id);
                    var fontSizeSlice = TextInstances.FontSizeStates.GetSlice(id);
                    
                    var color = FrameMath.GetGlobalColor(FrameData.Frame, FrameData.Time, ref instance,
                        ref clrSlice, ref Noise, ref themeThemeRef, defaults.color);
                    var fontSize = FrameMath.GetGlobalFloat(FrameData.Frame, FrameData.Time, ref instance,
                        ref fontSizeSlice, ref Noise, TextRules.FontSize_Fallback);
                    
                    var frameData = new TextFrameData
                    {
                        Color = color,
                        FontSize = fontSize,
                        FontResourceId = textInstance.FontResourceId,
                        
                        Direction = textInstance.Direction,
                        WordWrap = textInstance.WordWrap,
                        HorizontalAlignment = textInstance.HorizontalAlignment,
                        VerticalAlignment = textInstance.VerticalAlignment,
                        OverEdge = textInstance.OverEdge,
                        UnderEdge = textInstance.UnderEdge,
                        LeadingDistribution = textInstance.LeadingDistribution,
                    };
                    FrameTextInstances.FrameData[textIndex] = frameData;

                    FrameTextInstances.TextData[textIndex] = TextInstances.Texts[id];
                    break;
                }
                case ObjectType.RectObject:
                case ObjectType.Object:
                {
                    // Do nothing
                    break;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}