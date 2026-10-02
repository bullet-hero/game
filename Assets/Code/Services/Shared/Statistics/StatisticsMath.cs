using System;
using System.Globalization;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;
using BH.SDK.Rules;

namespace BH.Services.Shared.Statistics
{
    // EVERY DECISION THE STATISTICS MAKE, as pure functions over a snapshot and a model. It lives
    // here rather than in the SDK for one reason: ProfileOf reads a LevelPlayerInfo, which belongs
    // to GamePlayer, and the SDK cannot see it. Everything else here would have been at home there.
    //
    // The point of the split is testability. The service that calls these lives in Services.Game,
    // whose only test assembly is the PlayMode bot corpus - so anything that stays in the service
    // is effectively untested, and anything moved here runs in the ordinary EditMode lane.

    /// <summary> The arithmetic and the merge rules behind the statistics. </summary>
    public static class StatisticsMath
    {
        // BOTH OF THESE MEASURE ELAPSED FRAMES, NOT A FRAME NUMBER, which is why each subtracts the
        // origin first. A run standing on the level's FIRST frame has got nowhere yet - reading the
        // frame number straight would report it as 1/N of the way through and put it in bucket one.
        //
        // The two part company at the other end: a BUCKET is one slice of the level's length, while
        // PROGRESS is a position between the two frames a playhead can actually stand on. Hence the
        // divisors differ by one, and ProgressOf lives in FrameRules where that relationship is
        // stated once.

        /// <summary> Which bucket of a histogram a frame falls into, or -1 when the level has no
        /// length to measure against. </summary>
        public static int BucketOf(int frame, int frameDuration, int bucketCount)
        {
            if (frameDuration <= 0 || bucketCount <= 0) return -1;
            if (frame <= FrameRules.NoFrame) return 0;

            // A frame beyond the end is content playing past the level, which is legal, and it
            // belongs in the last bucket rather than one past it.
            var elapsed = (long)frame - FrameRules.MinFrame;
            if (elapsed < 0) return 0;

            var bucket = (int)(elapsed * bucketCount / frameDuration);
            return bucket >= bucketCount ? bucketCount - 1 : bucket;
        }

        /// <summary> What share of the level a COUNT of frames is, 0 to 1 - the counterpart of
        /// <see cref="ProgressOf"/> for a length rather than a position. </summary>
        public static float ShareOfCount(int frameCount, int frameDuration)
        {
            if (frameDuration <= 0 || frameCount <= 0) return 0f;

            var share = frameCount / (float)frameDuration;
            return share > 1f ? 1f : share;
        }

        /// <summary> How far through the level a frame is, 0 to 1. Measured between the first frame
        /// and the LAST one, so a run that reached the end of the level reports exactly 1 - see
        /// <see cref="FrameRules.ProgressOf"/> for what that costs. </summary>
        public static float ProgressOf(int frame, int frameDuration)
            => FrameRules.ProgressOf(frame, frameDuration);

        /// <summary> The profile a launch files its records under. </summary>
        public static RunProfile ProfileOf(in LevelPlayerInfo info)
            => RunProfile.FromLaunch(info.LifeCount, info.Speed, info.UseCheckpoints, info.Bot,
                info.NoCollision);

        // WHICH RUN IS BETTER, and the order of the tie-breaks is the whole of it: further first,
        // because this is a game about surviving; then fewer hits, because two runs that both
        // finished are separated by how cleanly; then more lives left, then earlier. Comparing only
        // ever happens inside one RunProfile, so nothing here has to reason about difficulty.
        // The SDK's BestRunOrder (profile merge) compares two STORED records by the same order -
        // change one, change both.

        /// <summary> Whether a run beats the record currently filed. A null record is always beaten,
        /// which is what makes the first run of a profile its own record. </summary>
        public static bool IsBetter(BestRun current, in RunSnapshot run)
        {
            if (current == null) return true;

            if (run.BestFrame != current.Frame) return run.BestFrame > current.Frame;
            if (run.Hits != current.Hits) return run.Hits < current.Hits;
            if (run.LivesLeft != current.LivesLeft) return run.LivesLeft > current.LivesLeft;

            return run.Dashes < current.Dashes;
        }

        /// <summary> The record a run would file. </summary>
        public static BestRun ToRecord(in RunSnapshot run, Version levelVersion, DateTime nowUtc)
            => new(run.BestProgress, run.BestFrame, run.Hits, run.Dashes, run.LivesLeft, run.Seed,
                levelVersion ?? new Version(1, 0), nowUtc);

        // MERGING IS SPLIT IN TWO, and `record` is the whole of the split. A run launched from the
        // editor is played against a level that exists only in memory and differs from the file on
        // disk - so it counts towards how much the level was played and away from what it plays
        // like. Attempts, deaths and the difficulty histograms are honest either way; a record and
        // a best progress attached to content nobody else has are not.

        /// <summary> Folds a run into a level statistics file. </summary>
        public static void MergeRun(LevelStatistics target, in RunSnapshot run, bool record,
            DateTime nowUtc, Version levelVersion)
        {
            if (target == null) return;

            if (target.FirstPlayedUtc == default) target.FirstPlayedUtc = nowUtc;
            target.LastPlayedUtc = nowUtc;
            if (levelVersion != null) target.LevelVersion = (Version)levelVersion.Clone();

            target.Attempts++;
            target.Deaths += run.Deaths;
            target.Hits += run.Hits;
            target.Dashes += run.Dashes;
            target.CheckpointRestarts += run.CheckpointRestarts;
            target.TotalRealSeconds += run.RealSeconds;

            if (run.Outcome.IsCleared()) target.Clears++;
            if (run.Outcome.IsAbandoned()) target.Quits++;

            if (!record) return;

            if (run.BestFrame > target.BestFrame)
            {
                target.BestFrame = run.BestFrame;
                target.BestProgress = run.BestProgress;
            }

            if (run.Outcome.IsCleared() && target.FirstClearUtc == default)
                target.FirstClearUtc = nowUtc;

            var profile = run.Profile;
            if (IsBetter(target.GetRecord(profile), run))
                target.SetRecord(profile, ToRecord(run, levelVersion, nowUtc));
        }

        /// <summary> Folds a run into the device-wide file. </summary>
        public static void MergeRun(GameStatistics target, in RunSnapshot run, LevelId levelId,
            int levelAttempts, DateTime nowUtc)
        {
            if (target == null) return;

            if (target.Profile.FirstPlayedUtc == default) target.Profile.FirstPlayedUtc = nowUtc;
            target.Profile.LastPlayedUtc = nowUtc;

            target.Totals.TotalAttempts++;
            target.Totals.TotalDeaths += run.Deaths;
            target.Totals.TotalHits += run.Hits;
            target.Totals.TotalFramesSimulated += run.FramesSimulated;
            if (run.Outcome.IsCleared()) target.Totals.TotalClears++;

            target.Avatar.TotalDashes += run.Dashes;
            target.Avatar.TotalDistanceMoved += run.DistanceMoved;

            target.Streaks.ReportAttempts(levelId, levelAttempts);
            target.Streaks.ReportOutcome(run.Outcome.IsCleared());
        }

        // TAKES THE ACCUMULATOR RATHER THAN THE SNAPSHOT, and that is the one place the two shapes
        // differ on purpose. A snapshot is what a screen shows - a handful of numbers, copied by
        // value - while the histograms are three collections that only ever travel one way, into
        // the file. Putting arrays in the snapshot would make copying it allocate, for data no
        // screen reads.

        /// <summary> Folds the where-it-hurts half into a level file, clearing the histograms first
        /// when the level is no longer the length they describe. </summary>
        public static void MergeDifficulty(DifficultyStatistics target, RunAccumulator run)
        {
            if (target == null || run == null || run.FrameDuration <= 0) return;

            target.SyncFrameDuration(run.FrameDuration);
            target.DeathsBeforeCheckpoint += run.DeathsBeforeCheckpoint;

            for (var i = 0; i < run.DeathBuckets.Count && i < target.DeathsByBucket.Length; i++)
                target.DeathsByBucket[i] += run.DeathBuckets[i];

            for (var i = 0; i < run.HitBuckets.Count && i < target.HitsByBucket.Length; i++)
                target.HitsByBucket[i] += run.HitBuckets[i];

            foreach (var (frame, deaths) in run.DeathsByCheckpoint)
                for (var i = 0; i < deaths; i++)
                    target.AddCheckpointDeath(frame, true);
        }

        /// <summary> The one-line summary a level card shows. </summary>
        public static LevelProgressBadge BadgeOf(LevelStatistics stats)
            => stats == null || !stats.HasValue
                ? default
                : new LevelProgressBadge(stats.BestProgress, stats.Attempts, stats.Clears,
                    ClearedUnassisted(stats), stats.LastPlayedUtc);

        // A RECORD IS THE ONLY THING THAT KNOWS THE CONDITIONS, which is why this walks them rather
        // than reading a counter: `Clears` is profile-blind, and `FirstClearUtc` is a timestamp. A
        // record carries no outcome of its own either, so a full progress is what stands for having
        // reached the end - the same equality the result screen draws its own 100% from, and true by
        // construction, since BestRun.Progress is a frame count divided by the level's length.
        //
        // Records are few by rule (StatisticsRules.MaxRecordProfiles), so this is a walk over a
        // handful of entries and stays inside the "synchronous and cheap" contract a card list asks
        // of ILevelProgressSource.

        /// <summary> Whether any surviving record finished the level with no bot driving. </summary>
        public static bool ClearedUnassisted(LevelStatistics stats)
        {
            if (stats?.Records == null) return false;

            foreach (var pair in stats.Records)
            {
                if (pair.Key.Bot != BotKind.None) continue;
                if (pair.Value != null && pair.Value.Progress >= 1f) return true;
            }
            return false;
        }

        // Seconds are formatted here rather than in a view, because three screens show the same
        // number and a run that crosses an hour must not read as "75:12" on one of them.
        //
        // INVARIANT CULTURE, like PlayerSpeedOptionsView already formats the speed it shows. The
        // machine locale decides the decimal separator otherwise, so the same build renders "50.0%"
        // or "50,0%" depending on the Windows region - a difference no player asked for, that no
        // localization file controls, and that makes these numbers untestable on half of the
        // machines they run on.

        /// <summary> Formats a duration as m:ss, or h:mm:ss once it passes an hour. </summary>
        public static string FormatSeconds(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0.0) seconds = 0.0;
            if (seconds > StatisticsRules.MaxSeconds) seconds = StatisticsRules.MaxSeconds;

            var total = (long)seconds;
            var hours = total / 3600;
            var minutes = total % 3600 / 60;
            var rest = total % 60;

            return hours > 0
                ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", hours, minutes, rest)
                : string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", minutes, rest);
        }

        /// <summary> Formats a 0-to-1 progress as a percentage the way the result screen shows it. </summary>
        public static string FormatProgress(float progress)
        {
            if (float.IsNaN(progress) || progress < 0f) progress = 0f;
            if (progress > 1f) progress = 1f;

            return (progress * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }
    }
}
