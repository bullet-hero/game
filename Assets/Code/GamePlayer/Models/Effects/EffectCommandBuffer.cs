using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.VFX;

namespace BH.GamePlayer.Models.Effects
{
    public struct EffectCommandBuffer
    {
        public float StepDeltaTime;
        public float StepDeltaTime2;
        public uint StepCount;
        public uint StepCount2;

        public bool SendReinit;
        public bool SendStop;
        public bool SendSimulate;
        public bool SendSimulate2;

        private static readonly int PlayEventId = Shader.PropertyToID("OnPlay");
        private static readonly int StopEventId = Shader.PropertyToID("OnStop");
        
        public void WriteReinit()
        {
            SendReinit = true;
        }
        public void WriteStop()
        {
            SendStop = true;
        }
        public void WriteSimulate(float stepDeltaTime, uint stepCount)
        {
            Assert.IsTrue(!SendSimulate2, "2 slots already filled");
            
            if (SendSimulate)
            {
                SendSimulate2 = true;
                StepDeltaTime2 = stepDeltaTime;
                StepCount2 = stepCount;
                return;
            }
            
            SendSimulate = true;
            StepDeltaTime = stepDeltaTime;
            StepCount = stepCount;
        }
        public void Reset()
        {
            StepDeltaTime = 0f;
            StepDeltaTime2 = 0f;
            StepCount = 0;
            StepCount2 = 0;
            
            SendReinit = false;
            SendStop = false;
            SendSimulate = false;
            SendSimulate2 = false;
        }
        
        public void Playback(VisualEffect effect)
        {
            if (SendReinit)
            {
                effect.Reinit();
            }
            if (SendSimulate2)
            {
                effect.Simulate(StepDeltaTime, StepCount);
                if (SendStop) effect.SendEvent(StopEventId);
                effect.Simulate(StepDeltaTime2, StepCount2);
            }
            else if (SendSimulate)
            {
                effect.Simulate(StepDeltaTime, StepCount);
            }
        }
    }
}