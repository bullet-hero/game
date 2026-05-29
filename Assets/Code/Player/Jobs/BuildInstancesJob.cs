using System;
using BH.Core.Extensions;
using BH.Core.Models.Groups;
using BH.Player.Models;
using BH.Player.Models.Effects;
using BH.Player.Utils;
using BH.SDK.Models.Enum;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Extensions;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Jobs;
using FrameUtils = BH.Shared.Utils.FrameUtils;

namespace BH.Player.Jobs
{
#if BH_USE_BURST
    // TODO fix bug with visual effects, it disable by itself because burst compiler (see EffectMath.SetEffect)
    // [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildInstancesJob : IJobParallelFor
    {
        [ReadOnly] public LevelPlayer.FrameData Data;
        [ReadOnly] public float LayerCoefficient;
        
        public LevelFrameState State;
        
        [ReadOnly] public FastNoise Noise;
        [ReadOnly] public NativeHashMap<int, int> Id2ParentId;
        [ReadOnly] public InstancesGroup InstancesGroup;
        [ReadOnly] public TextureInstancesGroup TextureInstances;
        [ReadOnly] public EffectInstancesGroup EffectInstances;
        [ReadOnly] public TextInstancesGroup TextInstances;
        
        public void Execute(int index)
        {
            var id = State.FrameIds.Ids[index];
            var pid = Id2ParentId[id];
            var pIndex = State.FrameIds.Id2InstanceIndex[pid];
            State.FrameInstances.ParentFrameIndexes[index] = pIndex;
            
            var instance = InstancesGroup.Instances[id];
            var positionSlice = InstancesGroup.Positions.GetSlice(id);
            var layerSlice = InstancesGroup.Layers.GetSlice(id);
            var rotationSlice = InstancesGroup.Rotations.GetSlice(id);
            var scaleSlice = InstancesGroup.Scales.GetSlice(id);
            var sizeSlice = InstancesGroup.Sizes.GetSlice(id);
            var anchorMinSlice = InstancesGroup.AnchorsMin.GetSlice(id);
            var anchorMaxSlice = InstancesGroup.AnchorsMax.GetSlice(id);
            var pivotSlice = InstancesGroup.Pivots.GetSlice(id);

            var position = FrameMath.GetGlobalFloat2(Data.Frame, Data.Time,
                ref instance, ref positionSlice, ref Noise, defaults.position);
            var layer = FrameMath.GetGlobalInt(Data.Frame, Data.Time,
                ref instance, ref layerSlice, ref Noise, defaults.layer_int) * LayerCoefficient;
            var rotation = FrameMath.GetGlobalFloat(Data.Frame, Data.Time,
                ref instance, ref rotationSlice, ref Noise, defaults.rotation);
            var scale = FrameMath.GetGlobalFloat2(Data.Frame, Data.Time,
                ref instance, ref scaleSlice, ref Noise, defaults.scale);
            var size = FrameMath.GetGlobalFloat2(Data.Frame, Data.Time,
                ref instance, ref sizeSlice, ref Noise, defaults.size);
            var anchorMin = FrameMath.GetGlobalFloat2(Data.Frame, Data.Time,
                ref instance, ref anchorMinSlice, ref Noise, defaults.anchor_min);
            var anchorMax = FrameMath.GetGlobalFloat2(Data.Frame, Data.Time,
                ref instance, ref anchorMaxSlice, ref Noise, defaults.anchor_max);
            var pivot = FrameMath.GetGlobalFloat2(Data.Frame, Data.Time,
                ref instance, ref pivotSlice, ref Noise, defaults.pivot);

            var transform = new RectTransform2D(position, layer, rotation, scale, scale, anchorMin, anchorMax, pivot);
            
            State.FrameInstances.LocalTransforms[index] = transform;
            State.FrameInstances.VisibleMask[index] = instance.Visible;
            
            // Yes, very bad code, but if use it only in readonly, it's kinda safe
            ref var themeThemeRef = ref State.FrameTheme.GetUnsafeReadOnlyRef();
            
            switch (instance.Type)
            {
                case ObjectType.Texture:
                {
                    var textureIndex = State.FrameIds.Index2TextureIndex[index];
                    var textureObjectInstance = TextureInstances.TextureInstances[id];
                    var clrSlice = TextureInstances.ClrStates.GetSlice(id);
                    
                    State.FrameTextureInstances.TexturesClr[textureIndex] = FrameMath.GetGlobalColor(Data.Frame,
                        Data.Time, ref instance, ref clrSlice, ref Noise, ref themeThemeRef, defaults.color);
                    
                    State.FrameTextureInstances.MaterialIds[textureIndex] = 
                        TextureInstances.ResourceId2MaterialId[textureObjectInstance.TextureResourceId];

                    State.FrameTextureInstances.ColliderIds[textureIndex] = textureObjectInstance.ColliderId;
                    
                    break;
                }
                case ObjectType.Effect:
                {
                    var effectIndex = State.FrameIds.Index2EffectIndex[index];
                    var effectObjectInstance = EffectInstances.EffectInstances[id];

                    var localTime = FrameUtils.ToLocalTime(Data.Time, instance.StartTime);
                    var data = new EffectFrameData(localTime, ref effectObjectInstance.Core);
                    EffectMath.GetEffect(Data.Frame, ref effectObjectInstance, 
                        ref Noise, ref themeThemeRef, out var properties);
                    
                    State.FrameEffectInstances.EffectData[effectIndex] = data;
                    State.FrameEffectInstances.EffectProperties[effectIndex] = properties;
                    
                    break;
                }
                case ObjectType.Text:
                {
                    var textIndex = State.FrameIds.Index2TextIndex[index];
                    var textInstance = TextInstances.TextInstances[id];

                    var clrSlice = TextInstances.ClrStates.GetSlice(id);
                    var fontSizeSlice = TextInstances.FontSizeStates.GetSlice(id);
                    
                    var color = FrameMath.GetGlobalColor(Data.Frame, Data.Time, ref instance,
                        ref clrSlice, ref Noise, ref themeThemeRef, defaults.color);
                    var fontSize = FrameMath.GetGlobalFloat(Data.Frame, Data.Time, ref instance,
                        ref fontSizeSlice, ref Noise, TextRules.FontSize_Fallback);
                    
                    var frameData = new TextFrameData
                    {
                        Color = color,
                        Size = size,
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
                    State.FrameTextInstances.FrameData[textIndex] = frameData;

                    State.FrameTextInstances.TextData[textIndex] = TextInstances.Texts[id];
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