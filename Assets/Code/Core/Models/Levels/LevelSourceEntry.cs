using System.IO;
using BH.SDK.Serialization.Serializers;

namespace BH.Core.Models.Levels
{
    // One level and which source it came from: LevelMetaInfo cannot say (it describes what a level IS). WHERE
    // it is lives in a LevelLocation, so the loader takes the location without SourceId.

    /// <summary> One level offered by an <see cref="ILevelSource"/>, tagged with the source it came
    /// from. </summary>
    public readonly struct LevelSourceEntry
    {
        /// <summary> Id of the <see cref="ILevelSource"/> this came from. </summary>
        public readonly string SourceId;

        /// <summary> Where this level's files are. </summary>
        public readonly LevelLocation Location;

        // Whether the source vouches for it, apart from where it is. Confirmed is the default, so every
        // source with one way of looking keeps producing exactly what it did.

        /// <summary> Whether the source that produced this entry vouches for it. </summary>
        public readonly LevelSourceConfidence Confidence;

        private LevelSourceEntry(string sourceId, LevelLocation location, LevelSourceConfidence confidence)
        {
            SourceId = sourceId;
            Location = location;
            Confidence = confidence;
        }

        /// <summary> An entry a folder-backed source produces. </summary>
        public static LevelSourceEntry OfDirectory(string sourceId, DirectoryInfo directory,
            LevelSourceConfidence confidence = LevelSourceConfidence.Confirmed)
            => new(sourceId, LevelLocation.OfDirectory(directory), confidence);

        /// <summary> An entry a source with no filesystem behind it produces. The formats come from
        /// the source's own catalogue, since nothing here can probe for them. </summary>
        public static LevelSourceEntry OfAddress(string sourceId, string baseUri,
            SerializationType metaFormat, SerializationType levelFormat)
            => new(sourceId, LevelLocation.OfUri(baseUri, metaFormat, levelFormat),
                LevelSourceConfidence.Confirmed);

        /// <summary> Whether this entry can be opened through the ordinary file loaders. </summary>
        public bool IsDirectory => Location.IsDirectory;
    }
}