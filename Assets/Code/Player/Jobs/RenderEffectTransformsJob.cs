using BH.Player.Models.Groups;
using Unity.Burst;
using Unity.Collections;
using UnityEngine.Jobs;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct RenderEffectTransformsJob : IJobParallelForTransform
    {
        [ReadOnly] public IdsFrameGroup IdsFrame;
        [ReadOnly] public InstancesFrameGroup InstancesFrame;
        
        public void Execute(int effectIndex, TransformAccess access)
        {
            var index = IdsFrame.EffectIndex2Index[effectIndex];
            var instanceTransform = InstancesFrame.GlobalTransforms[index];
            instanceTransform.ApplyTo(access);
        }
        
        // TODO There are problem with movable effects. I call WriteSimulate in frame, but particles is World by default.
        // TODO If I simulate on several steps, I didn't move transform of effect through every frame of level,
        // TODO it just spawn particles like this effect always be in this frame. I have several solutions
        // TODO 1. Make particles Local by default - not cool, variant if anything will not work
        // TODO 2. Call WriteSimulate several times, between calls move "virtual" transform
        // TODO 3. Do nothing - effects simulate frame by frame, it just an issue for timeline in editor
        // I need to see how JSaB solve this issue, they also can spawn effects
    }
}