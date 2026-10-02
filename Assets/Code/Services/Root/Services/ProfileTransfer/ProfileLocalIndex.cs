using System;
using System.Collections.Generic;
using System.IO;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Profile;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;

namespace BH.Services.Root.Services.ProfileTransfer
{
    // A level folder described the way a manifest describes one, so the SDK's merge planner compares
    // like with like. The id comes from metadata.* - a level whose metadata is protected, damaged or
    // newer than this build answers LevelId.Null, which the planner treats as "matches nothing": it is
    // never replaced by a merge, only kept.

    /// <summary> Describes the levels under a folder: id, folder name, last write of the level document. </summary>
    public static class ProfileLocalIndex
    {
        /// <summary> One entry per sub-folder of <paramref name="levelsDirectory"/>. Thread-safe;
        /// run it off the main thread. </summary>
        public static List<ProfileLevelEntry> Scan(string levelsDirectory, SerializationService serialization)
        {
            var result = new List<ProfileLevelEntry>();
            var root = new DirectoryInfo(levelsDirectory);
            if (!root.Exists) return result;

            foreach (var folder in root.GetDirectories())
                result.Add(new ProfileLevelEntry(ReadLevelId(folder, serialization), folder.Name,
                    PathUtils.GetLevelModifiedUtc(folder)));

            return result;
        }

        private static LevelId ReadLevelId(DirectoryInfo folder, SerializationService serialization)
        {
            var file = PathUtils.FindDataFile(folder, FileNames.MetadataFileBaseName);
            if (file == null) return LevelId.Null;

            try
            {
                var meta = serialization.DeserializeEnvelope<LevelMeta>(File.ReadAllBytes(file.Value.File.FullName),
                    file.Value.Format);
                return meta?.LevelId ?? LevelId.Null;
            }
            catch (Exception)
            {
                return LevelId.Null;
            }
        }
    }
}
