using UnityEngine;

namespace BH.Services.Shared.Build
{
    // Own asset because the SAME source appears in several specs. Carries a KIND, not a raw path: a workshop
    // folder depends on where the player installed Steam, so it resolves at runtime. The path override is
    // for a fixed store location or a dev build. Never the writable source - a spec only ADDS read-only ones.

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

        // The Steam app id lives on `BuildSpec`, not here (second consumer: client init).
    }

    /// <summary> How a <see cref="LevelSourceAsset"/> finds its folder. </summary>
    public enum LevelSourceKind : byte
    {
        /// <summary> The path is written out in full. Useful for a development build pointed at a
        /// folder of test content, and for a store that hands out a fixed location. </summary>
        AbsolutePath = 0,

        // Resolved by `SteamApps.AppInstallDir` + `Steam/SteamWorkshopPath`, in a Steam build only. Elsewhere
        // the locator answers null and `RootScope.BuildLevelSources` skips it with one warning.
        // Rejected: walking up from dataPath, the registry. Why: BUILD_SPECIFICATIONS.md

        /// <summary> The Steam workshop's content folder for this app, resolved through the running
        /// Steam client. </summary>
        SteamWorkshop = 1,
    }
}