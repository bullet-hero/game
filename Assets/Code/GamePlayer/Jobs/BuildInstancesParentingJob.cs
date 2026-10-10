using System;
using BH.Core.Models.Primitives;
using BH.GamePlayer.Models.Groups;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Transforms;
using Unity.Assertions;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildInstancesParentingJob : IJobParallelFor
    {
        [ReadOnly] public int MaxChildInherit;
        
        [ReadOnly] public IdsFrameGroup FrameIds;
        
        public NativeArray<ObjectType> FrameObjectTypes;
        [ReadOnly] public NativeArray<bool> LocalActiveMasks;
        [ReadOnly] public NativeArray<RectTransform2D> LocalTransforms;
        
        public NativeArray<bool> GlobalActiveMasks;
        public NativeArray<RectTransform2D> GlobalTransforms;
        
        [NativeDisableParallelForRestriction]
        public NativeArray<bool> ShapeVisibles;
        [NativeDisableParallelForRestriction]
        public NativeArray<float4x4> ShapeMatrices;

        // The effect RESOURCE's own Render flag, folded with the composed Active here (same two-questions
        // shape as ShapeVisibles): Active is per OBJECT and Render per EffectData, and only this job knows
        // the composition.
        [NativeDisableParallelForRestriction]
        public NativeArray<bool> EffectRenders;

        // Written by BuildInstancesJob. "Is this object drawn" is two questions: Active (composes down the
        // chain) and "does its ShapeId resolve to a mesh" (zero = no mesh: draws nothing, keeps its slot,
        // still collides).
        [ReadOnly] public NativeArray<int> MeshIds;

        /// <summary> Colliders Only hides every level effect; inframe ones (the avatar's) stay. Not
        /// LevelPlayer.EffectsActive, which settings rewrite and which would hide the avatar's too. </summary>
        [ReadOnly] public bool CollidersOnly;

        // MaxChildInherit is enforced by the loop condition, not the assertion below: [Conditional] drops the
        // assertion from player builds while childIndexStack keeps its size. The message MUST stay a literal,
        // or the Editor builds a string per chain step per frame.
        private const string TooDeepMessage =
            "Parent chain is deeper than LevelPlayerSettings.MaxChildInherit - " +
            "this object is composed against a mid-chain ancestor, not its real root";

        public void Execute(int index)
        {
            Span<int> childIndexStack = stackalloc int[MaxChildInherit];
            var stackCounter = 0;

            var currentIndex = index;
            while (stackCounter < MaxChildInherit)
            {
                var parentIndex = FrameIds.ParentFrameIndexes[currentIndex];
                if (parentIndex == FrameIndex.Invalid) break;

                childIndexStack[stackCounter++] = currentIndex;
                currentIndex = parentIndex;
            }

            // Walked to a real root => passes. Stopped on the cap with a parent still above => fires.
            Assert.IsTrue(FrameIds.ParentFrameIndexes[currentIndex] == FrameIndex.Invalid, TooDeepMessage);

            var transform = LocalTransforms[currentIndex];
            var visible = LocalActiveMasks[currentIndex];
            while (stackCounter > 0)
            {
                var childIndex = childIndexStack[--stackCounter];
                
                var parentTransform = transform;
                transform = LocalTransforms[childIndex];
                transform.Apply(parentTransform);
                
                var childVisible = LocalActiveMasks[childIndex];
                visible = visible && childVisible;
            }
            
            GlobalTransforms[index] = transform;
            GlobalActiveMasks[index] = visible;

            // special optimization for texture processing (phones are struggling)
            if (FrameObjectTypes[index] == ObjectType.ShapeObject)
            {
                // Invalid means the texture index space was full this frame and this object was
                // dropped from it (see BuildIdsJob).
                var shapeInstanceIndex = FrameIds.Index2ShapeIndex[index];
                if (shapeInstanceIndex != FrameIndex.Invalid)
                {
                    // Deterministic depth tie-break on the COMPOSED transform, ordinal from ObjectId (a frame
                    // index moves: flicker). It must never reach RandomSource, so it lands AFTER
                    // GlobalTransforms.
                    transform.layer += GetLayerZOffset(FrameIds.Ids[index]);

                    ShapeMatrices[shapeInstanceIndex] = transform.GetRootMatrix();
                    ShapeVisibles[shapeInstanceIndex] = visible && MeshIds[shapeInstanceIndex] != 0;
                }
            }
            // EffectsProvider.SyncRender drives the pool slot's enabled bit off this array, so an inactive
            // effect costs no spawn, no simulation and no draw - the state an authored Render = false lands
            // in.
            else if (FrameObjectTypes[index] == ObjectType.EffectObject)
            {
                var effectIndex = FrameIds.Index2EffectIndex[index];
                if (effectIndex != FrameIndex.Invalid)
                    EffectRenders[effectIndex] = EffectRenders[effectIndex] && visible
                                                 && (!CollidersOnly || FrameIds.Ids[index].IsInframe());
            }
        }

        // Opaque pairs at one depth defeat early-Z; transparent pairs tie in the depth sort and are reordered
        // by the unstable dense index. INFRAME OBJECTS ARE EXEMPT. Why, and the bound: GamePlayer/CLAUDE.md.

        /// <summary> The deterministic depth tie-break for one object; zero for inframe objects,
        /// which place themselves. </summary>
        public static float GetLayerZOffset(ObjectId objectId)
            => objectId.IsInframe()
                ? 0f
                : (uint)objectId.value % ValueRules.LayerZOffsetCount * ValueRules.LayerZOffsetStep;
    }
}