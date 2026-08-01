using System;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.GamePlayer.Models.Groups;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Primitives;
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
        
        public NativeQuickIntervalTree<int, ObjectId> Frame2Id;
        public NativeQuickIntervalTree<int, AudioId> Audio2Id;
        [ReadOnly] public NativeHashSet<ObjectId> InframeIds;

        [ReadOnly] public NativeHashMap<ObjectId, ObjectType> ObjectTypes;
        
        public IdsFrameGroup FrameIds;
        
        public void Execute()
        {
            // core block (2)
            const int subStart = FrameIndex.Reserved;
            var subLength = FrameIds.Ids.Length - subStart;
            var subIds = FrameIds.Ids.GetSubArray(subStart, subLength);
            
            Frame2Id.Query(Data.Frame, ref subIds, out var instanceCount);
            Audio2Id.Query(Data.Frame, ref FrameIds.AudioIds, out var audioTrackCount);
            
            // reserved block (1)
            FrameIds.Ids[FrameIndex.Camera] = ObjectId.Null;
            instanceCount += FrameIndex.Reserved;
            
            // inframe block (3)
            foreach (var inframeId in InframeIds)
            {
                FrameIds.Ids[instanceCount] = inframeId;
                instanceCount++;
            }
            
            // reserved objects by game
            FrameIds.Id2Index.Clear();
            FrameIds.Id2Index.Add(ObjectId.Null, FrameIndex.Invalid);
            FrameIds.Id2Index.Add(ObjectId.Camera, FrameIndex.Camera);

            // Camera.type = RectObject (id = IdRules.Camera, instanceIndex = IdRules.Camera)
            
            int textureIndex = 0, effectIndex = 0, textIndex = 0;
            for (var index = FrameIndex.Reserved; index < instanceCount; index++)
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
                    case ObjectType.PrefabObject:
                        // Do nothing - a placement is a pure transform anchor, same as a bare RectObject.
                        break;
                    default: throw new ArgumentOutOfRangeException();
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