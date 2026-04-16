using BH.Player.Models.Effects;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct RenderEffectSimulateJob : IJobParallelFor
    {
        public NativeArray<EffectTimeData> TimeData;
        public NativeArray<EffectFrameData> EffectData;
        public NativeArray<EffectCommandBuffer> CommandBuffers;
        
        public void Execute(int effectIndex)
        {
            var timeData = TimeData[effectIndex];
            var frameData = EffectData[effectIndex];
            var effectBuffer = new EffectCommandBuffer();
            
            timeData.WriteSimulate(ref frameData, ref effectBuffer);
            TimeData[effectIndex] = timeData;
            CommandBuffers[effectIndex] = effectBuffer;
        }
    }
}