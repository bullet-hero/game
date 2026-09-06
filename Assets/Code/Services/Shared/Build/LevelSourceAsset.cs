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
        [SerializeField] private string _id;
        [SerializeField] private LevelSourceKind _kind = LevelSourceKind.AbsolutePath;
        [SerializeField] private string _path;

        /// <summary> A single kebab-case segment - `workshop`. It is the filter chip's identity in
        /// the level browser and the suffix of its localization key, so renaming it orphans an
        /// entry. `Core`'s LevelSourceIds names the ones the game itself ships. </summary>
        public string Id => _id;

        /// <summary> How the folder is found at runtime. </summary>
        public LevelSourceKind Kind => _kind;

        /// <summary> The folder, for <see cref="LevelSourceKind.AbsolutePath"/>. Ignored otherwise -
        /// a resolved kind works out its own location. </summary>
        public string Path => _path;

        // THE STEAM APP ID USED TO LIVE HERE and now lives on `BuildSpec`. It moved the moment a
        // second consumer appeared: initializing the Steam client needs the same number the workshop
        // path's last segment does, and one number with two homes is two answers to a question that
        // has one. Which app a build is, is a property of the build rather than of one of the places
        // it reads levels from.
    }

    /// <summary> How a <see cref="LevelSourceAsset"/> finds its folder. </summary>
    public enum LevelSourceKind : byte
    {
        /// <summary> The path is written out in full. Useful for a development build pointed at a
        /// folder of test content, and for a store that hands out a fixed location. </summary>
        AbsolutePath = 0,

        // IMPLEMENTED, and by `SteamApps.AppInstallDir` rather than by any of the ways of guessing.
        // The path is `<install>/../../workshop/content/<appid>` - subscribed content always sits in
        // the same Steam library as the game it belongs to - and `Steam/SteamWorkshopPath` is the
        // arithmetic. The two ways of resolving it WITHOUT asking the client were weighed and are
        // deliberately not what ships: walking up from `Application.dataPath` to a folder named
        // `steamapps`, and reading the install root out of the registry plus `libraryfolders.vdf`.
        // Both hard-code a layout the client is the only authority on, and both need a per-OS branch
        // that asking removes entirely.
        //
        // It resolves ONLY in a Steam build, because only there does `Services.Steam` exist to
        // install `SteamWorkshopLocator.Resolver`. Everywhere else the locator answers null and
        // `RootScope.BuildLevelSources` skips the source with one warning - which is also what an
        // unauthored `BuildSpec.SteamAppId`, a Steam client that is not running and a failed
        // `SteamClient.Init` all come to. None of them stops the game booting.

        /// <summary> The Steam workshop's content folder for this app, resolved through the running
        /// Steam client. </summary>
        SteamWorkshop = 1,
    }
}