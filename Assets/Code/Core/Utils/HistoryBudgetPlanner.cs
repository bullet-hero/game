using BH.Core.Models.Controls;

namespace BH.Core.Utils
{
    // AudioLoadPlanner's shape: what the author asked for x what the device is -> one number, in Core so
    // a pure static is testable. Desktop gets no ceiling (it swaps), a phone is killed - a cliff, not a
    // budget. Why that number, with measurements: Docs/Architecture/OPERATION_GRAPH.md ("The node budget").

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
