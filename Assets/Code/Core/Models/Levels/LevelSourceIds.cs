namespace BH.Core.Models.Levels
{
    // The ids the game itself ships. A build spec may add more, which is why ILevelSource.Id is a
    // string rather than an enum - which sources exist is a property of the build, and a closed set
    // would have to name every store this game ever reaches.
    //
    // Each id doubles as the localization key suffix for its chip in the browser's filter bar
    // (`level-source_<id>`), so renaming one is a text change as well as a code change.

    /// <summary> Ids of the level sources the game ships with. </summary>
    public static class LevelSourceIds
    {
        /// <summary> The player's own levels folder - the only writable source. </summary>
        public const string Local = "local";

        /// <summary> A store's subscribed-content folder, supplied by the build spec. </summary>
        public const string Workshop = "workshop";

        // TODO Addressables. The interface is already shaped for it - a source yields entries, not
        // directories, and LevelSourceEntry carries an Address for exactly this case - but nothing
        // implements ILevelSource over Addressables yet, and the loaders below LevelsCache still
        // assume a DirectoryInfo. Both halves have to land together.

        /// <summary> Levels the game itself ships, read through Addressables. Not implemented. </summary>
        public const string Builtin = "builtin";
    }
}
