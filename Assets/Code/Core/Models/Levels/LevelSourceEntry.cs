using System.IO;
using BH.SDK.Serialization.Serializers;

namespace BH.Core.Models.Levels
{
    // ONE LEVEL, AND WHERE IT CAME FROM. The second half is the whole reason this type exists: a
    // level browser that lists more than one source has to be able to say which one each row is
    // from, and LevelMetaInfo cannot answer that - it describes what a level IS, and by the time it
    // is built the directory it was read out of is just a path.
    //
    // WHERE the level is lives in a LevelLocation rather than in fields here, and that split is
    // what lets the loader below take the location without also taking SourceId - a fact about the
    // scan that Core has no business reading. A source that is not a folder - the game's own
    // StreamingAssets catalogue, one day a server - simply produces a location with no directory
    // in it, and the browser above never learns which kind it is looking at.

    /// <summary> One level offered by an <see cref="ILevelSource"/>, tagged with the source it came
    /// from. </summary>
    public readonly struct LevelSourceEntry
    {
        /// <summary> Id of the <see cref="ILevelSource"/> this came from. </summary>
        public readonly string SourceId;

        /// <summary> Where this level's files are. </summary>
        public readonly LevelLocation Location;

        private LevelSourceEntry(string sourceId, LevelLocation location)
        {
            SourceId = sourceId;
            Location = location;
        }

        /// <summary> An entry a folder-backed source produces. </summary>
        public static LevelSourceEntry OfDirectory(string sourceId, DirectoryInfo directory)
            => new(sourceId, LevelLocation.OfDirectory(directory));

        /// <summary> An entry a source with no filesystem behind it produces. The formats come from
        /// the source's own catalogue, since nothing here can probe for them. </summary>
        public static LevelSourceEntry OfAddress(string sourceId, string baseUri,
            SerializationType metaFormat, SerializationType levelFormat)
            => new(sourceId, LevelLocation.OfUri(baseUri, metaFormat, levelFormat));

        /// <summary> Whether this entry can be opened through the ordinary file loaders. </summary>
        public bool IsDirectory => Location.IsDirectory;
    }
}
