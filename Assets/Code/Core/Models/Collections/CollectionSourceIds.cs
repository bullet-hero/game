namespace BH.Core.Models.Collections
{
    /// <summary> The ids of the collection sources the game knows how to build. Each doubles as the
    /// suffix of the filter chip's localization key, like <see cref="Levels.LevelSourceIds"/>. </summary>
    public static class CollectionSourceIds
    {
        /// <summary> The personal library, resources/{prefabs,themes,shapes,effects}/ - writable. </summary>
        public const string Library = "library";

        /// <summary> The player's own collections, resources/collections/ - writable. </summary>
        public const string Local = "local";

        /// <summary> Subscribed Steam Workshop collections - read-only. </summary>
        public const string Workshop = "workshop";
    }
}
