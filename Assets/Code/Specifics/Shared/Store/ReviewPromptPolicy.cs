using System;

namespace BH.Specifics.Shared.Store
{
    /// <summary> When a store's rating prompt may be requested. Shared by every store integration. </summary>
    public static class ReviewPromptPolicy
    {
        /// <summary> Clears a profile needs before it is ever asked. </summary>
        public const int MinCompletedLevels = 3;

        /// <summary> The least time between two asks. </summary>
        public static readonly TimeSpan Cooldown = TimeSpan.FromDays(60);

        /// <summary> True when the profile has cleared enough and was never asked, or was asked at least
        /// <see cref="Cooldown"/> ago. A last ask in the future (a clock moved back) is false. </summary>
        public static bool ShouldAsk(int totalClears, DateTime? lastAskedUtc, DateTime nowUtc)
        {
            if (totalClears < MinCompletedLevels) return false;
            if (lastAskedUtc == null) return true;
            if (lastAskedUtc.Value > nowUtc) return false;

            return nowUtc - lastAskedUtc.Value >= Cooldown;
        }
    }
}
