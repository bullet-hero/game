using BH.Core.Utils;
using BH.Shared.Utils;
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
        
        public void UpdateTime(LevelPlayer.FrameData data, float maxDiffTime)
        {
            var hasTimeDiff = _initialTimeDiff;
            if (data.Play && data.Speed != 0f)
            {
                var gameDeltaTime = Time.time - _lastGameTime;
                var predictedDeltaTime = math.abs((data.Time - _lastTime) / data.Speed);
                hasTimeDiff = !UtilsMath.EqualsEpsilon(gameDeltaTime, predictedDeltaTime, maxDiffTime);
                // change only if any difference
                // Debug.Log($"Game: {gameDeltaTime:F4}, Predicted: {predictedDeltaTime:F4}, diff: {hasTimeDiff}");
            }
            
            _lastGameTime = Time.time;
            _lastTime = data.Time;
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