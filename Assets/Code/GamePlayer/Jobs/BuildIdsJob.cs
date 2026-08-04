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
using Unity.Mathematics;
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
            // core block (2) - queried into a self-growing scratch list, never straight into Ids:
            // the NativeArray overload of Query has no bounds check of its own (see
            // NativeTreeExtensions), so a frame holding more objects than the current capacity used
            // to write out of bounds. The scratch list also reports the exact demand for free -
            // that's what drives capacity growth in LevelPlayer.
            Frame2Id.Query(Data.Frame, ref FrameIds.QueryScratch);
            Audio2Id.Query(Data.Frame, ref FrameIds.AudioQueryScratch);

            var instancesCapacity = FrameIds.InstancesCapacity;

            // reserved block (1)
            FrameIds.Ids[FrameIndex.Camera] = ObjectId.Null;
            var instanceCount = FrameIndex.Reserved;

            // core block (2)
            var coreCount = math.min(FrameIds.QueryScratch.Length, instancesCapacity - instanceCount);
            for (var coreIndex = 0; coreIndex < coreCount; coreIndex++)
            {
                FrameIds.Ids[instanceCount] = FrameIds.QueryScratch[coreIndex];
                instanceCount++;
            }

            // inframe block (3)
            var inframeCount = 0;
            foreach (var inframeId in InframeIds)
            {
                if (instanceCount >= instancesCapacity) break;
                FrameIds.Ids[instanceCount] = inframeId;
                instanceCount++;
                inframeCount++;
            }

            // audio block
            var audioTrackCount = math.min(FrameIds.AudioQueryScratch.Length, FrameIds.TracksCapacity);
            for (var audioIndex = 0; audioIndex < audioTrackCount; audioIndex++)
                FrameIds.AudioIds[audioIndex] = FrameIds.AudioQueryScratch[audioIndex];

            // reserved objects by game
            FrameIds.Id2Index.Clear();
            FrameIds.Id2Index.Add(ObjectId.Null, FrameIndex.Invalid);
            FrameIds.Id2Index.Add(ObjectId.Camera, FrameIndex.Camera);

            // Camera.type = RectObject (id = IdRules.Camera, instanceIndex = IdRules.Camera)

            var texturesCapacity = FrameIds.TexturesCapacity;
            var effectsCapacity = FrameIds.EffectsCapacity;
            var textsCapacity = FrameIds.TextsCapacity;

            int textureIndex = 0, effectIndex = 0, textIndex = 0;
            int requiredTextures = 0, requiredEffects = 0, requiredTexts = 0;
            for (var index = FrameIndex.Reserved; index < instanceCount; index++)
            {
                var instanceId = FrameIds.Ids[index];
                FrameIds.Id2Index.Add(instanceId, index);

                switch (ObjectTypes[instanceId])
                {
                    case ObjectType.TextureObject:
                        requiredTextures++;
                        // Every dense per-type index space has its own capacity, independent of the
                        // instance one. An object that doesn't fit is marked Invalid instead of
                        // writing out of bounds - BuildInstancesJob/BuildInstancesParentingJob skip
                        // those, so it simply isn't rendered until the capacity grows.
                        if (textureIndex >= texturesCapacity)
                        {
                            FrameIds.Index2TextureIndex[index] = FrameIndex.Invalid;
                            break;
                        }
                        FrameIds.Index2TextureIndex[index] = textureIndex;
                        FrameIds.TextureIndex2Index[textureIndex] = index;
                        textureIndex++;
                        break;
                    case ObjectType.EffectObject:
                        requiredEffects++;
                        if (effectIndex >= effectsCapacity)
                        {
                            FrameIds.Index2EffectIndex[index] = FrameIndex.Invalid;
                            break;
                        }
                        FrameIds.Index2EffectIndex[index] = effectIndex;
                        FrameIds.EffectIndex2Index[effectIndex] = index;
                        effectIndex++;
                        break;
                    case ObjectType.TextObject:
                        requiredTexts++;
                        if (textIndex >= textsCapacity)
                        {
                            FrameIds.Index2TextIndex[index] = FrameIndex.Invalid;
                            break;
                        }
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

            var requiredInstanceCount = FrameIndex.Reserved + FrameIds.QueryScratch.Length + InframeIds.Count;
            if (requiredInstanceCount > instanceCount)
            {
                // Ids that didn't fit were never classified above, so their per-type demand has to be
                // counted separately - without it growing the capacity would take several Build
                // iterations (and several reallocations) to converge on the real numbers.
                CountDroppedTypes(coreCount, inframeCount,
                    ref requiredTextures, ref requiredEffects, ref requiredTexts);
            }

            FrameIds.InstanceCount = instanceCount;
            FrameIds.TextureInstanceCount = textureIndex;
            FrameIds.EffectInstanceCount = effectIndex;
            FrameIds.TextInstanceCount = textIndex;
            FrameIds.AudioTrackCount = audioTrackCount;

            FrameIds.RequiredInstanceCount = requiredInstanceCount;
            FrameIds.RequiredTextureInstanceCount = requiredTextures;
            FrameIds.RequiredEffectInstanceCount = requiredEffects;
            FrameIds.RequiredTextInstanceCount = requiredTexts;
            FrameIds.RequiredAudioTrackCount = FrameIds.AudioQueryScratch.Length;
        }

        private void CountDroppedTypes(int coreCount, int inframeCount,
            ref int requiredTextures, ref int requiredEffects, ref int requiredTexts)
        {
            for (var coreIndex = coreCount; coreIndex < FrameIds.QueryScratch.Length; coreIndex++)
                CountType(FrameIds.QueryScratch[coreIndex], ref requiredTextures, ref requiredEffects, ref requiredTexts);

            var skipped = 0;
            foreach (var inframeId in InframeIds)
            {
                if (skipped < inframeCount)
                {
                    skipped++;
                    continue;
                }
                CountType(inframeId, ref requiredTextures, ref requiredEffects, ref requiredTexts);
            }
        }
        private void CountType(ObjectId instanceId,
            ref int requiredTextures, ref int requiredEffects, ref int requiredTexts)
        {
            switch (ObjectTypes[instanceId])
            {
                case ObjectType.TextureObject: requiredTextures++; break;
                case ObjectType.EffectObject: requiredEffects++; break;
                case ObjectType.TextObject: requiredTexts++; break;
            }
        }
    }
}
