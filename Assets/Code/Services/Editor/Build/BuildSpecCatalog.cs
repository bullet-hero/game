using System.Collections.Generic;
using BH.Services.Shared.Build;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace BH.Services.Editor.Build
{
    // Every BuildSpec in the project, found by SCAN: an asset listing them would drag every spec into every
    // build. Which specs a build has is read from the SYMBOLS IT WILL COMPILE WITH (the active profile and
    // player settings), not from BuildSpecifications, which lags a profile switch by one recompile.

    /// <summary> Finds the BuildSpec a given build must ship. </summary>
    public static class BuildSpecCatalog
    {
        /// <summary> Every BuildSpec asset in the project. </summary>
        public static List<BuildSpec> FindAll()
        {
            var found = new List<BuildSpec>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(BuildSpec)))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var spec = AssetDatabase.LoadAssetAtPath<BuildSpec>(path);
                if (spec != null) found.Add(spec);
            }

            return found;
        }

        /// <summary> Every spec for one platform-channel pair. More than one is authoring error the
        /// build refuses to guess at; none is the same. </summary>
        public static List<BuildSpec> FindMatching(GamePlatform platform, GameDistributionChannel channel)
        {
            var found = new List<BuildSpec>();
            foreach (var spec in FindAll())
                if (spec.Matches(platform, channel))
                    found.Add(spec);
            return found;
        }

        /// <summary> The channel the given build target's symbols select. </summary>
        public static GameDistributionChannel ResolveChannel(BuildTarget target)
        {
            var symbols = Symbols(target);

            if (symbols.Contains("BH_BUILD_STEAM")) return GameDistributionChannel.Steam;
            if (symbols.Contains("BH_BUILD_GOOGLEPLAY")) return GameDistributionChannel.GooglePlay;
            if (symbols.Contains("BH_BUILD_APPSTORE")) return GameDistributionChannel.AppStore;
            if (symbols.Contains("BH_BUILD_RUSTORE")) return GameDistributionChannel.RuStore;
            if (symbols.Contains("BH_BUILD_VKPLAY")) return GameDistributionChannel.VkPlay;

            return GameDistributionChannel.Independent;
        }

        // The platform comes from the BUILD TARGET, which cannot disagree with itself; the symbol must
        // still be set (per-platform CODE gates on it) but is not what this trusts.

        /// <summary> The platform a build target is. </summary>
        public static GamePlatform ResolvePlatform(BuildTarget target)
        {
            switch (target)
            {
                case BuildTarget.StandaloneWindows:
                case BuildTarget.StandaloneWindows64:
                    return GamePlatform.Windows;
                case BuildTarget.StandaloneLinux64:
                    return GamePlatform.Linux;
                case BuildTarget.StandaloneOSX:
                    return GamePlatform.MacOS;
                case BuildTarget.Android:
                    return GamePlatform.Android;
                case BuildTarget.iOS:
                    return GamePlatform.IOS;
                default:
                    return GamePlatform.Undefined;
            }
        }

        /// <summary> Every scripting symbol the given target compiles with - the active Build
        /// Profile's own plus the player settings' shared ones, since a profile ADDS to those rather
        /// than replacing them. </summary>
        public static HashSet<string> Symbols(BuildTarget target)
        {
            var symbols = new HashSet<string>();

            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (group != BuildTargetGroup.Unknown)
            {
                var defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(group));
                foreach (var define in defines.Split(';'))
                {
                    var trimmed = define.Trim();
                    if (trimmed.Length > 0) symbols.Add(trimmed);
                }
            }

            var profile = BuildProfile.GetActiveBuildProfile();
            if (profile?.scriptingDefines != null)
                foreach (var define in profile.scriptingDefines)
                {
                    var trimmed = define?.Trim();
                    if (!string.IsNullOrEmpty(trimmed)) symbols.Add(trimmed);
                }

            return symbols;
        }

        /// <summary> The symbols BUILD_CLIENT.md requires for this pair, for a report or an error
        /// message: a missing one is what a human has to go and add to the profile. </summary>
        public static string[] ExpectedSymbols(GamePlatform platform, GameDistributionChannel channel)
        {
            var platformName = PlatformSymbolName(platform);
            var channelName = ChannelSymbolName(channel);
            return new[]
            {
                "BH_BUILD_" + platformName,
                "BH_BUILD_" + channelName,
                "BH_BUILD_" + platformName + "_" + channelName,
            };
        }

        /// <summary> The spec asset name BUILD_CLIENT.md's own naming implies - `Spec_WIN_STEAM`. </summary>
        public static string SpecAssetName(GamePlatform platform, GameDistributionChannel channel)
            => "Spec_" + PlatformSymbolName(platform) + "_" + ChannelSymbolName(channel);

        // Public because the profile generator names its assets from the same two methods: a symbol, a spec
        // and a profile must agree letter for letter with BUILD_CLIENT.md.

        /// <summary> The name BUILD_CLIENT.md gives this platform - `WIN`, `ANDROID`. </summary>
        public static string PlatformSymbolName(GamePlatform platform)
        {
            switch (platform)
            {
                case GamePlatform.Windows: return "WIN";
                case GamePlatform.Linux: return "LINUX";
                case GamePlatform.MacOS: return "MACOS";
                case GamePlatform.Android: return "ANDROID";
                case GamePlatform.IOS: return "IOS";
                default: return "UNDEFINED";
            }
        }

        /// <summary> The name BUILD_CLIENT.md gives this channel - `FREE`, `GOOGLEPLAY`. </summary>
        public static string ChannelSymbolName(GameDistributionChannel channel)
        {
            switch (channel)
            {
                case GameDistributionChannel.Independent: return "FREE";
                case GameDistributionChannel.Steam: return "STEAM";
                case GameDistributionChannel.GooglePlay: return "GOOGLEPLAY";
                case GameDistributionChannel.AppStore: return "APPSTORE";
                case GameDistributionChannel.RuStore: return "RUSTORE";
                case GameDistributionChannel.VkPlay: return "VKPLAY";
                default: return "FREE";
            }
        }
    }
}