using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Meta;

namespace BH.Services.Shared.Levels
{
    /// <summary> Which AI declarations a level list shows. A level carries exactly one of them. </summary>
    [Flags]
    public enum LevelAiFilter : byte
    {
        None = 0,
        Yes = 1,
        No = 2,
        Unspecified = 4,
        All = Yes | No | Unspecified,
    }

    /// <summary> Which progress states a level list shows. A level is in exactly one of them. </summary>
    [Flags]
    public enum LevelProgressFilter : byte
    {
        None = 0,
        Unplayed = 1,
        Started = 2,
        Cleared = 4,
        ClearedByBot = 8,
        All = Unplayed | Started | Cleared | ClearedByBot,
    }

    /// <summary> Whether a level must carry every required tag or any one of them. </summary>
    public enum LevelTagMode : byte
    {
        All = 0,
        Any = 1,
    }

    /// <summary> How recently a level must have been played to be listed. </summary>
    public enum LevelRecentWindow : byte
    {
        Any = 0,
        Day = 1,
        Week = 2,
        Month = 3,
    }

    // SESSION STATE, NEVER WRITTEN TO DISK. One of these per browser host lives in LevelBrowserStates,
    // a Root singleton, so it outlives the menu and editor scopes - leaving for a level and coming back
    // finds the list as it was left. A restart starts clean on purpose: a filter forgotten across
    // launches hides levels from somebody who no longer remembers asking for that, and keeping it here
    // rather than in UserSettings is also what keeps the settings model, and its generation, untouched.
    //
    // THE BAR AND THE WINDOW SPLIT IT. Query, sort, direction and sources are on screen in the bar and
    // say what they are doing by being visible; everything else is in the Filters window and is what
    // ActiveCount counts and Reset clears.

    /// <summary> Everything a level browser narrows and orders its list by. </summary>
    public sealed class LevelFilter
    {
        public string Query = string.Empty;
        public LevelSort Sort = LevelSort.Recent;
        public bool Reversed;
        public readonly HashSet<string> MutedSources = new(StringComparer.Ordinal);

        public LevelAiFilter Ai = LevelAiFilter.All;

        /// <summary> Lower bound in whole seconds, inclusive. Zero means no bound. </summary>
        public int MinSeconds;

        /// <summary> Upper bound in whole seconds, inclusive. Zero means no bound. </summary>
        public int MaxSeconds;

        /// <summary> Whether a level with no known length passes a length bound. </summary>
        public bool IncludeUnknownDuration = true;

        public LevelProgressFilter Progress = LevelProgressFilter.All;

        /// <summary> The highest rating listed. Age18 caps nothing. </summary>
        public AgeRating MaxAge = AgeRating.Age18;

        public bool IncludeUnrated = true;
        public bool HideProtected;
        public bool HideNewer;
        public LevelRecentWindow Recent = LevelRecentWindow.Any;

        public readonly HashSet<string> RequiredTags = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> ExcludedTags = new(StringComparer.OrdinalIgnoreCase);
        public LevelTagMode TagMode = LevelTagMode.All;

        /// <summary> Puts the window's groups back to their defaults. The bar's query, sort, direction
        /// and sources are left alone. </summary>
        public void Reset()
        {
            Ai = LevelAiFilter.All;
            MinSeconds = 0;
            MaxSeconds = 0;
            IncludeUnknownDuration = true;
            Progress = LevelProgressFilter.All;
            MaxAge = AgeRating.Age18;
            IncludeUnrated = true;
            HideProtected = false;
            HideNewer = false;
            Recent = LevelRecentWindow.Any;
            RequiredTags.Clear();
            ExcludedTags.Clear();
            TagMode = LevelTagMode.All;
        }

        /// <summary> How many of the window's groups are narrowing the list. Progress and Recent count
        /// only for a host that has progress to filter by. </summary>
        public int ActiveCount(bool hasProgress)
        {
            var count = 0;
            if (Ai != LevelAiFilter.All) count++;
            if (MinSeconds != 0 || MaxSeconds != 0 || !IncludeUnknownDuration) count++;
            if (hasProgress && Progress != LevelProgressFilter.All) count++;
            if (MaxAge != AgeRating.Age18 || !IncludeUnrated) count++;
            if (HideProtected) count++;
            if (HideNewer) count++;
            if (hasProgress && Recent != LevelRecentWindow.Any) count++;
            if (RequiredTags.Count > 0 || ExcludedTags.Count > 0) count++;
            return count;
        }

        /// <summary> The span a recent window covers; zero for Any. </summary>
        public static TimeSpan WindowOf(LevelRecentWindow window)
        {
            switch (window)
            {
                case LevelRecentWindow.Day: return TimeSpan.FromDays(1);
                case LevelRecentWindow.Week: return TimeSpan.FromDays(7);
                case LevelRecentWindow.Month: return TimeSpan.FromDays(30);
                default: return TimeSpan.Zero;
            }
        }
    }
}
