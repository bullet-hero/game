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

        // A hidden slot must not have its TimeData advanced: its commands are never played, so a moved
        // CurrentTime would put the graph out of phase. Untouched, it resumes where it stopped and the
        // ordinary forward walk catches up.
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