using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using UnityEngine;

namespace BH.Core.Models.Groups
{
    // Three tiers, highest first: whoever launched this run (a menu/editor field, passed in as
    // seedOverride), then whatever the level itself authored, then a fresh number. Zero means "not
    // set" at every tier - LevelRules.IsValidSeed is the one place that spelling lives - so the
    // ordinary case, a level with no seed launched without one, still rerolls on every load exactly
    // as it always did.
    //
    // The generated fallback is the only UnityEngine.Random call left anywhere on the playback path,
    // and it runs once per level load rather than once per value. Everything downstream reads Seed,
    // never the generator, which is what makes a run replayable by writing that number down.

    public struct SettingsGroup
    {
        public int Framerate;

        /// <summary> Seed every random-tagged value in this level resolves against. Never zero once
        /// resolved - see the header above for the three tiers it comes from. </summary>
        public uint Seed;

        public void Set(LevelSettings settings, int seedOverride = LevelRules.NullSeed)
        {
            Framerate = settings.Framerate;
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

        // The single place a seed is ever DRAWN, so the [MinValidSeed, MaxValidSeed] guarantee holds
        // for the generated tier and for every "Randomize" button alike - a second Random.Range
        // spelled out at a call site is how one of them ends up able to produce NullSeed.
        //
        // Random.Range's upper bound is exclusive, so MaxValidSeed itself never comes up. Adding one
        // to include it would overflow to int.MinValue, and losing a single value out of 2^31 is not
        // worth a special case.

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
