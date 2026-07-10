using BH.Core.Models;
using BH.Shared;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Assertions;

namespace BH.GamePlayer.Models.Effects
{
    public struct EffectTimeData
    {
        public float TargetDeltaTime; // 0.05f
        public float MaxScrubTime; // 10f
        
        public float CurrentTime;
        public bool IsPlaying;
        
        public EffectTimeData(float targetDeltaTime, float maxScrubTime)
        {
            CurrentTime = 0f;
            IsPlaying = true; // by default new spawned effect is playing
            TargetDeltaTime = targetDeltaTime;
            MaxScrubTime = maxScrubTime;
        }
        public void SetSettings(float targetDeltaTime, float maxScrubTime)
        {
            TargetDeltaTime = targetDeltaTime;
            MaxScrubTime = maxScrubTime;
        }

        public void WriteSimulate(ref EffectControlData effectData, ref EffectCommandBuffer buffer, ref FrameData frameData)
        {
            Assert.IsTrue(effectData.LocalTime >= 0f, $"Can't simulate negative localTime: {effectData.LocalTime}");
            
            var speed = math.abs(frameData.Speed);
            var targetDeltaTime = TargetDeltaTime * speed;
            var maxScrubTime = MaxScrubTime * speed;
            
            // snapping to global timeline
            effectData.LocalTime = math.round(effectData.LocalTime / targetDeltaTime) * targetDeltaTime;
            if (BHMath.Approximately(CurrentTime, effectData.LocalTime)) return; // limit if not applied framerate
            
            // TODO error with simulation timings, especially it doesn't lower quality after stop event (reproduce in reserve speed)
            
            if (CurrentTime < effectData.LocalTime) // move forwards
            {
                // if stopTime not called yet and localTime bypass or equal to stopTime - need call Stop somewhere
                // (switch conditions for optimization)
                if (effectData.HasStopLocalTime && effectData.StopLocalTime <= effectData.LocalTime 
                                               && CurrentTime < effectData.StopLocalTime) // check for call stop
                {
                    ForwardSimulate(effectData.StopLocalTime, targetDeltaTime, maxScrubTime, ref buffer);
                    SendStop(ref buffer);
                }
                    
                ForwardSimulate(effectData.LocalTime, targetDeltaTime, maxScrubTime, ref buffer);
            }
            else if (effectData.LocalTime < CurrentTime) // move backwards
            {
                ResetSimulate(ref buffer);
                
                // we always start from 0, therefore there only 1 condition for event
                if (effectData.HasStopLocalTime && effectData.LocalTime > effectData.StopLocalTime) // check for call stop
                {
                    ForwardSimulate(effectData.StopLocalTime, targetDeltaTime, maxScrubTime, ref buffer);
                    SendStop(ref buffer);
                }
                ForwardSimulate(effectData.LocalTime, targetDeltaTime, maxScrubTime, ref buffer);
            }
        }
        public void Reset()
        {
            CurrentTime = 0f;
            IsPlaying = true;
        }

        private void ResetSimulate(ref EffectCommandBuffer buffer)
        {
            buffer.WriteReinit();
            Reset();
        }
        private void ForwardSimulate(float time, float targetDeltaTime, float maxScrubTime, ref EffectCommandBuffer buffer)
        {
            var diffTime = time - CurrentTime;
            if (diffTime > maxScrubTime) // far jump
            {
                FarSimulate(diffTime, targetDeltaTime, maxScrubTime, ref buffer);
            }
            else // close jump
            {
                CloseSimulate(diffTime, targetDeltaTime, ref buffer);
            }
            CurrentTime = time;
        }
            
        private void FarSimulate(float time, float targetDeltaTime, float maxScrubTime, ref EffectCommandBuffer buffer)
        {
            var maxStepCount = (uint)math.round(maxScrubTime / targetDeltaTime);
            var deltaTime = targetDeltaTime * (time / maxScrubTime);
            buffer.WriteSimulate(deltaTime, maxStepCount);
            // Debug.Log($"deltaTime: {deltaTime}, stepCount: {maxStepCount}");
        }
        private void CloseSimulate(float time, float targetDeltaTime, ref EffectCommandBuffer buffer)
        {
            var stepCount = (uint)math.round(time / targetDeltaTime);
            buffer.WriteSimulate(targetDeltaTime, stepCount);
            // Debug.Log($"deltaTime: {TargetDeltaTime}, stepCount: {stepCount}");
        }
        
        private void SendPlay(ref EffectCommandBuffer buffer)
        {
            if (IsPlaying) return;
            // buffer.WritePlay();
            IsPlaying = true;
        }
        private void SendStop(ref EffectCommandBuffer buffer)
        {
            if (!IsPlaying) return;
            buffer.WriteStop();
            IsPlaying = false;
            // Debug.Log($"Send stop event");
        }
    }
}