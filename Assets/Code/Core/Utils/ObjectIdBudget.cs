using BH.SDK.Models.Interfaces;
using BH.SDK.Rules;
using BH.Shared.Logging;

namespace BH.Core.Utils
{
    // Never-reuse rule, reservation half: the counter only climbs, and at MaxObjectIds there is no next id
    // (no wrap, no negative). So REFUSE as a no-op Redo; a BULK create reserves the whole run at once.
    // Record: Docs/Issues/LEVEL_MODEL_ANALYSIS.md section D2

    /// <summary> Asks a scope's id counter whether a create can be committed whole, and says so
    /// once, loudly, when it cannot. </summary>
    public static class ObjectIdBudget
    {
        /// <summary> How much headroom a run of unknown size demands before it may start - a whole
        /// scope's object budget, since that is the most a single run can legitimately produce. </summary>
        public const int BulkRunReserve = LevelRules.MaxObjects;

        /// <summary> True when <paramref name="counter"/> can mint <paramref name="count"/> ids.
        /// False is a refusal the caller must honour by writing nothing at all. </summary>
        public static bool TryReserve(IObjectIdCounter counter, int count, string what)
        {
            if (counter == null) return false;
            if (counter.CanMintObjectIds(count)) return true;

            BHLogger.LogError<IObjectIdCounter>(
                $"{what} needs {count} object id(s) and this scope has {counter.GetRemainingObjectIds()} " +
                $"left of {LevelRules.MaxObjectIds} - refused. Ids are never reused, so the only way " +
                "back is to renumber the level and reset its counters.");
            return false;
        }
    }
}
