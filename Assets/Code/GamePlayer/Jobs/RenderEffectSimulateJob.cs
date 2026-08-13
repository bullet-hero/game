using BH.Core.Models;
using BH.GamePlayer.Models.Effects;
using Unity.Collections;
using Unity.Jobs;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct RenderEffectSimulateJob : IJobParallelFor
    {
        public FrameData FrameData;
        public NativeArray<EffectTimeData> TimeData;
        public NativeArray<EffectControlData> EffectData;
        public NativeArray<EffectCommandBuffer> CommandBuffers;

        /// <summary> The provider's own view of which pool slots are switched on. </summary>
        [ReadOnly] public NativeArray<bool> Enabled;

        // A hidden slot must not have its TimeData advanced: the commands built for it are never
        // played (EffectsProvider.Simulate skips it), so a moved CurrentTime would claim the graph
        // is somewhere it never went, and the slot would come back out of phase. Leaving both
        // untouched is what lets an effect blink its Render flag for the price of two enabled
        // writes - it simply resumes where it stopped, and the frames it missed are caught up by
        // the ordinary forward walk.
        public void Execute(int effectIndex)
        {
            if (!Enabled[effectIndex])
            {
                CommandBuffers[effectIndex] = default;
                return;
            }

            var timeData = TimeData[effectIndex];
            var frameData = EffectData[effectIndex];
            var effectBuffer = new EffectCommandBuffer();
            
            timeData.WriteSimulate(ref frameData, ref effectBuffer, ref FrameData);
            TimeData[effectIndex] = timeData;
            CommandBuffers[effectIndex] = effectBuffer;
        }
    }
}