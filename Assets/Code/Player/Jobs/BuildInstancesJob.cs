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
using BH.Shared.Utils;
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
            var posSlice = InstancesGroup.PosStates.GetSlice(id);
            var rotSlice = InstancesGroup.RotStates.GetSlice(id);
            var scaSlice = InstancesGroup.ScaStates.GetSlice(id);
            
            ref var themeThemeRef = ref State.FrameTheme.GetUnsafeReadOnlyRef();
            
            var transform = new InstanceTransform
            {
                // Pos = FrameMath.GetGlobalPos(Data.Frame, Data.Time, ref instance, ref posSlice, ref Noise),
                Rot = FrameMath.GetGlobalRot(Data.Frame, Data.Time, ref instance, ref rotSlice, ref Noise),
                Sca = FrameMath.GetGlobalSca(Data.Frame, Data.Time, ref instance, ref scaSlice, ref Noise),
                LayerZ = instance.Layer * LayerCoefficient,
                // Anchor = FrameMath.GetGlobalPos(Data.Frame, Data.Time, ref instance, ref posSlice, ref Noise),
                Pivot = instance.Pivot.GetFloat2(ref Noise, instance.StartFrame),
            };
            FrameMath.GetGlobalPos(Data.Frame, Data.Time, ref instance, 
                ref posSlice, ref Noise, out transform.Pos, out transform.Anchor);
            
            if (pid == IdRules.CameraObjectId) // camera applied to transform here, it's faster
                transform.Apply(State.FrameCamera.Value);
            
            State.FrameInstances.LocalTransforms[index] = transform;
            State.FrameInstances.VisibleMask[index] = instance.Visible;
            
            switch (instance.Type)
            {
                case ObjectType.Texture:
                {
                    var textureIndex = State.FrameIds.Index2TextureIndex[index];
                    var textureObjectInstance = TextureInstances.TextureInstances[id];
                    var clrSlice = TextureInstances.ClrStates.GetSlice(id);
                    
                    // Yes, very bad code, but if use it only in readonly, it's kinda safe
                    State.FrameTextureInstances.TexturesClr[textureIndex] = FrameMath.GetGlobalClr(Data.Frame,
                        Data.Time, ref instance, ref clrSlice, ref Noise, ref themeThemeRef);
                    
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

                    var sizeSlice = TextInstances.SizeStates.GetSlice(id);
                    var clrSlice = TextInstances.ClrStates.GetSlice(id);
                    var fontSizeSlice = TextInstances.FontSizeStates.GetSlice(id);
                    
                    var size = FrameMath.GetGlobalSca(Data.Frame, Data.Time, ref instance,
                        ref sizeSlice, ref Noise);
                    var color = FrameMath.GetGlobalClr(Data.Frame, Data.Time, ref instance,
                        ref clrSlice, ref Noise, ref themeThemeRef);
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
                case ObjectType.Object:
                {
                    // Do nothing
                    break;
                }
                default:
                {
                    throw new ArgumentOutOfRangeException();
                }
            }
        }
    }
}