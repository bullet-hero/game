using BH.Player.Models.Effects;
using Unity.Collections;
using Unity.Jobs;

namespace BH.Player.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct RenderEffectSimulateJob : IJobParallelFor
    {
        public LevelPlayer.FrameData FrameData;
        public NativeArray<EffectTimeData> TimeData;
        public NativeArray<EffectFrameData> EffectData;
        public NativeArray<EffectCommandBuffer> CommandBuffers;
        
        public void Execute(int effectIndex)
        {
            var timeData = TimeData[effectIndex];
            var frameData = EffectData[effectIndex];
            var effectBuffer = new EffectCommandBuffer();
            
            timeData.WriteSimulate(ref frameData, ref effectBuffer, ref FrameData);
            TimeData[effectIndex] = timeData;
            CommandBuffers[effectIndex] = effectBuffer;
        }
    }
}