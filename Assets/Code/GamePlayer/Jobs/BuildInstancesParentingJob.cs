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

        // Written by BuildInstancesJob as the effect RESOURCE's own Render flag, folded together
        // with the composed Active here - the same two-questions shape ShapeVisibles has. Active is
        // per OBJECT and Render is per EffectData, so an effect placed twice with one copy switched
        // off needs both, and only this job knows the composed answer.
        [NativeDisableParallelForRestriction]
        public NativeArray<bool> EffectRenders;

        // Read-only here, written by BuildInstancesJob. Needed because "is this object drawn" is two
        // questions now: Active (which composes down the chain, above) and "does its ShapeId resolve
        // to a mesh" - a Null or dangling shape draws nothing while the object itself stays alive,
        // keeps its slot, and goes on colliding. Zero is the no-mesh value.
        [ReadOnly] public NativeArray<int> MeshIds;

        /// <summary> Colliders Only hides every level effect; inframe ones (the avatar's) stay. Not
        /// LevelPlayer.EffectsActive, which settings rewrite and which would hide the avatar's too. </summary>
        [ReadOnly] public bool CollidersOnly;

        // MaxChildInherit is enforced by the loop condition rather than by the assertion below,
        // because [Conditional("UNITY_ASSERTIONS")] takes the assertion out of player builds while
        // childIndexStack stays a MaxChildInherit-sized stackalloc - an over-deep chain would then
        // run off the end of it. Stopping at the cap composes the object against a mid-chain
        // ancestor instead of its true root: wrong, but bounded, which is the right failure mode for
        // a per-frame render path. The assertion still reports it in the Editor.
        //
        // Its message MUST stay a literal. [Conditional] only elides the call - and with it the
        // argument evaluation - when the symbol is undefined, so in the Editor an interpolated
        // message is built on every iteration of every instance's chain walk, every frame. That was
        // a managed string allocation per parented object per frame from inside a parallel job
        // (visible as GC.Alloc under ExecuteJobFunction), enough to force a gen0 collection every
        // few seconds and show up as a periodic multi-10ms stall. It also keeps the job from ever
        // Burst-compiling, since string interpolation isn't Burst-compatible.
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
                    // Deterministic depth tie-break, applied to the COMPOSED global transform. The
                    // ordinal comes from ObjectId rather than from the frame index: a frame index is
                    // reassigned as objects enter and leave, and an ordinal that moves between
                    // frames is exactly the flicker this exists to stop. Two objects colliding on
                    // the same residue (~1/512) just lose the tie-break against each other.
                    //
                    // It must never reach RandomSource: BuildInstancesJob keys randomness off the
                    // EFFECTIVE LAYER, deliberately not off this scaled Z, and leaking the offset in
                    // would change the random content of every level ever authored. That is why it
                    // lands here, AFTER GlobalTransforms was written - only the render matrix sees
                    // it, and collision keeps reading the authored depth.
                    transform.layer += GetLayerZOffset(FrameIds.Ids[index]);

                    ShapeMatrices[shapeInstanceIndex] = transform.GetRootMatrix();
                    ShapeVisibles[shapeInstanceIndex] = visible && MeshIds[shapeInstanceIndex] != 0;
                }
            }
            // An inactive effect used to go on emitting: nothing outside the collision jobs read the
            // composed mask, so Active reached the screen for shapes only and the editor's own
            // checkbox did nothing to an effect. EffectsProvider.SyncRender drives the pool slot's
            // enabled bit off this array, which costs the hidden effect no spawn, no simulation and
            // no draw - the same state an authored Render = false lands in.
            else if (FrameObjectTypes[index] == ObjectType.EffectObject)
            {
                var effectIndex = FrameIds.Index2EffectIndex[index];
                if (effectIndex != FrameIndex.Invalid)
                    EffectRenders[effectIndex] = EffectRenders[effectIndex] && visible
                                                 && (!CollidersOnly || FrameIds.Ids[index].IsInframe());
            }
        }

        // BOTH render paths need this, for different reasons that produce the same artefact. An
        // opaque pair at one depth defeats early-Z, so every overlapping fragment shades twice and
        // ZTest LEqual lets whichever drew last win. A transparent pair at one depth ties inside the
        // depth sort Entities Graphics runs over the DepthSorted_Tag archetype, and that tie is
        // broken by the dense shape index - which this file's own header says moves between frames
        // for ordinary content. So the transparent case does not merely shade twice, it reorders,
        // which is the visible flicker (weathergirl's two Circles under PUmdle, both global layer
        // -31, both Auto -> Transparent because their alpha is 0.83 and 0.89). Gating this on the
        // opaque verdict left exactly that case uncovered.
        //
        // INFRAME OBJECTS ARE EXEMPT, and that is not a detail: the editor's overlays and the
        // avatar stack themselves by hand at ValueRules.MinLayerDelta (0.01) inside the reserved
        // bands above MaxLayer, while this offset spans 0.511 - fifty of those steps. Offsetting
        // them would throw a gizmo handle across dozens of its own bands. They also have no need
        // for it; nothing puts two of them at one depth by accident.
        //
        // A separate function purely so it is reachable from a test - the property that matters is
        // that the SAME ObjectId always yields the SAME offset, and an inlined expression inside an
        // IJobParallelFor cannot be asserted on. The bound (step * count < 1) is the other half:
        // LayerCoefficient = -1 puts consecutive layers exactly 1.0 apart, so an offset that could
        // reach 1.0 would let an object cross into the neighbouring layer's depth - reordering the
        // scene rather than tie-breaking within it.

        /// <summary> The deterministic depth tie-break for one object; zero for inframe objects,
        /// which place themselves. </summary>
        public static float GetLayerZOffset(ObjectId objectId)
            => objectId.IsInframe()
                ? 0f
                : (uint)objectId.value % ValueRules.LayerZOffsetCount * ValueRules.LayerZOffsetStep;
    }
}