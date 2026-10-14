using System;
using BH.Services.Shared.Build;

namespace BH.Services.Shared.Achievements
{
    // Id is never renamed or removed once shipped: Steam keys by it (it IS the API name), Play by
    // GooglePlayId, and players' files hold it. Everything else may be retuned freely, never a bump.

    /// <summary> One achievement of the catalog: what unlocks it, where it is listed and mirrored. </summary>
    public sealed class AchievementDefinition
    {
        /// <summary> The stable id, <c>[a-z0-9_]</c>. </summary>
        public string Id { get; }

        public AchievementGroup Group { get; }
        public AchievementMetric Metric { get; }

        /// <summary> Unlocked once the metric reaches this. Zero or less never unlocks - a value not set yet. </summary>
        public long Threshold { get; }

        /// <summary> Shown as a secret until unlocked. </summary>
        public bool Hidden { get; }

        /// <summary> The channels whose builds list it; null is every channel. </summary>
        public GameDistributionChannel[] Channels { get; }

        /// <summary> The id Play Console generated for it; null keeps it local on Google Play. </summary>
        public string GooglePlayId { get; }

        /// <summary> Play Games' points: a multiple of five. Not shown by the game itself. </summary>
        public int Points { get; }

        /// <summary> Its name's string key. </summary>
        public string NameKey => AchievementKeys.Name(Id);

        /// <summary> Its description's string key. </summary>
        public string DescriptionKey => AchievementKeys.Description(Id);

        public AchievementDefinition(string id, AchievementGroup group, AchievementMetric metric, long threshold,
            int points, bool hidden = false, GameDistributionChannel[] channels = null, string googlePlayId = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Group = group;
            Metric = metric;
            Threshold = threshold;
            Points = points;
            Hidden = hidden;
            Channels = channels;
            GooglePlayId = googlePlayId;
        }

        /// <summary> Whether a build of <paramref name="channel"/> lists it. </summary>
        public bool IsOn(GameDistributionChannel channel) => Channels == null || Array.IndexOf(Channels, channel) >= 0;
    }
}
