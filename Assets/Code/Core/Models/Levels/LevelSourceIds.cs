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

        // NOT Addressables, and that was decided rather than deferred: a level is always a folder of
        // files, and a key into a Unity content catalogue is the one location a level can name that
        // no other tool can open - which contradicts what the open SDK exists for. ResourceUriType
        // .AddressableKey is gone from the format entirely. StreamingAssetsLevelSource is what
        // implements this id; docs/issues/BUILTIN_LEVELS_HISTORY.md is the record.

        /// <summary> Levels the game itself ships, read out of StreamingAssets. </summary>
        public const string Builtin = "builtin";
    }
}
