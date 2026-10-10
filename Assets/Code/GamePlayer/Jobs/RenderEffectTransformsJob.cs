using BH.GamePlayer.Models.Groups;
using Unity.Collections;
using UnityEngine.Jobs;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct RenderEffectTransformsJob : IJobParallelForTransform
    {
        [ReadOnly] public IdsFrameGroup IdsFrame;
        [ReadOnly] public InstancesFrameGroup InstancesFrame;

        /// <summary> The provider's own view of which pool slots are switched on. </summary>
        [ReadOnly] public NativeArray<bool> Enabled;

        // The TransformAccessArray index IS the effect index: SetEffectsActive appends and removes only at
        // the top, so the active range stays dense (EffectIndex2Index assumes the same). EffectsProvider
        // hides slots before scheduling this.
        public void Execute(int effectIndex, TransformAccess access)
        {
            if (!Enabled[effectIndex]) return;

            var instanceIndex = IdsFrame.EffectIndex2Index[effectIndex];
            var instanceTransform = InstancesFrame.GlobalTransforms[instanceIndex];

            // NoSize, not ApplyTo: an effect's rect is an anchor and a click target, never the shape of what
            // it emits (RectTransform2D.ApplyToNoSize). Its Sizes track is empty and reads as zero, which
            // would collapse the system into a point.
            instanceTransform.ApplyToNoSize(access);
        }
    }
}