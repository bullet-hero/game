using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;

namespace BH.Services.Shared.Achievements
{
    // Only what the metrics read, never the LevelStatistics itself: the launch scan reads every file in
    // stats/ and must not pin them all. The fairness rule lives here, once. Docs/Architecture/ACHIEVEMENTS.md

    /// <summary> What the achievements need to know about one level's statistics. </summary>
    public sealed class LevelFacts
    {
        /// <summary> The least speed a fair run may be played at, in hundredths. </summary>
        public const int FairMinSpeedCenti = 100;

        /// <summary> The least speed a fast clear is played at, in hundredths. </summary>
        public const int FastSpeedCenti = 150;

        /// <summary> The least progress a near miss reaches. </summary>
        public const float NearMissProgress = 0.99f;

        public LevelId LevelId { get; }

        /// <summary> Opened in the editor on this device: the player's own level. </summary>
        public bool IsOwn { get; }

        public int Attempts { get; }

        /// <summary> Explicit saves in the editor; autosaves excluded. </summary>
        public int Saves { get; }

        public double EditSeconds { get; }

        public bool FairClear { get; }
        public bool FlawlessClear { get; }
        public bool OneLifeClear { get; }
        public bool FastClear { get; }
        public bool ZenClear { get; }

        /// <summary> The best progress of any fair record, cleared or not. </summary>
        public float BestFairProgress { get; }

        public LevelFacts(LevelId levelId, bool isOwn, int attempts, int saves, double editSeconds, bool fairClear,
            bool flawlessClear, bool oneLifeClear, bool fastClear, bool zenClear, float bestFairProgress)
        {
            LevelId = levelId;
            IsOwn = isOwn;
            Attempts = attempts;
            Saves = saves;
            EditSeconds = editSeconds;
            FairClear = fairClear;
            FlawlessClear = flawlessClear;
            OneLifeClear = oneLifeClear;
            FastClear = fastClear;
            ZenClear = zenClear;
            BestFairProgress = bestFairProgress;
        }

        /// <summary> A run that counts: no bot, collisions on, full speed or faster, mortal. Checkpoints are
        /// allowed. A record is already a run that counted - an editor run sets none. </summary>
        public static bool IsFair(in RunProfile profile) =>
            profile.Bot == BotKind.None && !profile.NoCollision && profile.SpeedCenti >= FairMinSpeedCenti &&
            profile.LifeCount != 0;

        /// <summary> Zen relaxes mortality and nothing else. </summary>
        public static bool IsFairZen(in RunProfile profile) =>
            profile.Bot == BotKind.None && !profile.NoCollision && profile.SpeedCenti >= FairMinSpeedCenti &&
            profile.LifeCount == 0;

        /// <summary> Summarizes one level's statistics. </summary>
        public static LevelFacts From(LevelStatistics stats)
        {
            bool fair = false, flawless = false, oneLife = false, fast = false, zen = false;
            var best = 0f;

            if (stats.Records != null)
                foreach (var (profile, run) in stats.Records)
                {
                    if (run == null) continue;

                    var cleared = run.Progress >= 1f;
                    if (IsFairZen(profile) && cleared) zen = true;
                    if (!IsFair(profile)) continue;

                    if (run.Progress > best) best = run.Progress;
                    if (!cleared) continue;

                    fair = true;
                    if (run.Hits == 0) flawless = true;
                    if (profile.LifeCount == 1 && !profile.UseCheckpoints) oneLife = true;
                    if (profile.SpeedCenti >= FastSpeedCenti) fast = true;
                }

            var editor = stats.Editor;
            return new LevelFacts(stats.LevelId, editor != null && editor.HasValue, stats.Attempts,
                editor?.Saves ?? 0, editor?.TotalEditSeconds ?? 0.0, fair, flawless, oneLife, fast, zen, best);
        }
    }
}
