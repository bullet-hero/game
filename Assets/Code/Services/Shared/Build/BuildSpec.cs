using System;
using UnityEngine;

namespace BH.Services.Shared.Build
{
    // One asset per platform-channel pair; the scene references exactly ONE, which keeps the other specs
    // out of the build. Never a registry listing them all. Collections stay generic: no field per store.
    // Why: Docs/Architecture/BUILD_SPECIFICATIONS.md

    /// <summary> Everything that is true of one platform-channel build and false of the others. </summary>
    [CreateAssetMenu(menuName = "Game/Build/" + nameof(BuildSpec), fileName = nameof(BuildSpec))]
    public class BuildSpec : ScriptableObject
    {
        // Here, not beside the workshop path math: `Specifics.Shared` sits ABOVE this assembly, so a constant
        // a serialized field here defaults to cannot be owned up there.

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

        // The player's own levels folder is NOT in here: every build has it and LevelsExplorer builds it
        // directly. A spec only ever adds read-only sources on top.

        /// <summary> Extra, read-only places this build reads levels from. </summary>
        public LevelSourceAsset[] LevelSources => _levelSources;

        // On the spec, not on LevelSourceAsset: Steam client init is a second consumer, and one number with
        // two homes is two answers. Authored rather than `#if`: distribution data lives in spec assets.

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