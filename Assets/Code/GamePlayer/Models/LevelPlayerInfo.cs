using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;

namespace BH.GamePlayer.Models
{
    public enum LaunchSource : byte
    {
        Unknown = 0,
        Menu = 1,
        Editor = 2,

        /// <summary> The menu's own arena background - a run nobody launched, playing behind the
        /// buttons. Distinct from <see cref="Menu"/>, which means a run launched FROM the menu. </summary>
        MenuBackground = 3,
    }

    public readonly struct LevelPlayerInfo
    {
        public readonly bool Initialized;

        public readonly bool UseCheckpoints;

        // WHICH BOT, NOT WHETHER A BOT. It replaced a bool, and the reason a launch carries the whole
        // choice rather than an on/off next to a preference elsewhere is that a run is the unit the
        // player compares in: picking a different bot for the next attempt is the same kind of
        // decision as picking a different speed or a different seed, and all three live here.

        /// <summary> Which bot plays this run, if any. </summary>
        public readonly BotKind Bot;

        public readonly int LifeCount;
        public readonly float Speed;

        // Highest tier of seed resolution: this run wants THIS seed, whatever the level says. Zero
        // (LevelRules.NullSeed) is the default and means the launcher has no opinion, which is
        // the ordinary case - the level's own seed, or a fresh one, applies instead.

        /// <summary> Seed this launch pins playback to. 0 = not pinned. </summary>
        public readonly int Seed;

        public readonly LaunchSource LaunchSource;

        public bool Immortality => LifeCount == 0;

        public LevelPlayerInfo(bool useCheckpoints, BotKind bot, int lifeCount, float speed,
            int seed = 0, LaunchSource launchSource = LaunchSource.Unknown)
        {
            Initialized = true;
            UseCheckpoints = useCheckpoints;
            Bot = bot;
            LifeCount = lifeCount;
            Speed = speed;
            LaunchSource = launchSource;

            // Caught at the launch screen that built this, not deep inside SettingsGroup.Resolve
            // where the same number resurfaces one level load later with no trace of who supplied it.
            LevelRules.AssertSeedInput(seed);
            Seed = seed;
        }

        public static LevelPlayerInfo Default => new(true, BotKind.None, 3, 1f, 0, LaunchSource.Unknown);

        public override string ToString()
        {
            return !Initialized
                ? "Not initialized"
                : $"UseCheckpoints:{UseCheckpoints}, Bot:{Bot}, LifeCount:{LifeCount}, Speed:{Speed}, Seed:{Seed}, LaunchSource:{LaunchSource}";
        }
    }
}