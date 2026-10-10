using BH.SDK;
using BH.SDK.Versions;
using UnityEngine;

namespace BH.Shared.Utils
{
    // Three versions on one line, reachable together only here (Shared sees BH.SDK and the engine).
    // Build is pure and Current thin: Application.version cannot be supplied by a test. The build
    // type arrives as a string, built in Services.Shared (BuildTypeText), never resolved here.

    /// <summary> The <c>gv X, sv Y, mg Z, Platform, Channel, Variant</c> line the settings screen
    /// shows and a bug report quotes. </summary>
    public static class VersionText
    {
        /// <summary> The client's own version, as the player sees it labelled. </summary>
        public const string ClientPrefix = "gv";

        /// <summary> The SDK's version - semver over its public API. </summary>
        public const string SdkPrefix = "sv";

        /// <summary> The model format's generation. </summary>
        public const string ModelPrefix = "mg";

        /// <summary> The line built from three numbers already in hand, followed by the build type
        /// when the caller knows it - an empty one is simply left off. </summary>
        public static string Build(string client, string sdk, int modelGeneration, string buildType)
        {
            var line = ClientPrefix + " " + client + ", " + SdkPrefix + " " + sdk
                       + ", " + ModelPrefix + " " + modelGeneration;
            return string.IsNullOrEmpty(buildType) ? line : line + ", " + buildType;
        }

        /// <summary> The line for this build. </summary>
        public static string Current(string buildType) =>
            Build(Application.version, SdkVersion.Value, ModelGenerations.Current, buildType);
    }
}
