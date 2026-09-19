using BH.SDK.Models.Interfaces;
using BH.SDK.Rules;
using BH.Shared.Logging;

namespace BH.Core.Utils
{
    // THE RESERVATION HALF OF THE NEVER-REUSE RULE. An ObjectId is minted and never given back, so
    // a scope's counter only climbs - it measures how long a level has been EDITED, not how big it
    // is - and at LevelRules.MaxObjectIds there is no next id. What must not happen there is a wrap
    // or a negative: negatives are game-space objects and the three reserved parents
    // (Camera/LocalPlayer/PrefabRoot), so handing one out is a silent collision rather than an
    // error. Reusing a freed id is exactly what the never-reuse rule buys, so that is out too.
    //
    // What is left is to REFUSE, in the shape this codebase already refuses things: a no-op Redo,
    // which stays consistent under Undo because nothing was written (OpLevelObjectPrefabId refuses a
    // prefab cycle and OpLevelObjectParent a depth breach the same way). This helper is the ask that
    // precedes the write.
    //
    // A BULK create must ask for the whole run at once. A paste of 200 objects that minted 137 and
    // then refused would leave the scope holding a fragment of what the author asked for, with no
    // single operation to undo - which is the one failure mode worse than refusing outright. Every
    // caller here knows its count up front; a generator, which does not, reserves a whole scope's
    // object budget before it starts (see OpRunGenerator).
    //
    // Docs/Issues/LEVEL_MODEL_ANALYSIS.md section D2 is the record, including the compaction
    // generator this refusal's message points an author at.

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
