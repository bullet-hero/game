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

        // Read for two things that have to stay consistent with each other: Shaders is the opaque
        // verdict (missing means transparent - inframe objects and anything added outside the normal
        // load path land there, which is the safe side), and the material/mesh maps build the sort
        // key. The key deliberately goes through BuildInstancesJob.GetMaterialId rather than
        // re-deriving the material here, so the order this job sorts into and the material that job
        // draws with can never come from two different rules.

        /// <summary> The whole shape group: the opaque verdict plus the material/mesh lookups. </summary>
        [ReadOnly] public ShapeInstancesGroup ShapeInstances;

        /// <summary> Colliders Only: level shapes draw as their colliders (see CollidersOnlyMath). </summary>
        [ReadOnly] public bool CollidersOnly;

        /// <summary> Colliders Only with alpha: every level shape draws through the transparent material. </summary>
        [ReadOnly] public bool CollidersOnlyTransparent;

        public IdsFrameGroup FrameIds;

        public void Execute()
        {
            // core block (2) - queried into a self-growing scratch list, never straight into Ids:
            // a frame can hold more objects than the current capacity, and the interval tree this
            // index replaced wrote out of bounds when queried straight into a NativeArray. The scratch list also reports the exact demand for free -
            // that's what drives capacity growth in LevelPlayer.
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
                        // Every dense per-type index space has its own capacity, independent of the
                        // instance one. An object that doesn't fit is marked Invalid instead of
                        // writing out of bounds - BuildInstancesJob/BuildInstancesParentingJob skip
                        // those, so it simply isn't rendered until the capacity grows.
                        // Which pool an object joins is decided ONLY here, by which index range it
                        // is handed. Its archetype cannot change afterwards, so a wrong answer is
                        // wrong for the whole frame - and a missing verdict deliberately reads as
                        // transparent, which renders correctly and merely gives up early-Z.
                        // Colliders Only with alpha sends every level shape to the transparent pool,
                        // because its material is transparent.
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
                            // Collected rather than assigned: which dense index this object gets
                            // depends on the sort below, and the sort needs the whole frame first.
                            // The capacity test above still runs in arrival order, so WHICH objects
                            // are dropped on overflow is unchanged - only their order is.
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

            // The whole point of the collect-then-sort: equal (material, mesh) pairs end up on
            // adjacent dense indices, adjacent indices sit in the same ECS chunk, and Entities
            // Graphics can only merge a draw inside one chunk. Arrival order left every chunk holding
            // a random mix of the 80 shape meshes, which is how 1000 shapes became 968 draw calls.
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

        // Both lookups fall back to a valid key rather than throwing: this is a SORT key, and an
        // object whose texture or shape cannot be resolved still has to get an index - it just sorts
        // next to the others that could not be resolved either. Rendering decides separately what a
        // missing shape looks like (nothing, see BuildInstancesJob).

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
