using System;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Utils.Performance;
using BH.SDK.Rules;

namespace BH.Services.Shared.Levels
{
    // ONE PREDICATE, NO UI (Tests/LevelFilterMathTests). A level whose metadata was NOT read skips every
    // metadata group (its placeholder holds an id only; dropping it would hide a folder on disk). LENGTH IS
    // COMPARED AS THE CARD SHOWS IT, floored: 119.9 s reads 1:59.

    /// <summary> Whether one level passes a LevelFilter. </summary>
    public static class LevelFilterMath
    {
        // THE LONGEST LEVEL THE FORMAT CAN DESCRIBE - the most frames at the slowest framerate. Past
        // it a duration is junk (a float read out of step lands anywhere), and junk is unknown here
        // exactly as it is on the card, which reads this same bound.

        /// <summary> Durations above this are unknown, not long. </summary>
        public const float MaxDurationSeconds = (float)FrameRules.MaxFrameDuration / FrameRules.MinFramerate;

        /// <summary> Whether a duration is one a card would print. </summary>
        public static bool IsKnownDuration(float seconds)
            => seconds > 0f && !float.IsNaN(seconds) && !float.IsInfinity(seconds)
               && seconds <= MaxDurationSeconds;

        public static bool Matches(LevelFilter filter, in LevelFacts facts, bool hasProgress, DateTime nowUtc)
        {
            if (filter.MutedSources.Contains(facts.SourceId ?? string.Empty)) return false;
            if (filter.HideNewer && facts.NewerThanBuild) return false;
            if (facts.Unread) return true;

            if (filter.HideProtected && facts.Protected) return false;
            if ((filter.Ai & facts.Ai) == 0) return false;
            if ((filter.Performance & PerformanceOf(facts.Performance)) == 0) return false;
            if (!MatchesLength(filter, facts.Duration)) return false;
            if (!MatchesAge(filter, facts.Age)) return false;
            if (!MatchesTags(filter, facts)) return false;

            if (!hasProgress) return true;

            if ((filter.Progress & ProgressOf(facts)) == 0) return false;
            return MatchesRecent(filter, facts, nowUtc);
        }

        /// <summary> The filter bit a band falls under. </summary>
        public static LevelPerformanceFilter PerformanceOf(PerformanceBand band) => band switch
        {
            PerformanceBand.Holds => LevelPerformanceFilter.Holds,
            PerformanceBand.Tight => LevelPerformanceFilter.Tight,
            PerformanceBand.Drops => LevelPerformanceFilter.Drops,
            PerformanceBand.SevereDrops => LevelPerformanceFilter.SevereDrops,
            PerformanceBand.DoesNotHold => LevelPerformanceFilter.DoesNotHold,
            _ => LevelPerformanceFilter.Unknown,
        };

        /// <summary> The one progress state a level is in. </summary>
        public static LevelProgressFilter ProgressOf(in LevelFacts facts)
        {
            if (!facts.HasBadge || !facts.Badge.HasValue) return LevelProgressFilter.Unplayed;
            if (facts.Badge.ClearedByBotOnly) return LevelProgressFilter.ClearedByBot;
            if (facts.Badge.Cleared) return LevelProgressFilter.Cleared;
            return LevelProgressFilter.Started;
        }

        private static bool MatchesLength(LevelFilter filter, float duration)
        {
            if (filter.MinSeconds <= 0 && filter.MaxSeconds <= 0) return true;
            if (!IsKnownDuration(duration)) return filter.IncludeUnknownDuration;

            var seconds = (int)Math.Floor(duration);
            if (filter.MinSeconds > 0 && seconds < filter.MinSeconds) return false;
            if (filter.MaxSeconds > 0 && seconds > filter.MaxSeconds) return false;
            return true;
        }

        private static bool MatchesAge(LevelFilter filter, AgeRating age)
        {
            if (age == AgeRating.Unrated) return filter.IncludeUnrated;
            return (byte)age <= (byte)filter.MaxAge;
        }

        // AN UNTAGGED LEVEL IS NEVER EXCLUDED and never satisfies a requirement. Excluding is "not
        // that", and a level that claims nothing is not that; requiring is an explicit ask for
        // something the level does not claim to be.
        private static bool MatchesTags(LevelFilter filter, in LevelFacts facts)
        {
            var tags = facts.Tags;
            var count = tags?.Count ?? 0;

            if (filter.ExcludedTags.Count > 0)
            {
                for (var i = 0; i < count; i++)
                    if (tags[i] != null && filter.ExcludedTags.Contains(tags[i]))
                        return false;
            }

            if (filter.RequiredTags.Count == 0) return true;
            if (count == 0) return false;

            if (filter.TagMode == LevelTagMode.Any)
            {
                for (var i = 0; i < count; i++)
                    if (tags[i] != null && filter.RequiredTags.Contains(tags[i]))
                        return true;
                return false;
            }

            foreach (var required in filter.RequiredTags)
            {
                var found = false;
                for (var i = 0; i < count && !found; i++)
                    found = string.Equals(tags[i], required, StringComparison.OrdinalIgnoreCase);

                if (!found) return false;
            }

            return true;
        }

        private static bool MatchesRecent(LevelFilter filter, in LevelFacts facts, DateTime nowUtc)
        {
            if (filter.Recent == LevelRecentWindow.Any) return true;
            if (!facts.HasBadge || !facts.Badge.HasValue) return false;

            return facts.Badge.LastPlayedUtc >= nowUtc - LevelFilter.WindowOf(filter.Recent);
        }
    }
}
