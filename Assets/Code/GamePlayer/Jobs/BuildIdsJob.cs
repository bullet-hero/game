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
        [ReadOnly] public FrameData Data;
        
        public NativeQuickIntervalTree<int, int> Frame2Id;
        public NativeQuickIntervalTree<int, int> Audio2Id;
        [ReadOnly] public NativeHashSet<int> InframeIds;

        [ReadOnly] public NativeHashMap<int, ObjectType> ObjectTypes;
        
        public IdsFrameGroup FrameIds;
        
        public void Execute()
        {
            // core block
            const int subStart = IdRules.ReservedFrameIndexes;
            var subLength = FrameIds.Ids.Length - subStart;
            var subIds = FrameIds.Ids.GetSubArray(subStart, subLength);
            
            Frame2Id.Query(Data.Frame, ref subIds, out var instanceCount);
            Audio2Id.Query(Data.Frame, ref FrameIds.AudioIds, out var audioTrackCount);

            // reserved block
            FrameIds.Ids[IdRules.CameraFrameIndex] = IdRules.NullObjectId;
            instanceCount += IdRules.ReservedFrameIndexes;
            
            // inframe block
            foreach (var inframeId in InframeIds)
            {
                FrameIds.Ids[instanceCount] = inframeId;
                instanceCount++;
            }
            
            // reserved objects by game
            FrameIds.Id2Index.Clear();
            FrameIds.Id2Index.Add(IdRules.NullObjectId, IdRules.InvalidFrameIndex);
            FrameIds.Id2Index.Add(IdRules.CameraObjectId, IdRules.CameraFrameIndex);

            // Camera.type = RectObject (id = IdRules.CameraObjectId, instanceIndex = IdRules.CameraFrameIndex)
            
            int textureIndex = 0, effectIndex = 0, textIndex = 0;
            for (var index = IdRules.ReservedFrameIndexes; index < instanceCount; index++)
            {
                var instanceId = FrameIds.Ids[index];
                FrameIds.Id2Index.Add(instanceId, index);
                
                switch (ObjectTypes[instanceId])
                {
                    case ObjectType.TextureObject:
                        FrameIds.Index2TextureIndex[index] = textureIndex;
                        FrameIds.TextureIndex2Index[textureIndex] = index;
                        textureIndex++;
                        break;
                    case ObjectType.EffectObject:
                        FrameIds.Index2EffectIndex[index] = effectIndex;
                        FrameIds.EffectIndex2Index[effectIndex] = index;
                        effectIndex++;
                        break;
                    case ObjectType.TextObject:
                        FrameIds.Index2TextIndex[index] = textIndex;
                        FrameIds.TextIndex2Index[textIndex] = index;
                        textIndex++;
                        break;
                    case ObjectType.RectObject:
                        // Do nothing
                        break;
                    default: throw new ArgumentOutOfRangeException();
                }
            }
            
            FrameIds.RectInstanceCount = instanceCount;
            FrameIds.TextureInstanceCount = textureIndex;
            FrameIds.EffectInstanceCount = effectIndex;
            FrameIds.TextInstanceCount = textIndex;
            FrameIds.AudioTrackCount = audioTrackCount;
        }
    }
}