using System;
using BH.Player.Models.Groups;
using BHSDK.Models.Enum;
using Core.Models.Groups;
using Unity.Burst;
using Unity.Jobs;

using vertoker.UnityIntervalTree.Native;
using Object = BHSDK.Models.Base.Object;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct BuildIdsJob : IJob
    {
        public LevelFrameData Data;
        public IdsFrameGroup FrameIds;
        
        public IdsGroup Ids;
        public ObjectsGroup Objects;
        public AudioGroup Audio;
        
        public void Execute()
        {
            Ids.Frame2Id.Query(Data.Frame, ref FrameIds.Ids, out var instanceCount);
            Ids.Frame2AudioId.Query(Data.Frame, ref FrameIds.AudioIds, out var trackCount);
            
            FrameIds.Id2InstanceIndex.Clear();
            
            // reserved objects by game
            FrameIds.Id2InstanceIndex.Add(Object.UndefinedId, Object.UndefinedFrameIndex);
            FrameIds.Id2InstanceIndex.Add(Object.CameraId, Object.CameraId);

            int textureIndex = 0, effectIndex = 0, textIndex = 0;
            for (var instanceIndex = 0; instanceIndex < instanceCount; instanceIndex++)
            {
                var instanceId = FrameIds.Ids[instanceIndex];
                FrameIds.Id2InstanceIndex.Add(instanceId, instanceIndex);
                
                switch (Objects.Instances[instanceId].Type)
                {
                    case ObjectType.Texture:
                        FrameIds.Index2TextureIndex[instanceIndex] = textureIndex;
                        FrameIds.TextureIndex2Index[textureIndex] = instanceIndex;
                        textureIndex++;
                        break;
                    case ObjectType.Effect:
                        FrameIds.Index2EffectIndex[instanceIndex] = effectIndex;
                        FrameIds.EffectIndex2Index[effectIndex] = instanceIndex;
                        effectIndex++;
                        break;
                    case ObjectType.Text:
                        FrameIds.Index2TextIndex[instanceIndex] = textIndex;
                        FrameIds.TextIndex2Index[textIndex] = instanceIndex;
                        textIndex++;
                        break;
                    case ObjectType.Object:
                        // Do nothing
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }

            FrameIds.InstanceCount = instanceCount;
            FrameIds.TextureInstanceCount = textureIndex;
            FrameIds.EffectInstanceCount = effectIndex;
            FrameIds.TextInstanceCount = textIndex;
            FrameIds.TrackCount = trackCount;
        }
    }
}