using System;
using System.Collections.Generic;
using BH.Services.Shared.Build;

namespace BH.Services.Shared.Achievements
{
    /// <summary> One heading of the achievements screen and its entries, in catalog order. </summary>
    public readonly struct AchievementSection
    {
        public readonly AchievementGroup Group;
        public readonly IReadOnlyList<AchievementDefinition> Entries;

        public AchievementSection(AchievementGroup group, IReadOnlyList<AchievementDefinition> entries)
        {
            Group = group;
            Entries = entries;
        }
    }

    /// <summary> Narrows the catalog to one build and lays it out by group. Pure. </summary>
    public static class AchievementCatalogFilter
    {
        /// <summary> This build's catalog. </summary>
        public static IReadOnlyList<AchievementDefinition> ForThisBuild() =>
            For(AchievementCatalog.All, BuildSpecifications.GetDistributionChannel());

        /// <summary> The entries a build of <paramref name="channel"/> lists, order kept. </summary>
        public static IReadOnlyList<AchievementDefinition> For(IReadOnlyList<AchievementDefinition> all,
            GameDistributionChannel channel)
        {
            var result = new List<AchievementDefinition>(all.Count);
            foreach (var definition in all)
                if (definition.IsOn(channel))
                    result.Add(definition);
            return result;
        }

        /// <summary> One section per group that has entries, in the group's declaration order. </summary>
        public static IReadOnlyList<AchievementSection> Sections(IReadOnlyList<AchievementDefinition> definitions)
        {
            var sections = new List<AchievementSection>();
            foreach (AchievementGroup group in Enum.GetValues(typeof(AchievementGroup)))
            {
                var entries = new List<AchievementDefinition>();
                foreach (var definition in definitions)
                    if (definition.Group == group)
                        entries.Add(definition);

                if (entries.Count > 0) sections.Add(new AchievementSection(group, entries));
            }

            return sections;
        }
    }
}
