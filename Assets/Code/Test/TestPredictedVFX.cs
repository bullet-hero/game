using UnityEngine;
using UnityEngine.VFX;

namespace Test
{
    public class TestPredictedVFX : MonoBehaviour
    {
        // public float time;
        public VisualEffect visualEffect;
        
        // Both setup in player settings, for PC and Android - individual
        public bool play = true;
        public float timeCounter;
        public uint targetFramerate = 40;
        public float maxScrubTime = 10f;
        [Header("Effect Parameters")]
        public bool useStopTime = true;
        public float stopTime = 10f;

        private TimeDataVFX _timeDataVFX;

        private struct TimeDataVFX
        {
            public float CurrentTime;
            public bool IsPlaying;
            public readonly float TargetDeltaTime; // 0.05f
            public readonly float MaxScrubTime; // 10f
            public readonly bool UseStopTime; // true
            public readonly float StopTime; // 5f
            public readonly VisualEffect VisualEffect;

            // private const bool DebugLog = false;

            public TimeDataVFX(float targetDeltaTime, float maxScrubTime, float stopTime, bool useStopTime, VisualEffect visualEffect)
            {
                CurrentTime = 0f;
                IsPlaying = true; // by default new spawned effect is playing
                TargetDeltaTime = targetDeltaTime;
                MaxScrubTime = maxScrubTime;
                StopTime = stopTime;
                UseStopTime = useStopTime;
                VisualEffect = visualEffect;
            }

            public void Simulate(float time)
            {
                if (time < 0f)
                {
                    Debug.LogWarning($"Can't simulate negative time: {time}");
                    return;
                }
                
                // snapping to global timeline
                time = Mathf.Round(time / TargetDeltaTime) * TargetDeltaTime;
                if (Mathf.Approximately(CurrentTime, time)) return; // limit if not applied framerate
                
                if (CurrentTime < time) // move forwards
                {
                    // if stopTime not called yet and time bypass or equal to stopTime - need call Stop somewhere
                    // (switch conditions for optimization)
                    if (UseStopTime && StopTime <= time && CurrentTime < StopTime) // check for call stop
                    {
                        ForwardSimulate(StopTime);
                        SendStop();
                    }
                    
                    ForwardSimulate(time);
                }
                else if (time < CurrentTime) // move backwards
                {
                    ResetSimulate();
                    
                    // we always start from 0, therefore there only 1 condition for event
                    if (UseStopTime && time > StopTime) // check for call stop
                    {
                        ForwardSimulate(StopTime);
                        SendStop();
                    }
                    ForwardSimulate(time);
                }
            }

            private void ResetSimulate()
            {
                VisualEffect.Reinit();
                CurrentTime = 0f;
                IsPlaying = true;
            }
            private void ForwardSimulate(float time)
            {
                var diffTime = time - CurrentTime;
                if (diffTime > MaxScrubTime) // far jump
                {
                    FarSimulate(diffTime);
                }
                else // close jump
                {
                    CloseSimulate(diffTime);
                }
                CurrentTime = time;
            }
            
            private void FarSimulate(float time)
            {
                var maxStepCount = (uint)Mathf.RoundToInt(MaxScrubTime / TargetDeltaTime);
                var deltaTime = TargetDeltaTime * (time / MaxScrubTime);
                VisualEffect.Simulate(deltaTime, maxStepCount);
                // if (DebugLog) Debug.Log($"deltaTime: {deltaTime}, stepCount: {maxStepCount}");
            }
            private void CloseSimulate(float time)
            {
                var stepCount = (uint)Mathf.RoundToInt(time / TargetDeltaTime);
                VisualEffect.Simulate(TargetDeltaTime, stepCount);
                // if (DebugLog) Debug.Log($"deltaTime: {TargetDeltaTime}, stepCount: {stepCount}");
            }
            
            private static readonly int PlayEventId = Shader.PropertyToID("OnPlay");
            private static readonly int StopEventId = Shader.PropertyToID("OnStop");
            
            private void SendPlay()
            {
                if (IsPlaying) return;
                VisualEffect.SendEvent(PlayEventId);
                IsPlaying = true;
                // if (DebugLog) Debug.Log($"Send play event {PlayEventId}");
            }
            private void SendStop()
            {
                if (!IsPlaying) return;
                VisualEffect.SendEvent(StopEventId);
                IsPlaying = false;
                // if (DebugLog) Debug.Log($"Send stop event {StopEventId}");
            }
        }
        
        private void Awake()
        {
            var high = Random.Range(0, 65536); // 16 bit
            var low = Random.Range(0, 65536); // 16 bit
            visualEffect.startSeed = (uint)((high << 16) | low);
        }
        private void OnEnable()
        {
            visualEffect.Reinit();
            visualEffect.pause = true;
            timeCounter = 0f;
            _timeDataVFX = new TimeDataVFX(1f / targetFramerate, maxScrubTime, stopTime, useStopTime, visualEffect);
        }
        private void Update()
        {
            // _timeDataVFX.WriteSimulate(time);
            _timeDataVFX.Simulate(timeCounter);
            if (play) timeCounter += Time.deltaTime;
        }
    }
}