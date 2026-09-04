using System.Collections.Generic;
using System.Threading;
using BH.Core.Services;
using BH.SDK.Models.Primitives;
using BH.Services.Shared.Levels;
using BH.Services.Shared.Progress;
using Cysharp.Threading.Tasks;

namespace BH.Services.Root.Services
{
    /// <summary> Which kept files a cleanup is about. </summary>
    public enum CacheCleanupKind : byte
    {
        /// <summary>Statistics of levels no source lists any more.</summary>
        OrphanStatistics,

        /// <summary>Backups of levels no source lists any more.</summary>
        OrphanBackups,

        /// <summary>Every statistics file, the device-wide one included.</summary>
        AllStatistics,

        /// <summary>Every backup of every level.</summary>
        AllBackups,
    }

    // WHAT A CLEANUP WOULD DO, resolved before anything is deleted. Splitting the plan from the
    // deletion is not ceremony: the confirmation has to name a NUMBER, and a number produced by a
    // second scan taken after the player agreed is a number about a different moment. It is also
    // what lets a refusal be shown as a refusal rather than as "0 files deleted", which reads as
    // success.

    /// <summary> A cleanup as it stands right now: what it covers, and whether it may run. </summary>
    public readonly struct CacheCleanupPlan
    {
        public readonly CacheCleanupKind Kind;

        /// <summary>The levels this would sweep. Null for the two whole-store kinds.</summary>
        public readonly IReadOnlyList<LevelId> Levels;

        public readonly int Count;

        /// <summary>True when the scan of the level sources came back empty and an orphan sweep
        /// therefore cannot be trusted - see LevelCacheOrphans.</summary>
        public readonly bool Refused;

        public CacheCleanupPlan(CacheCleanupKind kind, IReadOnlyList<LevelId> levels, int count,
            bool refused)
        {
            Kind = kind;
            Levels = levels;
            Count = count;
            Refused = refused;
        }
    }

    // THE FOUR BUTTONS IN SETTINGS -> OTHER. Statistics and backups both outlive the level they
    // belong to, on purpose - progress and copies have to survive a level folder being zipped,
    // shared and deleted - and until now nothing ever collected what was left behind.
    //
    // AN ORPHAN SWEEP RESCANS THE SOURCES FIRST, and refuses on an empty result. The known set is a
    // walk of every configured source, and an empty walk means "the folder is not there yet", "the
    // scan was cancelled" or "a source threw" at least as often as it means "this device owns no
    // levels" - and the first three, treated as the fourth, delete the player's entire history from
    // a button labelled as a cleanup. LevelCacheOrphans is where that refusal is decided and tested.

    /// <summary> Sweeps statistics and backups left behind by levels that no longer exist. </summary>
    public class LevelCacheCleanupService
    {
        private readonly LevelsCache _levelsCache;
        private readonly LevelsExplorer _levelsExplorer;
        private readonly StatisticsService _statistics;
        private readonly BusyGateService _busy;

        private readonly List<LevelId> _known = new();
        private readonly List<LevelId> _orphans = new();

        public LevelCacheCleanupService(LevelsCache levelsCache, LevelsExplorer levelsExplorer,
            StatisticsService statistics, BusyGateService busy)
        {
            _levelsCache = levelsCache;
            _levelsExplorer = levelsExplorer;
            _statistics = statistics;
            _busy = busy;
        }

        /// <summary> What this cleanup covers right now. Rescans the level sources for the two orphan
        /// kinds; the whole-store kinds only count what is on disk. </summary>
        public async UniTask<CacheCleanupPlan> PlanAsync(CacheCleanupKind kind,
            CancellationToken token = default)
        {
            switch (kind)
            {
                case CacheCleanupKind.AllStatistics:
                    return new CacheCleanupPlan(kind, null,
                        StatisticsStore.ListStoredLevels().Count, refused: false);

                case CacheCleanupKind.AllBackups:
                    return new CacheCleanupPlan(kind, null,
                        LevelBackupService.ListBackedUpLevels().Count, refused: false);
            }

            await _levelsExplorer.Fetch(token);

            _known.Clear();
            foreach (var info in _levelsCache.List)
            {
                if (info.IsValid()) _known.Add(info.Meta.LevelId);
            }

            var found = kind == CacheCleanupKind.OrphanStatistics
                ? StatisticsStore.ListStoredLevels()
                : LevelBackupService.ListBackedUpLevels();

            if (!LevelCacheOrphans.TryResolve(_known, found, _orphans))
                return new CacheCleanupPlan(kind, null, 0, refused: true);

            // Copied out, because _orphans is reused by the next plan and the caller holds this one
            // across a confirmation the player may take their time over.
            var levels = _orphans.ToArray();
            return new CacheCleanupPlan(kind, levels, levels.Length, refused: false);
        }

        /// <summary> Carries the plan out. Returns how many files or folders actually went; zero for
        /// a refused or empty plan. </summary>
        public async UniTask<int> ApplyAsync(CacheCleanupPlan plan)
        {
            if (plan.Refused) return 0;

            // Every write takes the slot, not only the ones going through EditorService - a deletion
            // sweep running beside an autosave is exactly the collision it exists to stop.
            if (!_busy.TryEnter(out var slot)) return 0;
            using var _ = slot;

            switch (plan.Kind)
            {
                case CacheCleanupKind.OrphanStatistics:
                    return await _statistics.DeleteLevelsAsync(plan.Levels);

                case CacheCleanupKind.OrphanBackups:
                    return await LevelBackupService.DeleteBackups(plan.Levels);

                case CacheCleanupKind.AllStatistics:
                    return await _statistics.ClearAllAsync();

                case CacheCleanupKind.AllBackups:
                    return await LevelBackupService.ClearAllBackups();

                default:
                    return 0;
            }
        }
    }
}
