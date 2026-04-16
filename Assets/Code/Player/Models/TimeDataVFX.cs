using UnityEngine;

namespace BH.Player.Models
{
    public struct TimeDataVFX
    {
        public float CurrentTime;
        public bool IsPlaying;
        
        public readonly float TargetDeltaTime; // 0.05f
        public readonly float MaxScrubTime; // 10f
        public readonly bool UseStopTime; // true
        public readonly float StopTime; // 5f
        
        public TimeDataVFX(float targetDeltaTime, float maxScrubTime, float stopTime, bool useStopTime)
        {
            CurrentTime = 0f;
            IsPlaying = true; // by default new spawned effect is playing
            TargetDeltaTime = targetDeltaTime;
            MaxScrubTime = maxScrubTime;
            StopTime = stopTime;
            UseStopTime = useStopTime;
        }

        public OutputTimeDataVFX Simulate(float localTime)
        {
            Debug.Assert(localTime >= 0f, $"Can't simulate negative localTime: {localTime}");
            
            var output = new OutputTimeDataVFX();
            
            // snapping to global timeline
            localTime = Mathf.Round(localTime / TargetDeltaTime) * TargetDeltaTime;
            if (Mathf.Approximately(CurrentTime, localTime)) return output; // limit if not applied framerate
                
            if (CurrentTime < localTime) // move forwards
            {
                // if stopTime not called yet and localTime bypass or equal to stopTime - need call Stop somewhere
                // (switch conditions for optimization)
                if (UseStopTime && StopTime <= localTime && CurrentTime < StopTime) // check for call stop
                {
                    ForwardSimulate(StopTime, ref output);
                    SendStop(ref output);
                }
                    
                ForwardSimulate(localTime, ref output);
            }
            else if (localTime < CurrentTime) // move backwards
            {
                ResetSimulate(ref output);
                    
                // we always start from 0, therefore there only 1 condition for event
                if (UseStopTime && localTime > StopTime) // check for call stop
                {
                    ForwardSimulate(StopTime, ref output);
                    SendStop(ref output);
                }
                ForwardSimulate(localTime, ref output);
            }
            return output;
        }

        private void ResetSimulate(ref OutputTimeDataVFX output)
        {
            output.WriteReinit();
            CurrentTime = 0f;
            IsPlaying = true;
        }
        private void ForwardSimulate(float time, ref OutputTimeDataVFX output)
        {
            var diffTime = time - CurrentTime;
            if (diffTime > MaxScrubTime) // far jump
            {
                FarSimulate(diffTime, ref output);
            }
            else // close jump
            {
                CloseSimulate(diffTime, ref output);
            }
            CurrentTime = time;
        }
            
        private void FarSimulate(float time, ref OutputTimeDataVFX output)
        {
            var maxStepCount = (uint)Mathf.RoundToInt(MaxScrubTime / TargetDeltaTime);
            var deltaTime = TargetDeltaTime * (time / MaxScrubTime);
            output.WriteSimulate(deltaTime, maxStepCount);
        }
        private void CloseSimulate(float time, ref OutputTimeDataVFX output)
        {
            var stepCount = (uint)Mathf.RoundToInt(time / TargetDeltaTime);
            output.WriteSimulate(TargetDeltaTime, stepCount);
        }
        
        private void SendPlay(ref OutputTimeDataVFX output)
        {
            if (IsPlaying) return;
            // output.WritePlay();
            IsPlaying = true;
        }
        private void SendStop(ref OutputTimeDataVFX output)
        {
            if (!IsPlaying) return;
            output.WriteStop();
            IsPlaying = false;
        }
    }
}