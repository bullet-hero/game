using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using UnityEngine;

namespace BH.Core.Models.Groups
{
    // Three tiers, highest first: the launch override (seedOverride), the level's own seed, a fresh number.
    // Zero means "not set" at every tier (LevelRules.IsValidSeed), so an ordinary level still rerolls per
    // load. The generated fallback is the only UnityEngine.Random call on the playback path, once per load.

    public struct SettingsGroup
    {
        public int Framerate;

        /// <summary> Seed every random-tagged value in this level resolves against. Never zero once
        /// resolved - see the header above for the three tiers it comes from. </summary>
        public uint Seed;

        public void Set(LevelSettings settings, int seedOverride = LevelRules.NullSeed)
        {
            Framerate = settings.Fps;
            Seed = Resolve(seedOverride, settings.Seed);
        }
        public void SetDefault(int seedOverride = LevelRules.NullSeed)
        {
            Framerate = FrameRules.MinFramerate;
            Seed = Resolve(seedOverride, LevelRules.NullSeed);
        }

        public static SettingsGroup CreateDefault()
        {
            var group = new SettingsGroup();
            group.SetDefault();
            return group;
        }

        /// <summary> The three-tier resolution on its own, for callers that change the seed without
        /// reloading the level (the editor's own seed field). </summary>
        public static uint ResolveSeed(int seedOverride, int authored) => Resolve(seedOverride, authored);

        // The single place a seed is DRAWN, so the [MinValidSeed, MaxValidSeed] guarantee holds for every
        // "Randomize" button too. Random.Range's upper bound is exclusive: MaxValidSeed never comes up, and
        // adding one would overflow to int.MinValue.

        /// <summary> A fresh seed, always inside [LevelRules.MinValidSeed, LevelRules.MaxValidSeed]. </summary>
        public static int GenerateSeed()
        {
            var seed = Random.Range(LevelRules.MinValidSeed, LevelRules.MaxValidSeed);
            LevelRules.AssertSeed(seed);
            return seed;
        }

        // Both tiers are asserted rather than clamped: a seed that reached here out of range came
        // from a caller that skipped LevelRules.ClampSeed, and quietly folding it to 0 would turn a
        // pinned run into an unpinned one - the exact failure this whole ladder exists to prevent.
        private static uint Resolve(int seedOverride, int authored)
        {
            LevelRules.AssertSeedInput(seedOverride);
            LevelRules.AssertSeedInput(authored);

            if (LevelRules.IsValidSeed(seedOverride)) return unchecked((uint)seedOverride);
            if (LevelRules.IsValidSeed(authored)) return unchecked((uint)authored);
            return unchecked((uint)GenerateSeed());
        }
    }
}
