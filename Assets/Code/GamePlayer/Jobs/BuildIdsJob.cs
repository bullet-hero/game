using System;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildIdsJob : IJob
    {
        [ReadOnly] public FrameData Data;

        /// <summary> The frame the audio tracks are queried at; <c>FrameRules.NoFrame</c> (the
        /// default) means <c>Data.Frame</c>. Differs only while LevelPlayer's audio clock runs. </summary>
        [ReadOnly] public int AudioFrame;

        public NativeIntervalIndex<ObjectId> Frame2Id;
        public NativeIntervalIndex<AudioId> Audio2Id;
        [ReadOnly] public NativeHashSet<ObjectId> InframeIds;

        [ReadOnly] public NativeHashMap<ObjectId, ObjectType> ObjectTypes;

        // Shaders is the opaque verdict (missing = transparent, the safe side) and the maps build the sort
        // key. The key goes through BuildInstancesJob.GetMaterialId, so the sort order and the drawn material
        // can never come from two different rules.

        /// <summary> The whole shape group: the opaque verdict plus the material/mesh lookups. </summary>
        [ReadOnly] public ShapeInstancesGroup ShapeInstances;

        /// <summary> Colliders Only: level shapes draw as their colliders (see CollidersOnlyMath). </summary>
        [ReadOnly] public bool CollidersOnly;

        /// <summary> Colliders Only with alpha: every level shape draws through the transparent material. </summary>
        [ReadOnly] public bool CollidersOnlyTransparent;

        public IdsFrameGroup FrameIds;

        public void Execute()
        {
            // core block (2) - queried into a self-growing scratch list, never straight into Ids: a frame can
            // hold more objects than the capacity. The scratch list also reports the exact demand that drives
            // growth in LevelPlayer.
            Frame2Id.Query(Data.Frame, ref FrameIds.QueryScratch);
            Audio2Id.Query(AudioFrame != FrameRules.NoFrame ? AudioFrame : Data.Frame, ref FrameIds.AudioQueryScratch);
            FrameIds.ShapeOpaqueOrder.Clear();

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

            var shapesTransparentBase = FrameIds.ShapeTransparentBase;
            var shapesTransparentCapacity = FrameIds.ShapesTransparentCapacity;
            var shapesOpaqueCapacity = FrameIds.ShapesOpaqueCapacity;
            var effectsCapacity = FrameIds.EffectsCapacity;
            var textsCapacity = FrameIds.TextsCapacity;

            int shapeTransparentCount = 0, effectIndex = 0, textIndex = 0;
            int requiredShapes = 0, requiredEffects = 0, requiredTexts = 0;
            for (var index = FrameIndex.Reserved; index < instanceCount; index++)
            {
                var instanceId = FrameIds.Ids[index];
                FrameIds.Id2Index.Add(instanceId, index);

                switch (ObjectTypes[instanceId])
                {
                    case ObjectType.ShapeObject:
                        requiredShapes++;
                        // Each dense per-type index space has its own capacity: an object that does not fit
                        // is marked Invalid (later jobs skip it). The pool is decided ONLY here, by the index
                        // range handed out; a missing verdict reads as transparent.
                        var wantsOpaque = ShapeInstances.Shaders.IsCreated
                                          && ShapeInstances.Shaders.TryGetValue(instanceId, out var opaque) && opaque
                                          && !(CollidersOnly && CollidersOnlyTransparent && !instanceId.IsInframe());
                        if (wantsOpaque)
                        {
                            if (FrameIds.ShapeOpaqueOrder.Length >= shapesOpaqueCapacity)
                            {
                                FrameIds.Index2ShapeIndex[index] = FrameIndex.Invalid;
                                break;
                            }
                            // Collected, not assigned: the dense index depends on the sort below. The
                            // capacity test above still runs in arrival order, so WHICH objects overflow is
                            // unchanged.
                            FrameIds.ShapeOpaqueOrder.Add(new ShapeBatchOrder(
                                GetBatchMaterialId(instanceId), GetBatchMeshId(instanceId), index));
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

            // Equal (material, mesh) pairs land on adjacent dense indices, i.e. the same ECS chunk, which is
            // the only place Entities Graphics merges draws (968 draws for 1000 shapes unsorted:
            // ShapeBatchOrder).
            FrameIds.ShapeOpaqueOrder.Sort();
            var shapeOpaqueCount = FrameIds.ShapeOpaqueOrder.Length;
            for (var opaqueIndex = 0; opaqueIndex < shapeOpaqueCount; opaqueIndex++)
            {
                var frameIndex = FrameIds.ShapeOpaqueOrder[opaqueIndex].FrameIndex;
                FrameIds.Index2ShapeIndex[frameIndex] = opaqueIndex;
                FrameIds.ShapeIndex2Index[opaqueIndex] = frameIndex;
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

        // Both lookups fall back to a valid key rather than throwing: this is a SORT key, and an object whose
        // texture or shape cannot be resolved still needs an index. Rendering decides what a missing shape
        // shows.

        /// <summary> The batch material this object will draw with, via the same rule the render job uses. </summary>
        private int GetBatchMaterialId(ObjectId objectId)
        {
            if (CollidersOnly && !objectId.IsInframe())
                return CollidersOnlyMath.GetMaterialId(ShapeInstances, objectId, CollidersOnlyTransparent);

            var textureId = ShapeInstances.Textures.TryGetValue(objectId, out var id)
                ? id
                : TextureResourceId.Null;
            return BuildInstancesJob.GetMaterialId(ShapeInstances, objectId, textureId);
        }

        /// <summary> The batch mesh this object will draw with; 0 is "no mesh", same as the render job. </summary>
        private int GetBatchMeshId(ObjectId objectId)
        {
            if (CollidersOnly && !objectId.IsInframe())
            {
                var collider = ShapeInstances.Colliders.TryGetValue(objectId, out var colliderId)
                    ? colliderId
                    : default; // ShapeId.Null, without a static readonly load in Burst
                return CollidersOnlyMath.GetColliderMeshId(ShapeInstances, collider);
            }

            if (!ShapeInstances.Shapes.TryGetValue(objectId, out var shapeId)) return 0;
            return ShapeInstances.ShapeId2MeshId.TryGetValue(shapeId, out var meshId) ? meshId : 0;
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
