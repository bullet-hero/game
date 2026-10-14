using System;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.Services.Root.Services.Cloud;
using BH.Services.Shared.Progress;
using BH.Shared.Logging;
using BH.Shared.Progress;
using Cysharp.Threading.Tasks;

namespace BH.Services.Root.Services
{
    // Deletes from a browser, where no level is open (EditorService.Delete is for the open one). Statistics
    // and backups live outside the folder and go only when ticked, each independently. The folder goes
    // FIRST: a crash then leaves orphan statistics, never a playable level that lost its history.

    /// <summary> Removes a level from disk, optionally with its statistics and its backups. </summary>
    public class LevelDeleteService
    {
        private readonly LevelLoaderService _levelLoader;
        private readonly LevelsCache _levelsCache;
        private readonly LevelsExplorer _levelsExplorer;
        private readonly StatisticsService _statistics;
        private readonly BusyGateService _busy;
        private readonly LoadingScreenService _loading;
        private readonly CloudSyncService _cloud;

        public LevelDeleteService(LevelLoaderService levelLoader, LevelsCache levelsCache,
            LevelsExplorer levelsExplorer, StatisticsService statistics,
            BusyGateService busy, LoadingScreenService loading, CloudSyncService cloud)
        {
            _cloud = cloud;
            _levelLoader = levelLoader;
            _levelsCache = levelsCache;
            _levelsExplorer = levelsExplorer;
            _statistics = statistics;
            _busy = busy;
            _loading = loading;
        }

        /// <summary>
        /// Deletes the folder and, if asked, its statistics and backups, then rescans. False when nothing
        /// was deleted (invalid level, no folder, refused busy slot).
        /// </summary>
        public async UniTask<bool> DeleteAsync(LevelMetaInfo info, bool deleteStatistics,
            bool deleteBackups, CancellationToken token = default)
        {
            if (info.IsNotValid()) return false;

            // A level with no folder is a shipped one, and every caller has already refused it
            // through LevelWritability - this is the second lock on the same door, because what is
            // behind it is a recursive directory delete.
            if (info.LevelDirectory == null) return false;

            // Taken synchronously, before the first await, and dropped silently when refused: the
            // player pressed a button twice, they did not ask for a second delete.
            if (!_busy.TryEnter(out var slot)) return false;
            using var _ = slot;

            // Unlike a save this covers the screen: the browser behind it is about to be rebuilt from
            // a fresh scan, and the row the player pressed will not be in it.
            using var session = _loading.Begin(LoadingStage.Deleting);

            var levelId = info.Meta.LevelId;
            var own = _levelsExplorer.IsWritable(info);

            // A READ-ONLY SOURCE LETS GO FIRST (the workshop unsubscribes), or the folder deleted
            // below comes straight back with the next download. A source that cannot release keeps
            // its folder, and a level from a source with no release step is not deletable at all.
            if (!own)
            {
                var releasable = _levelsExplorer.ReleasableSourceOf(info);
                if (releasable == null) return false;
                if (!await releasable.ReleaseAsync(info.LevelDirectory, token)) return false;
            }

            try
            {
                await _levelLoader.DeleteLevel(info.LevelDirectory);
            }
            catch (Exception exception)
            {
                BHLogger.LogError<LevelDeleteService>(
                    $"Could not delete the level folder {info.LevelDirectory.FullName}: {exception}");
                return false;
            }

            // A metadata-less stub of a non-Guid folder carries LevelId.Null and owns nothing here.
            if (levelId.IsEnabled())
            {
                // Only the player's own levels sync, so only their deletion travels.
                if (own) _cloud.RecordDeletion(levelId);
                if (deleteStatistics) await _statistics.DeleteLevelAsync(levelId);
                if (deleteBackups) await LevelBackupService.DeleteBackups(levelId);
            }

            // CLEAR THEN FETCH, never Fetch alone: Fetch only ADDS what a source offers, so the row
            // for a level that is gone would stay in the cache's list until something else emptied it.
            _levelsCache.Clear();
            await _levelsExplorer.Fetch(token);

            return true;
        }
    }
}