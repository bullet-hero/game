namespace BH.GameEditor.Raw
{
    /// <summary> Numeric limits of the Raw tree, in the shape of the SDK's own Rules tables. </summary>
    public static class RawRules
    {
        /// <summary> How many children one expansion step materializes before yielding back to the
        /// frame. Small enough that a dictionary of a hundred thousand objects never stalls the
        /// editor, large enough that an ordinary object opens in a single step. </summary>
        public const int ChildrenChunk = 256;

        /// <summary> How many chunks one expansion step walks before it stops and leaves the rest
        /// behind a "load more" row. The first chunk runs before the first yield, so an ordinary
        /// object still opens within the same frame. </summary>
        public const int ChunksPerExpansion = 4;

        /// <summary> Names of the two tree roots; also the first segment of every path under them. </summary>
        public const string LevelRootName = "Level";
        public const string MetaRootName = "LevelMeta";
        public const string LevelRootPath = "level";
        public const string MetaRootPath = "meta";
    }
}
