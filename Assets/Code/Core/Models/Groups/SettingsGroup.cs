using BH.SDK.Models.SettingGroups;
using BH.Shared;
using UnityEngine;

namespace BH.Core.Models.Groups
{
    public struct SettingsGroup
    {
        public int Framerate;
        public FastNoise Noise;

        public SettingsGroup(LevelSettings settings)
        {
            var framerate = settings.Framerate;
            var seed = Random.Range(int.MinValue, int.MaxValue);

            Framerate = framerate;
            Noise = new FastNoise(seed);
        }
    }
}