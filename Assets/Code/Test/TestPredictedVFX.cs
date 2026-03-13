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
        public uint targetFramerate = 40;
        public float maxScrubTime = 10f;
        public float timeCounter;

        private TimeDataVFX _timeDataVFX;

        private struct TimeDataVFX
        {
            public float LastTime;
            public readonly float TargetDeltaTime; // 0.05f
            public readonly float MaxScrubTime; // 10f
            public readonly VisualEffect VisualEffect;

            public TimeDataVFX(float targetDeltaTime, float maxScrubTime, VisualEffect visualEffect)
            {
                LastTime = 0f;
                TargetDeltaTime = targetDeltaTime;
                MaxScrubTime = maxScrubTime;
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
                if (Mathf.Approximately(LastTime, time)) return; // limit if not applied framerate

                if (LastTime < time) // move forwards
                {
                    var diffTime = time - LastTime;

                    if (diffTime > MaxScrubTime) // too far jump
                    {
                        FarSimulate(diffTime);
                        // Debug.Log($"Forward Far Simulate, time: {time}");
                    }
                    else // close jump
                    {
                        CloseSimulate(diffTime);
                        // Debug.Log($"Forward Close Simulate, time: {time}");
                    }
                }
                else if (time < LastTime) // move backwards
                {
                    VisualEffect.Reinit();

                    if (time > MaxScrubTime) // too far from start
                    {
                        FarSimulate(time);
                        // Debug.Log($"Backward Far Simulate, time: {time}");
                    }
                    else // close to start
                    {
                        CloseSimulate(time);
                        // Debug.Log($"Backward Close Simulate, time: {time}");
                    }
                }
                LastTime = time;
            }
            
            private void FarSimulate(float time)
            {
                var maxStepCount = (uint)Mathf.RoundToInt(MaxScrubTime / TargetDeltaTime);
                var deltaTime = TargetDeltaTime * (time / MaxScrubTime);
                VisualEffect.Simulate(deltaTime, maxStepCount);
                // Debug.Log($"deltaTime: {deltaTime}, stepCount: {maxStepCount}");
            }
            private void CloseSimulate(float time)
            {
                var stepCount = (uint)Mathf.RoundToInt(time / TargetDeltaTime);
                VisualEffect.Simulate(TargetDeltaTime, stepCount);
                // Debug.Log($"deltaTime: {TargetDeltaTime}, stepCount: {stepCount}");
            }
        }
        
        private void Awake()
        {
            var high = Random.Range(0, 65536); // 16 bit
            var low = Random.Range(0, 65536); // 16 bit
            visualEffect.startSeed = (uint)((high << 16) | low);
            visualEffect.pause = true;
        }
        private void OnEnable()
        {
            visualEffect.Reinit();
            timeCounter = 0f;
            _timeDataVFX = new TimeDataVFX(1f / targetFramerate, maxScrubTime, visualEffect);
        }
        private void Update()
        {
            // _timeDataVFX.Simulate(time);
            _timeDataVFX.Simulate(timeCounter);
            if (play) timeCounter += Time.deltaTime;
        }
    }
}