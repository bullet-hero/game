using System;
using System.IO;
using BH.SDK.Models;
using BH.SDK.Models.Profile;
using BH.SDK.Services.Profile;

namespace BH.Services.Shared.Cloud
{
    // The whitelist is ProfileLayout's, narrowed to SyncedCategories: what a profile is, the cloud never
    // decides again. Names compare case-insensitively, since one cloud serves Windows and Linux alike.

    /// <summary> The one mapping between a path relative to the persistent-data root and a cloud
    /// name, and the whitelist of what syncs. </summary>
    public static class CloudPaths
    {
        public const char Separator = '/';

        /// <summary> How two cloud names compare. </summary>
        public static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

        /// <summary> The profile categories mirrored to the cloud. A level is synced as a unit, every
        /// file of its folder at once; everything else file by file. </summary>
        public const ProfileCategory SyncedCategories = ProfileCategory.Settings | ProfileCategory.Statistics |
                                                        ProfileCategory.Levels | ProfileCategory.Library |
                                                        ProfileCategory.Skins;

        // Measured on Steam: a longer name is written and read back whole, but listed cut to this length,
        // so it could never be matched again. Docs/Architecture/CLOUD_SAVES.md, "Steam's own limits"

        /// <summary> The longest cloud name that syncs. </summary>
        public const int MaxNameLength = 199;

        private const string TemporarySuffix = ".tmp";

        /// <summary> The cloud name of a relative path, either separator accepted, or null when the
        /// path is not synced or not a plain relative path. </summary>
        public static string ToCloudName(string relativePath)
        {
            var name = Normalize(relativePath);
            return name != null && IsSynced(name) ? name : null;
        }

        /// <summary> The relative path, in this platform's separators, a cloud name lands at; null
        /// for a name that is not synced or not safe to write. </summary>
        public static string ToRelativePath(string cloudName)
        {
            var name = Normalize(cloudName);
            if (name == null || !IsSynced(name)) return null;

            return Path.DirectorySeparatorChar == Separator
                ? name
                : name.Replace(Separator, Path.DirectorySeparatorChar);
        }

        /// <summary> The category of an already normalized cloud name, or None. </summary>
        public static ProfileCategory CategoryOf(string name)
        {
            if (name == null) return ProfileCategory.None;

            // ProfileLayout compares ordinally, the cloud does not: match on the lower-cased spelling.
            return ProfileLayout.CategoryOf(name.ToLowerInvariant());
        }

        /// <summary> Whether a normalized name is mirrored at all. </summary>
        public static bool IsSynced(string name)
        {
            if (name.Length > MaxNameLength) return false;
            if (name.EndsWith(TemporarySuffix, StringComparison.OrdinalIgnoreCase)) return false;

            var category = CategoryOf(name);
            return category != ProfileCategory.None && (SyncedCategories & category) == category;
        }

        /// <summary> The cloud prefix every file of one level folder carries. </summary>
        public static string LevelPrefix(string folder) => FileNames.LevelDirectory + Separator + folder + Separator;

        /// <summary> The level folder a normalized name under <c>levels/</c> belongs to, or null. </summary>
        public static string LevelFolderOf(string name)
        {
            if (CategoryOf(name) != ProfileCategory.Levels) return null;

            var start = FileNames.LevelDirectory.Length + 1;
            var end = name.IndexOf(Separator, start);
            return end < 0 ? null : name.Substring(start, end - start);
        }

        /// <summary> Whether a name is the device-wide statistics file, which merges with the
        /// levels'. </summary>
        public static bool IsGlobalStatistics(string name) =>
            Comparer.Equals(name, FileNames.StatisticsDirectory + Separator + FileNames.StatisticsFileName);

        /// <summary> Whether a name is the achievements record, which merges as a union of ids. </summary>
        public static bool IsAchievements(string name) =>
            Comparer.Equals(name, FileNames.StatisticsDirectory + Separator + FileNames.AchievementsFileName);

        private static string Normalize(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;

            var name = path.Replace('\\', Separator);
            if (name[0] == Separator || name.IndexOf(':') >= 0) return null;

            foreach (var segment in name.Split(Separator))
                if (segment.Length == 0 || segment == "." || segment == "..")
                    return null;

            return name;
        }
    }
}
