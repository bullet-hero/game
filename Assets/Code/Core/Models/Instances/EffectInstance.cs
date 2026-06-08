using System;
using UnityEngine;

namespace BH.Core.Models.Instances
{
    [Serializable]
    public struct EffectInstance
    {
        public float spawnRealTime;
        public bool useSpawnRealTime;

        public static EffectInstance Default = new()
        {
            spawnRealTime = 0f,
            useSpawnRealTime = false,
        };
        public static EffectInstance GetInframe(TimeData timeData) => new()
        {
            spawnRealTime = timeData.Time,
            useSpawnRealTime = true,
        };
    }
}