using System;
using UnityEngine;

namespace BH.Services.Shared.Build
{
    // ONE asset per platform-channel pair, exactly the pairs BUILD_CLIENT.md lists - `Spec_WIN_STEAM`,
    // `Spec_ANDROID_RUSTORE`. Not one per channel with a platform list, because the two axes really
    // do cross: Steam on Windows and Steam on macOS differ in what a store page may link to, and a
    // shared asset would have to grow a per-platform exception the moment they do.
    //
    // THE SCENE REFERENCES EXACTLY ONE OF THESE, never a registry listing them all. That is what
    // keeps the other eleven specs - and every icon, link and text they own - OUT of the build:
    // Unity packs an asset because something reachable from a built scene points at it, so the whole
    // exclusion mechanism is "do not point at it". A settings object holding every spec would drag
    // all of them in, which is exactly the shape this replaced. Which spec the scene ends up
    // pointing at is decided at build time by `Services.Editor`'s BuildSpecSceneProcessor, from the
    // BH_BUILD_* symbols the Build Profile sets.
    //
    // The three collections are deliberately generic - links, texts, assets. A build differs from
    // another build in what it may show, what it must say, and what it must display; anything more
    // specific than that would be a field per store, which is the thing this design refuses.

    /// <summary> Everything that is true of one platform-channel build and false of the others. </summary>
    [CreateAssetMenu(menuName = "Game/Build/" + nameof(BuildSpec), fileName = nameof(BuildSpec))]
    public class BuildSpec : ScriptableObject
    {
        [SerializeField] private GamePlatform _platform;
        [SerializeField] private GameDistributionChannel _channel;

        [Space]
        [SerializeField] private CommunityLinkAsset[] _communityLinks = Array.Empty<CommunityLinkAsset>();
        [SerializeField] private BuildSpecText[] _texts = Array.Empty<BuildSpecText>();
        [SerializeField] private BuildSpecAssetEntry[] _assets = Array.Empty<BuildSpecAssetEntry>();

        /// <summary> The platform half of the pair this spec describes. </summary>
        public GamePlatform Platform => _platform;

        /// <summary> The distribution channel half of the pair this spec describes. </summary>
        public GameDistributionChannel Channel => _channel;

        /// <summary> The community links this build shows, in display order. May be empty - a store
        /// that allows no outbound links is a legitimate configuration. </summary>
        public CommunityLinkAsset[] CommunityLinks => _communityLinks;

        /// <summary> Localization keys this build answers itself. </summary>
        public BuildSpecText[] Texts => _texts;

        /// <summary> Assets this build carries, by id. </summary>
        public BuildSpecAssetEntry[] Assets => _assets;

        /// <summary> True when this spec is the one a build with these specifications must use. </summary>
        public bool Matches(GamePlatform platform, GameDistributionChannel channel)
            => _platform == platform && _channel == channel;
    }
}
