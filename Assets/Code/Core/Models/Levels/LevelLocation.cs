using System.IO;
using BH.SDK.Serialization.Serializers;

namespace BH.Core.Models.Levels
{
    // WHERE A LEVEL'S FILES ARE, in the one shape every loader below the browser can take. It
    // exists because "a level is a folder" stopped being true: a level the game itself ships lives
    // inside StreamingAssets, which on Android is a set of zip entries with no directory to hand
    // anybody, so LevelLoaderService can no longer take a DirectoryInfo and be done.
    //
    // It is NOT LevelSourceEntry. That type carries a SourceId, which is a fact about the SCAN and
    // a concept belonging to the browser; handing it down to Core would make the loader take a
    // parameter it must never read. This is the half of an entry that says where to read from, and
    // nothing else.
    //
    // THE TWO FORMATS ARE ONLY MEANINGFUL FOR AN ADDRESSED LEVEL. A folder is probed
    // (PathUtils.FindDataFile tries .json then .blob with File.Exists), which is exactly what
    // cannot be done against zip entries - so an addressed level states both up front, out of
    // index.json, and they are ignored for a directory.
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
