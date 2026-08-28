using System.IO;

namespace BH.Core.Models.Levels
{
    // ONE LEVEL, AND WHERE IT CAME FROM. The second half is the whole reason this type exists: a
    // level browser that lists more than one source has to be able to say which one each row is
    // from, and LevelMetaInfo cannot answer that - it describes what a level IS, and by the time it
    // is built the directory it was read out of is just a path.
    //
    // The directory is nullable ON PURPOSE and every consumer must treat it as such. A source that
    // is not a folder - Addressables, a packed catalogue, one day a server - has no DirectoryInfo to
    // give, and the point of routing every source through one entry type is that the browser above
    // it never learns which kind it is looking at. A source that has no directory carries an
    // Address instead, and exactly one of the two is set.

    /// <summary> One level offered by an <see cref="ILevelSource"/>, tagged with the source it came
    /// from. </summary>
    public readonly struct LevelSourceEntry
    {
        /// <summary> Id of the <see cref="ILevelSource"/> this came from. </summary>
        public readonly string SourceId;

        /// <summary> The level's folder, or null for a source that is not a folder. </summary>
        public readonly DirectoryInfo Directory;

        /// <summary> A source-defined address, for a source with no folder. Null otherwise. </summary>
        public readonly string Address;

        private LevelSourceEntry(string sourceId, DirectoryInfo directory, string address)
        {
            SourceId = sourceId;
            Directory = directory;
            Address = address;
        }

        /// <summary> An entry a folder-backed source produces. </summary>
        public static LevelSourceEntry OfDirectory(string sourceId, DirectoryInfo directory)
            => new(sourceId, directory, null);

        /// <summary> An entry a source with no filesystem behind it produces. </summary>
        public static LevelSourceEntry OfAddress(string sourceId, string address)
            => new(sourceId, null, address);

        /// <summary> Whether this entry can be opened through the ordinary file loaders. </summary>
        public bool IsDirectory => Directory != null;
    }
}
