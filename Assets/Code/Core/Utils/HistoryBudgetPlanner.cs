using BH.Core.Models.Controls;

namespace BH.Core.Utils
{
    // AudioLoadPlanner's shape exactly: what the author asked for, times what the device is, resolves
    // to one number. It lives here rather than in GameEditor because deciding and enforcing are
    // different questions - OperationGraph only knows how to obey a ceiling - and because a pure
    // static in Core can be exercised with no editor, no settings file and no engine.
    //
    // WHY A DESKTOP GETS NO CEILING AT ALL. The history is bounded by HistoryLength either way, and a
    // desktop that runs out of memory swaps; a phone is killed, with no second warning on iOS. So the
    // two answers are not "a big number and a small number" - they are "the node budget is enough"
    // and "it is not", which is the same split AudioLoadPlanner makes between CompressedInMemory and
    // DecompressOnLoad and for the same reason: the game pays where memory is scarce.
    //
    // THE MOBILE NUMBER IS A CLIFF, NOT A BUDGET. It is roughly four whole copies of the heaviest
    // level this project has, so an ordinary session of 512 operations cannot reach it and neither
    // can a few mass edits; what it catches is the run of them that would otherwise take the process
    // out. Sized off a measurement rather than a guess - the 55k-object level's own native footprint
    // is ~17.6 MB and its managed model ~1.5 MB, so this ceiling is worth a couple of hundred MB in
    // the worst case, against a phone budget of roughly 1.5 GB.

    /// <summary> How many cached level objects the editor's operation history may hold. </summary>
    public static class HistoryBudgetPlanner
    {
        /// <summary> What a negative <c>HistoryObjects</c> resolves to on a phone. </summary>
        public const int MobileObjects = 200_000;

        /// <summary> No ceiling beyond the node count. </summary>
        public const int Unlimited = 0;

        /// <summary> The authored setting, resolved for this device. Zero means no ceiling. </summary>
        public static int Resolve(int authored, PlatformKind platform)
        {
            if (authored >= 0) return authored;

            return platform == PlatformKind.Mobile ? MobileObjects : Unlimited;
        }
    }
}
