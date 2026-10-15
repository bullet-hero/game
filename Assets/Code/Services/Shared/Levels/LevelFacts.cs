using System;
using System.Collections.Generic;
using BH.Core.Models;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Utils.Performance;
using BH.Services.Shared.Statistics;

namespace BH.Services.Shared.Levels
{
    // PLAIN VALUES, so the predicate that reads them can be tested without a LevelMetaInfo - which
    // wants a folder, a texture and a serializer format to exist - and so a rebuild reads each level's
    // metadata and badge once rather than once per filter group.

    /// <summary> What LevelFilterMath reads about one level. </summary>
    public readonly struct LevelFacts
    {
        public readonly string SourceId;

        /// <summary> The metadata itself was refused as newer, so nothing else here was read. </summary>
        public readonly bool Unread;

        public readonly bool NewerThanBuild;

        /// <summary> Exactly one bit. </summary>
        public readonly LevelAiFilter Ai;

        public readonly float Duration;
        public readonly AgeRating Age;

        /// <summary> The stored value, unclamped; read it through DifficultyRules.Read. </summary>
        public readonly int Difficulty;
        public readonly bool Protected;
        public readonly IReadOnlyList<string> Tags;
        public readonly bool HasBadge;
        public readonly LevelProgressBadge Badge;

        /// <summary> How the level scores on this device; Unknown when it was never measured. </summary>
        public readonly PerformanceBand Performance;

        public LevelFacts(string sourceId, bool unread, bool newerThanBuild, LevelAiFilter ai,
            float duration, AgeRating age, int difficulty, bool @protected, IReadOnlyList<string> tags,
            bool hasBadge, LevelProgressBadge badge, PerformanceBand performance = PerformanceBand.Unknown)
        {
            SourceId = sourceId;
            Unread = unread;
            NewerThanBuild = newerThanBuild;
            Ai = ai;
            Duration = duration;
            Age = age;
            Difficulty = difficulty;
            Protected = @protected;
            Tags = tags;
            HasBadge = hasBadge;
            Badge = badge;
            Performance = performance;
        }

        /// <summary> Reads the facts off a listed level. A null progress source has no badges; a null scorer
        /// leaves every level Unknown. </summary>
        public static LevelFacts Of(in LevelMetaInfo info, string sourceId, ILevelProgressSource progress,
            Func<LevelMeta, PerformanceBand> performance = null)
        {
            var meta = info.Meta;

            // ContainsAiContent first: a level declaring No with an AI-generated resource inside it
            // still contains AI content, and that is the answer a player filtering on it wants.
            var ai = meta.ContainsAiContent() ? LevelAiFilter.Yes
                : meta.LevelAiGenerated == AiGeneration.No ? LevelAiFilter.No
                : LevelAiFilter.Unspecified;

            var badge = default(LevelProgressBadge);
            var hasBadge = progress != null && progress.TryGetBadge(meta.LevelId, out badge);

            return new LevelFacts(sourceId, info.NewerFile, info.NewerThanThisBuild, ai,
                meta.LevelDuration, meta.LevelAgeRating, meta.LevelDifficulty, info.LevelProtected, meta.LevelTags,
                hasBadge, badge, performance?.Invoke(meta) ?? PerformanceBand.Unknown);
        }
    }
}
