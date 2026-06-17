using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using BH.Shared;
using UnityEngine;

namespace BH.Core.Models.Groups
{
    public struct SettingsGroup
    {
        public int Framerate;
        public FastNoise Noise;

        public void Set(LevelSettings settings)
        {
            var framerate = settings.Framerate;
            var seed = Random.Range(int.MinValue, int.MaxValue);

            Framerate = framerate;
            Noise = new FastNoise(seed);
        }
        public void SetDefault()
        {
            var seed = Random.Range(int.MinValue, int.MaxValue);
            Framerate = FrameRules.MinFramerate;
            Noise = new FastNoise(seed);
        }

        public static SettingsGroup CreateDefault()
        {
            var group = new SettingsGroup();
            group.SetDefault();
            return group;
        }
    }
}