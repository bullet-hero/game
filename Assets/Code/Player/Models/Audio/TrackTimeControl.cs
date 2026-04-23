using Core.Utils;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Player.Models.Audio
{
    public struct TrackTimeControl
    {
        private float _lastGameTime;
        private float _lastTime;
        private bool _initialTimeDiff;

        public bool HasTimeDiff { get; private set; }
        
        public void UpdateTime(LevelFrameData frameData, float maxDiffTime)
        {
            var hasTimeDiff = _initialTimeDiff;
            if (frameData.Play && frameData.Speed != 0f)
            {
                var gameDeltaTime = Time.time - _lastGameTime;
                var predictedDeltaTime = math.abs((frameData.Time - _lastTime) / frameData.Speed);
                hasTimeDiff = !UtilsMath.EqualsEpsilon(gameDeltaTime, predictedDeltaTime, maxDiffTime);
                // change only if any difference
                // Debug.Log($"Game: {gameDeltaTime:F4}, Predicted: {predictedDeltaTime:F4}, diff: {hasTimeDiff}");
            }
            
            _lastGameTime = Time.time;
            _lastTime = frameData.Time;
            HasTimeDiff = hasTimeDiff;
            _initialTimeDiff = true;
        }
        public void ResetTime()
        {
            _initialTimeDiff = false;
            _lastGameTime = 0f;
            _lastTime = 0f;
        }
    }
}