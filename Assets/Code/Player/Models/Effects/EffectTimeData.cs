using Core.Utils;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Player.Models.Effects
{
    public struct EffectTimeData
    {
        public readonly float TargetDeltaTime; // 0.05f
        public readonly float MaxScrubTime; // 10f
        
        public float CurrentTime;
        public bool IsPlaying;
        
        public EffectTimeData(float targetDeltaTime, float maxScrubTime)
        {
            CurrentTime = 0f;
            IsPlaying = true; // by default new spawned effect is playing
            TargetDeltaTime = targetDeltaTime;
            MaxScrubTime = maxScrubTime;
        }

        public void WriteSimulate(ref EffectFrameData frameData, ref EffectCommandBuffer buffer)
        {
            Debug.Assert(frameData.LocalTime >= 0f, $"Can't simulate negative localTime: {frameData.LocalTime}");
            
            // snapping to global timeline
            frameData.LocalTime = math.round(frameData.LocalTime / TargetDeltaTime) * TargetDeltaTime;
            if (UtilsMath.Approximately(CurrentTime, frameData.LocalTime)) return; // limit if not applied framerate
            
            // TODO error with simulation timings, especially it doesn't lower quality after stop event (reproduce in reserve speed)
            
            if (CurrentTime < frameData.LocalTime) // move forwards
            {
                // if stopTime not called yet and localTime bypass or equal to stopTime - need call Stop somewhere
                // (switch conditions for optimization)
                if (frameData.HasStopLocalTime && frameData.StopLocalTime <= frameData.LocalTime 
                                               && CurrentTime < frameData.StopLocalTime) // check for call stop
                {
                    ForwardSimulate(frameData.StopLocalTime, ref buffer);
                    SendStop(ref buffer);
                }
                    
                ForwardSimulate(frameData.LocalTime, ref buffer);
            }
            else if (frameData.LocalTime < CurrentTime) // move backwards
            {
                ResetSimulate(ref buffer);
                
                // we always start from 0, therefore there only 1 condition for event
                if (frameData.HasStopLocalTime && frameData.LocalTime > frameData.StopLocalTime) // check for call stop
                {
                    ForwardSimulate(frameData.StopLocalTime, ref buffer);
                    SendStop(ref buffer);
                }
                ForwardSimulate(frameData.LocalTime, ref buffer);
            }
        }
        public void Reset()
        {
            CurrentTime = 0f;
            IsPlaying = true;
        }

        private void ResetSimulate(ref EffectCommandBuffer output)
        {
            output.WriteReinit();
            Reset();
        }
        private void ForwardSimulate(float time, ref EffectCommandBuffer buffer)
        {
            var diffTime = time - CurrentTime;
            if (diffTime > MaxScrubTime) // far jump
            {
                FarSimulate(diffTime, ref buffer);
            }
            else // close jump
            {
                CloseSimulate(diffTime, ref buffer);
            }
            CurrentTime = time;
        }
            
        private void FarSimulate(float time, ref EffectCommandBuffer buffer)
        {
            var maxStepCount = (uint)math.round(MaxScrubTime / TargetDeltaTime);
            var deltaTime = TargetDeltaTime * (time / MaxScrubTime);
            buffer.WriteSimulate(deltaTime, maxStepCount);
            // Debug.Log($"deltaTime: {deltaTime}, stepCount: {maxStepCount}");
        }
        private void CloseSimulate(float time, ref EffectCommandBuffer buffer)
        {
            var stepCount = (uint)math.round(time / TargetDeltaTime);
            buffer.WriteSimulate(TargetDeltaTime, stepCount);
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