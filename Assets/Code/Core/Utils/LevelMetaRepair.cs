using System;
using System.IO;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using BH.SDK.Models.Values;

namespace BH.Core.Utils
{
    // Identity is the folder name: a fresh id per scan would mint a new statistics file per launch.
    // Why a stub exists at all: Docs/Architecture/FILE_IO.md, "LevelLoaderService".

    /// <summary> The metadata a level folder gets when its own is missing or unreadable. </summary>
    public static class LevelMetaRepair
    {
        /// <summary> The suffix a damaged metadata file is moved aside under. </summary>
        public const string DamagedSuffix = ".bak";

        /// <summary> The placeholder a stub carries: the folder's Guid name as the id (else
        /// <see cref="LevelId.Null"/>), the folder name as the title, whichever cover file exists. </summary>
        public static LevelMeta CreatePlaceholder(DirectoryInfo levelDirectory)
        {
            var meta = new LevelMeta
            {
                LevelId = Guid.TryParse(levelDirectory.Name, out var guid) ? new LevelId(guid) : LevelId.Null,
                LevelName = new StringValue(levelDirectory.Name),
            };

            foreach (var name in LevelLogoFile.FileNamesAll)
            {
                if (!File.Exists(Path.Combine(levelDirectory.FullName, name))) continue;

                meta.LevelLogo = new ResourceKey(ResourceUriType.LevelPath, name);
                break;
            }

            return meta;
        }

        /// <summary> The metadata a repair writes: the placeholder, with a fresh id when it has
        /// none. </summary>
        public static LevelMeta CreateRepaired(LevelMeta placeholder)
        {
            var meta = placeholder.Copy();
            if (!meta.LevelId.IsEnabled()) meta.LevelId = LevelId.NewId();
            return meta;
        }

        /// <summary> Moves an unreadable metadata file to its name plus <see cref="DamagedSuffix"/>,
        /// replacing an older one. Null when there is none; throws when the move fails. </summary>
        public static FileInfo MoveDamagedAside(DirectoryInfo levelDirectory)
        {
            var found = PathUtils.FindDataFile(levelDirectory, FileNames.MetadataFileBaseName);
            if (found == null) return null;

            var source = found.Value.File;
            var target = new FileInfo(source.FullName + DamagedSuffix);

            if (target.Exists) target.Delete();
            source.MoveTo(target.FullName);

            return new FileInfo(target.FullName);
        }
    }
}
