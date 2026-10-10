using System.IO;
using BH.SDK.Serialization.Serializers;

namespace BH.Core.Models.Levels
{
    // Where a level's files are, in the shape every loader below the browser takes (no SourceId: a fact about
    // the SCAN). The two formats matter only for an ADDRESSED level; a folder is probed. LEVEL_BROWSER.md
    public readonly struct LevelLocation
    {
        /// <summary> The level's folder, or null for a level with no filesystem behind it. </summary>
        public readonly DirectoryInfo Directory;

        /// <summary> Resolved base - the folder's full path, or the URI its files hang off. </summary>
        public readonly string BaseLocation;

        /// <summary> Format of metadata.*, stated rather than probed. Directory levels ignore it. </summary>
        public readonly SerializationType MetaFormat;

        /// <summary> Format of level.*, stated rather than probed. Directory levels ignore it. </summary>
        public readonly SerializationType LevelFormat;

        private LevelLocation(DirectoryInfo directory, string baseLocation,
            SerializationType metaFormat, SerializationType levelFormat)
        {
            Directory = directory;
            BaseLocation = baseLocation;
            MetaFormat = metaFormat;
            LevelFormat = levelFormat;
        }

        /// <summary> A level in a real folder, whose formats are resolved by probing it. </summary>
        public static LevelLocation OfDirectory(DirectoryInfo directory)
            => new(directory, directory?.FullName, SerializationType.Json, SerializationType.Json);

        /// <summary> A level read through URIs, whose formats a catalogue already stated. </summary>
        public static LevelLocation OfUri(string baseUri, SerializationType metaFormat,
            SerializationType levelFormat)
            => new(null, baseUri, metaFormat, levelFormat);

        /// <summary> Whether this can be read through the ordinary file paths. </summary>
        public bool IsDirectory => Directory != null;

        public bool IsValid() => !string.IsNullOrWhiteSpace(BaseLocation);
        public bool IsNotValid() => string.IsNullOrWhiteSpace(BaseLocation);
    }
}
