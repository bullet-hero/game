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
        // IT LIVES HERE RATHER THAN BESIDE THE WORKSHOP PATH MATH, and the move is what let that math
        // out of this assembly at all: `Specifics.Shared` sits ABOVE `Services.Shared`, so a constant
        // a serialized field here defaults to cannot be owned up there. It also reads better where it
        // is - "this spec names no Steam app" is a fact about a spec, not about a folder layout.

        /// <summary> App id meaning "nobody authored one". Zero is not a valid Steam app id, so it
        /// doubles as the unset marker everywhere this number is carried. </summary>
        public const uint NoSteamAppId = 0;

        /// <summary> Discord application id meaning "nobody authored one" - Discord never issues zero.
        /// </summary>
        public const ulong NoDiscordAppId = 0;

        [SerializeField] private GamePlatform _platform;
        [SerializeField] private GameDistributionChannel _channel;

        [Space] [SerializeField] private CommunityLinkAsset[] _communityLinks = Array.Empty<CommunityLinkAsset>();
        [SerializeField] private BuildSpecText[] _texts = Array.Empty<BuildSpecText>();
        [SerializeField] private BuildSpecAssetEntry[] _assets = Array.Empty<BuildSpecAssetEntry>();
        [SerializeField] private LevelSourceAsset[] _levelSources = Array.Empty<LevelSourceAsset>();

        [Space] [SerializeField] private uint _steamAppId = NoSteamAppId;
        [SerializeField] private ulong _discordAppId = NoDiscordAppId;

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

        // The fourth collection, and the first that answers "what this build may READ" rather
        // than what it may show, say or display. The three above were deliberately generic and
        // this one keeps that: it is a list of places, not a field per store.
        //
        // The player's own levels folder is NOT in here. Every build has it, it needs no
        // configuration, and LevelsExplorer builds it directly - a spec only ever adds
        // read-only sources on top.

        /// <summary> Extra, read-only places this build reads levels from. </summary>
        public LevelSourceAsset[] LevelSources => _levelSources;

        // ON THE SPEC RATHER THAN ON THE THING THAT FIRST NEEDED IT. This started life on
        // `LevelSourceAsset`, because the workshop folder was the only consumer; initializing the
        // Steam client is the second, and two assets each holding "which app this is" is two answers
        // to a question that has one - the same reasoning that removed `GameSettings`. Which app a
        // build is, is a property of the BUILD, so it belongs beside the platform and the channel.
        //
        // It stays authored rather than compiled in for the reason every per-store number here is:
        // this project keeps distribution data in spec assets instead of in `#if` blocks. Only the
        // three Steam specs carry a non-zero one, and nothing else can read theirs - a build points
        // at exactly one spec.

        /// <summary> Steam application id, or <see cref="NoSteamAppId"/> when this build is
        /// not a Steam build - which is every build but three. </summary>
        public uint SteamAppId => _steamAppId;

        /// <summary> Discord application id Rich Presence is shown under, or <see cref="NoDiscordAppId"/>.
        /// Read only by the Steam builds, the one place Discord ships (`DiscordPresence`). </summary>
        public ulong DiscordAppId => _discordAppId;

        /// <summary> True when this spec is the one a build with these specifications must use. </summary>
        public bool Matches(GamePlatform platform, GameDistributionChannel channel)
            => _platform == platform && _channel == channel;
    }
}