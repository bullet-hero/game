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
        public static EffectInstance Inframe = new()
        {
            spawnRealTime = Time.time,
            useSpawnRealTime = true,
        };
    }
}