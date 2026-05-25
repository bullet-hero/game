using System;
using BH.Core.Models.Groups;
using BH.Player.Models.Groups;
using BH.SDK.Models.Enum;
using BH.SDK.Rules;
using Unity.Jobs;
using vertoker.UnityIntervalTree.Native;

namespace BH.Player.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildIdsJob : IJob
    {
        public LevelPlayer.FrameData Data;
        public IdsFrameGroup FrameIds;
        
        public IdsGroup Ids;
        public InstancesGroup Instances;
        public InframeInstancesGroup InframeInstances;
        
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
            FrameIds.Id2InstanceIndex.Add(IdRules.CameraObjectId, IdRules.InvalidInstanceIndex);
            FrameIds.Id2InstanceIndex.Add(IdRules.LocalPlayerObjectId, IdRules.InvalidInstanceIndex);

            int textureIndex = 0, effectIndex = 0, textIndex = 0;
            for (var instanceIndex = 0; instanceIndex < instanceCount; instanceIndex++)
            {
                var instanceId = FrameIds.Ids[instanceIndex];
                FrameIds.Id2InstanceIndex.Add(instanceId, instanceIndex);
                
                switch (Instances.Instances[instanceId].Type)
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

            var inframeCount = InframeInstances.TextureInstances.Count;
            for (var inframeIndex = instanceCount; inframeIndex < inframeCount; inframeIndex++)
            {
                var instanceIndex = instanceCount + inframeIndex;
                // TODO finish design for inframe objects, too hard to implement
            }

            FrameIds.InstanceCount = instanceCount;
            FrameIds.TextureInstanceCount = textureIndex;
            FrameIds.EffectInstanceCount = effectIndex;
            FrameIds.TextInstanceCount = textIndex;
            FrameIds.AudioTrackCount = audioTrackCount;
            FrameIds.InframeTextureCount = InframeInstances.TextureInstances.Count;
        }
    }
}