using UnityEngine;

namespace BH.Services.Shared.Build
{
    // A PLACE THIS BUILD READS LEVELS FROM, beyond the player's own folder. It is an asset of its
    // own for the same reason CommunityLinkAsset is: the SAME source appears in several specs - the
    // Steam workshop folder is on Windows, Linux and macOS Steam alike - and a per-spec copy is
    // three places to fix the day the path changes.
    //
    // A RAW PATH IS NOT ENOUGH, which is why this carries a KIND rather than a string. A workshop
    // folder is `.../steamapps/workshop/content/<appid>/`, and where `steamapps` is depends on where
    // the player installed the client - it is resolved at runtime, not authorable in an inspector.
    // The optional path override exists for the case a store genuinely does hand out a fixed
    // location, and for pointing a development build at a folder full of test content.
    //
    // WHAT THIS IS NOT: it is not the writable source. The player's own levels folder is not
    // described here at all - every build has it, it needs no configuration, and LevelsExplorer
    // builds it directly. A spec only ever ADDS read-only sources.

    /// <summary> An extra, read-only place a particular build reads levels from. </summary>
    [CreateAssetMenu(menuName = "Game/Distribution/" + nameof(LevelSourceAsset),
        fileName = nameof(LevelSourceAsset))]
    public class LevelSourceAsset : ScriptableObject
    {
        /// <summary> Value of <see cref="SteamAppId"/> meaning "not authored". </summary>
        public const uint NoSteamAppId = 0;

        [SerializeField] private string _id;
        [SerializeField] private LevelSourceKind _kind = LevelSourceKind.AbsolutePath;
        [SerializeField] private string _path;
        [SerializeField] private uint _steamAppId = NoSteamAppId;

        /// <summary> A single kebab-case segment - `workshop`. It is the filter chip's identity in
        /// the level browser and the suffix of its localization key, so renaming it orphans an
        /// entry. `Core`'s LevelSourceIds names the ones the game itself ships. </summary>
        public string Id => _id;

        /// <summary> How the folder is found at runtime. </summary>
        public LevelSourceKind Kind => _kind;

        /// <summary> The folder, for <see cref="LevelSourceKind.AbsolutePath"/>. Ignored otherwise -
        /// a resolved kind works out its own location. </summary>
        public string Path => _path;

        // AUTHORED HERE RATHER THAN COMPILED IN, for the reason every other per-store number in this
        // project is: which app a build is, is distribution data, and this project keeps that in
        // BuildSpec assets instead of in #if blocks. One asset serves all three Steam specs (Windows,
        // Linux, macOS are one app), so it is changed in one place and reachable from nowhere else -
        // an asset only a Steam spec references is packed into no other build.

        /// <summary> Steam application id, the last segment of the workshop content path. Zero
        /// (<see cref="NoSteamAppId"/>) means nobody authored one, which is what a
        /// <see cref="LevelSourceKind.SteamWorkshop"/> source cannot resolve without. </summary>
        public uint SteamAppId => _steamAppId;
    }

    /// <summary> How a <see cref="LevelSourceAsset"/> finds its folder. </summary>
    public enum LevelSourceKind : byte
    {
        /// <summary> The path is written out in full. Useful for a development build pointed at a
        /// folder of test content, and for a store that hands out a fixed location. </summary>
        AbsolutePath = 0,

        // TODO Steam. BLOCKED ON THE STEAMWORKS WRAPPER, deliberately and not for want of a way to
        // guess: SteamApps.GetAppInstallDir is the answer that is correct by construction, and the
        // wrapper assembly BUILD_CLIENT describes does not exist in this project yet (nothing in
        // manifest.json or packages.config brings Steamworks in). The two ways of resolving it
        // WITHOUT the wrapper were considered and are not what ships - walking up from
        // Application.dataPath to a folder named `steamapps`, and reading the client's own install
        // root out of the registry and libraryfolders.vdf - so anyone reaching for either should
        // know they were already weighed against waiting.
        //
        // What is ready for the day the wrapper lands: this member, so a spec can be authored
        // against it; SteamAppId above, so the last path segment is data rather than a constant; and
        // RootScope.BuildLevelSources, which skips an unresolvable kind with a warning rather than
        // refusing to boot. The path itself is `<install>/../../workshop/content/<appid>`, and
        // subscribed content always sits in the same Steam library as the game it belongs to.

        /// <summary> The Steam workshop's content folder for this app. Not implemented. </summary>
        SteamWorkshop = 1,
    }
}
