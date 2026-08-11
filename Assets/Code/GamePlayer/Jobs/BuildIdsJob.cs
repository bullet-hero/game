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

        /// <summary> Per-object opaque verdict from ShapeShaderResolver, resolved at level load.
        /// Missing means transparent - inframe objects and anything added outside the normal load
        /// path land there, which is the safe side. </summary>
        [ReadOnly] public NativeHashMap<ObjectId, bool> ShapeOpaque;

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

            // Until the Auto verdict exists every shape is classified transparent, so the opaque
            // range stays empty and the transparent one starts where it always did in the shared
            // index space. Phase 6 replaces the constant below with the per-object verdict; the
            // ranges, the clamps and the two Required counters are already in their final shape.
            var shapesTransparentBase = FrameIds.ShapeTransparentBase;
            var shapesTransparentCapacity = FrameIds.ShapesTransparentCapacity;
            var shapesOpaqueCapacity = FrameIds.ShapesOpaqueCapacity;
            var effectsCapacity = FrameIds.EffectsCapacity;
            var textsCapacity = FrameIds.TextsCapacity;

            int shapeOpaqueCount = 0, shapeTransparentCount = 0, effectIndex = 0, textIndex = 0;
            int requiredShapes = 0, requiredEffects = 0, requiredTexts = 0;
            for (var index = FrameIndex.Reserved; index < instanceCount; index++)
            {
                var instanceId = FrameIds.Ids[index];
                FrameIds.Id2Index.Add(instanceId, index);

                switch (ObjectTypes[instanceId])
                {
                    case ObjectType.ShapeObject:
                        requiredShapes++;
                        // Every dense per-type index space has its own capacity, independent of the
                        // instance one. An object that doesn't fit is marked Invalid instead of
                        // writing out of bounds - BuildInstancesJob/BuildInstancesParentingJob skip
                        // those, so it simply isn't rendered until the capacity grows.
                        // Which pool an object joins is decided ONLY here, by which index range it
                        // is handed. Its archetype cannot change afterwards, so a wrong answer is
                        // wrong for the whole frame - and a missing verdict deliberately reads as
                        // transparent, which renders correctly and merely gives up early-Z.
                        var wantsOpaque = ShapeOpaque.IsCreated
                                          && ShapeOpaque.TryGetValue(instanceId, out var opaque) && opaque;
                        if (wantsOpaque)
                        {
                            if (shapeOpaqueCount >= shapesOpaqueCapacity)
                            {
                                FrameIds.Index2ShapeIndex[index] = FrameIndex.Invalid;
                                break;
                            }
                            var opaqueIndex = shapeOpaqueCount;
                            FrameIds.Index2ShapeIndex[index] = opaqueIndex;
                            FrameIds.ShapeIndex2Index[opaqueIndex] = index;
                            shapeOpaqueCount++;
                            break;
                        }
                        if (shapeTransparentCount >= shapesTransparentCapacity)
                        {
                            FrameIds.Index2ShapeIndex[index] = FrameIndex.Invalid;
                            break;
                        }
                        var shapeIndex = shapesTransparentBase + shapeTransparentCount;
                        FrameIds.Index2ShapeIndex[index] = shapeIndex;
                        FrameIds.ShapeIndex2Index[shapeIndex] = index;
                        shapeTransparentCount++;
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
                    ref requiredShapes, ref requiredEffects, ref requiredTexts);
            }

            FrameIds.InstanceCount = instanceCount;
            FrameIds.ShapeOpaqueCount = shapeOpaqueCount;
            FrameIds.ShapeTransparentCount = shapeTransparentCount;
            FrameIds.EffectInstanceCount = effectIndex;
            FrameIds.TextInstanceCount = textIndex;
            FrameIds.AudioTrackCount = audioTrackCount;

            FrameIds.RequiredInstanceCount = requiredInstanceCount;
            // The demand split is approximated by the ratio actually placed this frame: the dropped
            // ids were never classified, and re-querying their verdict here would mean a second pass
            // over data the growth path is about to rebuild anyway.
            var placed = shapeOpaqueCount + shapeTransparentCount;
            if (placed <= 0)
            {
                FrameIds.RequiredShapeOpaqueCount = 0;
                FrameIds.RequiredShapeTransparentCount = requiredShapes;
            }
            else
            {
                var opaqueShare = (int)math.ceil(requiredShapes * (float)shapeOpaqueCount / placed);
                FrameIds.RequiredShapeOpaqueCount = opaqueShare;
                FrameIds.RequiredShapeTransparentCount = requiredShapes - opaqueShare;
            }
            FrameIds.RequiredEffectInstanceCount = requiredEffects;
            FrameIds.RequiredTextInstanceCount = requiredTexts;
            FrameIds.RequiredAudioTrackCount = FrameIds.AudioQueryScratch.Length;
        }

        private void CountDroppedTypes(int coreCount, int inframeCount,
            ref int requiredShapes, ref int requiredEffects, ref int requiredTexts)
        {
            for (var coreIndex = coreCount; coreIndex < FrameIds.QueryScratch.Length; coreIndex++)
                CountType(FrameIds.QueryScratch[coreIndex], ref requiredShapes, ref requiredEffects, ref requiredTexts);

            var skipped = 0;
            foreach (var inframeId in InframeIds)
            {
                if (skipped < inframeCount)
                {
                    skipped++;
                    continue;
                }
                CountType(inframeId, ref requiredShapes, ref requiredEffects, ref requiredTexts);
            }
        }
        private void CountType(ObjectId instanceId,
            ref int requiredShapes, ref int requiredEffects, ref int requiredTexts)
        {
            switch (ObjectTypes[instanceId])
            {
                case ObjectType.ShapeObject: requiredShapes++; break;
                case ObjectType.EffectObject: requiredEffects++; break;
                case ObjectType.TextObject: requiredTexts++; break;
            }
        }
    }
}
