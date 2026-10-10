namespace BH.Core.Models.Levels
{
    // The ids the game ships; a build spec may add more, so ILevelSource.Id is a string. Each id is also the
    // localization key suffix of its filter chip (`level-source_<id>`): renaming one is a text change too.

    /// <summary> Ids of the level sources the game ships with. </summary>
    public static class LevelSourceIds
    {
        /// <summary> The player's own levels folder - the only writable source. </summary>
        public const string Local = "local";

        /// <summary> A store's subscribed-content folder, supplied by the build spec. </summary>
        public const string Workshop = "workshop";

        // NOT Addressables: a level is a folder of files, and a catalogue key is the one location no other
        // tool can open, against what the open SDK is for (ResourceUriType.AddressableKey is gone from the
        // format).

        /// <summary> Levels the game itself ships, read out of StreamingAssets. </summary>
        public const string Builtin = "builtin";
    }
}
