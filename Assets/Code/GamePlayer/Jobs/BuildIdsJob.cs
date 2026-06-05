using System;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.GamePlayer.Models.Groups;
using BH.SDK.Models.Enum;
using BH.SDK.Rules;
using Unity.Collections;
using Unity.Jobs;
using vertoker.UnityIntervalTree.Native;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildIdsJob : IJob
    {
        public FrameData Data;
        
        public IdsGroup Ids;
        
        [ReadOnly] public InstancesGroup Instances;
        
        public IdsFrameGroup FrameIds;
        
        public void Execute()
        {
            Ids.Frame2Id.Query(Data.Frame, ref FrameIds.Ids, out var instanceCount);
            Ids.Audio2Id.Query(Data.Frame, ref FrameIds.AudioIds, out var audioTrackCount);

            // inframe block
            foreach (var inframeId in Ids.InframeIds)
            {
                FrameIds.Ids[instanceCount] = inframeId;
                instanceCount++;
            }
            
            FrameIds.Id2InstanceIndex.Clear();
            // reserved objects by game
            FrameIds.Id2InstanceIndex.Add(IdRules.NullObjectId, IdRules.InvalidInstanceIndex);
            FrameIds.Id2InstanceIndex.Add(IdRules.CameraObjectId, IdRules.CameraInstanceIndex);
            FrameIds.ParentFrameIndexes[IdRules.CameraInstanceIndex] = IdRules.InvalidInstanceIndex;
            const int reservedInstances = 1;
            
            int textureIndex = 0, effectIndex = 0, textIndex = 0;
            for (var index = 0; index < instanceCount; index++)
            {
                var instanceId = FrameIds.Ids[index];
                var instanceIndex = index + reservedInstances;
                FrameIds.Id2InstanceIndex.Add(instanceId, instanceIndex);
                
                switch (Instances.Instances[instanceId].type)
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
                    case ObjectType.RectObject:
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
            FrameIds.AudioTrackCount = audioTrackCount;
        }
    }
}