using System;
using System.Globalization;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Specifics.Shared.Store
{
    // The ONE throttle every store installer wraps its request in - two copies would be two throttles.
    // The timestamp is device-local storage, not a model member: a member would be a format bump.

    /// <summary> Wraps a store's raw rating request in <see cref="ReviewPromptPolicy"/>. </summary>
    public static class StoreReviewThrottle
    {
        /// <summary> The storage key of the last ask, a round-trip ("O") UTC timestamp. </summary>
        public const string StorageKey = "bh_store_review_last";

        /// <summary> A request taking the profile's total clears. The ask is recorded BEFORE the request
        /// runs, so a request that throws still counts; the exception is logged, never rethrown. </summary>
        public static Func<int, UniTask> Wrap(Func<UniTask> request, Func<string> load, Action<string> save,
            Func<DateTime> utcNow)
        {
            return async totalClears =>
            {
                var now = utcNow();
                if (!ReviewPromptPolicy.ShouldAsk(totalClears, Parse(load()), now)) return;

                save(now.ToString("O", CultureInfo.InvariantCulture));
                try
                {
                    await request();
                }
                catch (Exception e)
                {
                    BHLogger.LogWarning($"Store review request failed: {e}", null,
                        nameof(StoreReviewThrottle));
                }
            };
        }

        private static DateTime? Parse(string stored)
        {
            if (string.IsNullOrEmpty(stored)) return null;
            return DateTime.TryParse(stored, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind,
                out var value)
                ? value.ToUniversalTime()
                : null;
        }
    }
}
