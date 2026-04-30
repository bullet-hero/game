using UnityEngine;

namespace BH.Shared
{
    public class FpsCounter
    {
        private readonly float _updateInterval;
        
        private int _frameCount;
        private float _deltaTimeAccumulator;
        private float _nextUpdateTime;
        
        public float FPS { get; private set; }

        public FpsCounter(float updateInterval = 0.5f)
        {
            _updateInterval = updateInterval;
        }
        public void Reset()
        {
            _frameCount = 0;
            _deltaTimeAccumulator = 0f;
            _nextUpdateTime = 0f;
            FPS = 0f;
        }

        public void Update()
        {
            _frameCount++;
            _deltaTimeAccumulator += Time.unscaledDeltaTime;
        
            // Используем Time.realtimeSinceStartup для независимости от Time.timeScale
            if (Time.realtimeSinceStartup >= _nextUpdateTime)
            {
                // Calculate average FPS for interval
                FPS = Mathf.RoundToInt(_frameCount / _deltaTimeAccumulator);
            
                // Reset for next inverval
                _frameCount = 0;
                _deltaTimeAccumulator = 0f;
                _nextUpdateTime = Time.realtimeSinceStartup + _updateInterval;
            }
        }
    }
}